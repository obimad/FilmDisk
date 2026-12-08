// FilmDisk DVD+R DL protocol. Original MIT implementation of MMC commands.
// No device access in this header: production and regression devices share it.
#pragma once
#include <algorithm>
#include <cstdint>
#include <stdexcept>
#include <string>
#include <vector>
#include "scsi_safety.h"

namespace filmdisk {
using Bytes = std::vector<uint8_t>;
inline constexpr wchar_t RecorderClientName[]=L"FilmDisk DVD DL";
// CDROM_EXCLUSIVE_LOCK permits only this ASCII subset; 64 bytes include NUL.
inline bool validRecorderClientName(const std::wstring& name) {
  if(name.empty()||name.size()>=64)return false;
  for(auto c:name)if(!((c>=L'A'&&c<=L'Z')||(c>=L'a'&&c<=L'z')||(c>=L'0'&&c<=L'9')||c==L' '||c==L'.'||c==L','||c==L':'||c==L';'||c==L'-'||c==L'_'))return false;
  return true;
}
inline void require(bool condition, const char* message) { if (!condition) throw std::runtime_error(message); }
inline uint32_t be32(const Bytes& b, size_t at) {
  require(at + 4 <= b.size(), "DVD-DL: Unvollstaendige Laufwerksantwort.");
  return uint32_t(b[at]) << 24 | uint32_t(b[at+1]) << 16 | uint32_t(b[at+2]) << 8 | b[at+3];
}
inline void put32(Bytes& b, size_t at, uint32_t value) {
  require(at + 4 <= b.size(), "DVD-DL: Ungueltiger Kommandopuffer.");
  for (int n=3; n>=0; --n) { b[at+n]=uint8_t(value); value>>=8; }
}
struct DvdDlPlan {
  uint32_t sectors, l0;
  void validate() const {
    require(sectors > 2294921 && sectors <= 4173824 && sectors%16==0, "DVD-DL: Ungueltige ISO-Groesse.");
    require(l0 > 0 && l0 < sectors && l0%16==0 && l0<=2086912 && l0>=sectors-l0, "DVD-DL: Ungueltige geplante Schichtgrenze.");
  }
};
struct DvdDlDevice {
  virtual ~DvdDlDevice() = default;
  virtual Bytes get(const Bytes& cdb, uint32_t bytes, uint32_t timeout=15)=0;
  virtual void send(const Bytes& cdb, const Bytes& data, uint32_t timeout)=0;
  virtual void noData(const Bytes& cdb, uint32_t timeout)=0;
  virtual void writeImage(const DvdDlPlan& plan)=0;
  virtual void compare(uint32_t lba, uint32_t sectors)=0;
  virtual void waitReady()=0;
  virtual void cancelCheck()=0;
  virtual void progress(const char* phase, uint64_t done=0, uint64_t total=0)=0;
  virtual void beginFinalization() {}
  virtual void endFinalization() {}
};
struct ScsiCommandError : std::runtime_error {
  int32_t result;uint8_t key,asc,ascq;bool deferred;
  ScsiCommandError(int32_t hr,uint8_t k,uint8_t a,uint8_t q,const std::string& message,bool late=false):std::runtime_error(message),result(hr),key(k),asc(a),ascq(q),deferred(late){}
  bool overlapped() const {return key==0x0b&&asc==0x4e&&ascq==0;}
};
inline void finishDvdCommand(DvdDlDevice& device,const Bytes& cdb,uint32_t timeout) {
  // Only an explicitly aborted, overlapping control command can be retried.
  // Never resend write data or mask a failed read/closed-disc status.
  device.cancelCheck();
  try {device.noData(cdb,timeout);}
  catch(const ScsiCommandError& error) {
    if(!retryableFinalization(error.key,error.asc,error.ascq,error.deferred))throw;
    device.waitReady();device.cancelCheck();device.noData(cdb,timeout);
  }
  device.waitReady();
}
inline Bytes dvdStructure(DvdDlDevice& device, uint8_t format, uint16_t length) {
  Bytes cdb(12); cdb[0]=0xad; cdb[7]=format; cdb[8]=uint8_t(length>>8); cdb[9]=uint8_t(length);
  auto b=device.get(cdb,length);
  require(b.size()==length && ((b[0]<<8)|b[1])>=length-2, "DVD-DL: Ungueltige DVD-Strukturantwort.");
  return b;
}
inline uint32_t recordedLayer0(DvdDlDevice& device) { return be32(dvdStructure(device,0x20,12),8); }
inline uint32_t physicalLayer0(DvdDlDevice& device) {
  auto b=dvdStructure(device,0,21);
  require(((b[6]>>5)&3)==1 && (b[6]&16), "DVD-DL: Physischer Datentraeger ist keine zweischichtige OTP-DVD.");
  auto start=be32(b,8),end=be32(b,16);
  require(end>=start,"DVD-DL: Ungueltige physische Schichtgrenze.");
  return end-start+1;
}
inline Bytes discInformation(DvdDlDevice& device) {
  auto b=device.get({0x51,0,0,0,0,0,0,0,34,0},34);
  require(b.size()>=4,"DVD-DL: Disc-Information unvollstaendig."); return b;
}
inline void ensureDvdPlusDl(DvdDlDevice& device) {
  auto b=device.get({0x46,0,0,0,0,0,0,0,8,0},8);
  require(b.size()==8 && b[6]==0 && b[7]==0x2b,"DVD-DL: Ausschliesslich einen leeren DVD+R-DL-Rohling verwenden; DVD-R DL und andere Medien werden nicht beschrieben.");
}
struct VerifyRange { uint32_t first, end; };
inline std::vector<VerifyRange> verificationRanges(const DvdDlPlan& plan, int level) {
  require(level>=0 && level<=2,"DVD-DL: Unbekannte Pruefstufe.");
  if(level==0) return {};
  if(level==2) return {{0,plan.sectors}};
  std::vector<VerifyRange> ranges{{plan.l0>512?plan.l0-512:0,std::min(plan.sectors,plan.l0+512)}};
  if(level==1) {
    ranges.push_back({0,256}); ranges.push_back({plan.sectors-256,plan.sectors});
    for(uint32_t n=1;n<9;++n) { auto first=(uint32_t(uint64_t(plan.sectors)*n/9)/16)*16; ranges.push_back({first,std::min(plan.sectors,first+16)}); }
  }
  std::sort(ranges.begin(),ranges.end(),[](auto a,auto b){return a.first<b.first;});
  std::vector<VerifyRange> merged;
  for(auto range:ranges) { if(!merged.empty()&&range.first<=merged.back().end) merged.back().end=std::max(merged.back().end,range.end); else merged.push_back(range); }
  return merged;
}
struct DvdDlReceipt { uint32_t l0; uint64_t comparedSectors; int verificationLevel; };
inline DvdDlReceipt burnDvdDl(DvdDlDevice& device, const DvdDlPlan& plan, int verification, uint32_t writeKBps) {
  plan.validate(); auto ranges=verificationRanges(plan,verification); device.cancelCheck();
  device.progress("validating"); ensureDvdPlusDl(device);
  auto info=discInformation(device);
  require((info[2]&3)==0,"DVD-DL: Der Rohling ist nicht leer. Vorhandene Daten werden nicht geloescht.");
  auto track=device.get({0x52,1,0,0,0,1,0,0,36,0},36);
  require(track.size()>=16 && (track[7]&1) && be32(track,12)==0,"DVD-DL: Kein leerer Track mit Schreibbeginn bei Sektor 0.");
  auto boundary=dvdStructure(device,0x20,12); auto available=be32(boundary,8);
  require(available>=plan.l0,"DVD-DL: Die geplante Schichtgrenze passt nicht zum Rohling.");
  require(!(boundary[4]&128)||available==plan.l0,"DVD-DL: Der Rohling besitzt bereits eine andere festgeschriebene Schichtgrenze.");
  require(writeKBps>0,"DVD-DL: Keine sichere Schreibgeschwindigkeit ermittelt.");
  device.cancelCheck(); device.progress("boundary");
  if(!(boundary[4]&128)) {
    Bytes parameters(12);parameters[1]=10;put32(parameters,8,plan.l0);
    device.send({0xbf,0,0,0,0,0,0,0x20,0,12,0,0},parameters,180);
  }
  require(recordedLayer0(device)==plan.l0,"DVD-DL: Der Brenner hat die geplante Schichtgrenze nicht bestaetigt. Kein Schreibstart.");
  device.waitReady();
  Bytes speed(28); put32(speed,8,plan.sectors-1); put32(speed,12,writeKBps); put32(speed,16,1000); put32(speed,20,writeKBps); put32(speed,24,1000);
  device.send({0xb6,0,0,0,0,0,0,0,0,0,28,0},speed,30);
  auto header=device.get({0x5a,8,0x2a,0,0,0,0,0,8,0},8);
  require(header.size()==8,"DVD-DL: Geschwindigkeitsantwort unvollstaendig.");auto length=uint32_t((header[0]<<8)|header[1])+2;
  require(length>=38&&length<=4096,"DVD-DL: Keine pruefbare Schreibgeschwindigkeit.");
  require(matchesWriteSpeed(currentWriteKBps(device.get({0x5a,8,0x2a,0,0,0,0,uint8_t(length>>8),uint8_t(length),0},length)),writeKBps),"DVD-DL: Bestaetigte Schreibgeschwindigkeit weicht von der Vorgabe ab. Kein Schreibstart.");
  device.cancelCheck(); device.writeImage(plan);
  device.beginFinalization();
  device.progress("finalizing");
  device.waitReady();
  // Drain the drive's asynchronous cache, then confirm the synchronous flush
  // before closing track and session. No overlapping finalization commands.
  finishDvdCommand(device,{0x35,2,0,0,0,0,0,0,0,0},30);
  finishDvdCommand(device,{0x35,0,0,0,0,0,0,0,0,0},180);
  track=device.get({0x52,1,0,0,0,1,0,0,36,0},36);
  require(track.size()==36&&track[2]==1&&track[3]==1&&(track[7]&1)&&be32(track,8)==0&&be32(track,12)==plan.sectors,"DVD-DL: Schreibposition unvollstaendig oder unerwartet. Kein erfolgreicher Abschluss bestaetigt.");
  finishDvdCommand(device,{0x5b,1,1,0,0,1,0,0,0,0},30);
  finishDvdCommand(device,{0x5b,1,5,0,0,0,0,0,0,0},30);
  info=discInformation(device);
  require((info[2]&3)==2 && ((info[2]>>2)&3)==3,"DVD-DL: Disc oder Sitzung wurde nicht vollstaendig abgeschlossen.");
  auto cap=device.get({0x25,0,0,0,0,0,0,0,0,0},8);
  require(cap.size()==8 && uint64_t(be32(cap,0))+1>=plan.sectors && be32(cap,4)==2048,"DVD-DL: Die geschriebene Disc ist unvollstaendig.");
  require(recordedLayer0(device)==plan.l0 && physicalLayer0(device)==plan.l0,"DVD-DL: Die gebrannte physische Schichtgrenze weicht vom Master ab. Disc nicht verwenden.");
  device.endFinalization();device.cancelCheck();
  uint64_t total=0,done=0; for(auto range:ranges)total+=range.end-range.first;
  if(total)device.progress("verifying",0,total);
  for(auto range:ranges)for(uint32_t lba=range.first;lba<range.end;) {
    device.cancelCheck(); auto count=std::min(uint32_t(16),range.end-lba);
    // Never submit a READ across the physical layer switch.
    if(lba<plan.l0 && lba+count>plan.l0)count=plan.l0-lba;
    device.compare(lba,count);lba+=count;done+=count;device.progress("verifying",done,total);
  }
  device.cancelCheck();return {plan.l0,done,verification};
}
} // namespace filmdisk
