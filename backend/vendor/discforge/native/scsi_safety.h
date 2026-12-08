#pragma once
#include <cstdint>
#include <vector>
#include <string>
#include <stdexcept>
#include <atomic>

namespace filmdisk {
struct SenseInfo {
  bool valid=false,deferred=false,empty=false,truncated=false;uint8_t response=0,key=0,asc=0,ascq=0;
  std::string raw;
};
inline SenseInfo decodeSense(const uint8_t* bytes,size_t size) {
  SenseInfo s;if(!bytes||!size)return s;
  static const char hex[]="0123456789ABCDEF";bool zero=true;
  for(size_t n=0;n<size;++n){s.raw+=hex[bytes[n]>>4];s.raw+=hex[bytes[n]&15];if(bytes[n])zero=false;}
  if(zero){s.valid=true;s.empty=true;return s;}
  s.response=bytes[0]&127;s.deferred=s.response==0x71||s.response==0x73;
  if(s.response==0x70||s.response==0x71) {
    if(size<14||bytes[7]<6)return s;s.truncated=size<8u+bytes[7];
    s.key=bytes[2]&15;s.asc=bytes[12];s.ascq=bytes[13];s.valid=true;
  } else if(s.response==0x72||s.response==0x73) {
    if(size<8)return s;s.truncated=size<8u+bytes[7];
    s.key=bytes[1]&15;s.asc=bytes[2];s.ascq=bytes[3];s.valid=true;
  }
  return s;
}
enum class ReadyState { Ready, Waiting, Attention, Fatal };
enum class MediaPresence {Unknown,Absent,Present};
inline MediaPresence mediaPresence(bool transportOk,bool noMediaResult,const SenseInfo& sense) {
  if(!sense.valid||sense.deferred)return MediaPresence::Unknown;
  if(sense.key==2&&sense.asc==0x3a)return MediaPresence::Absent;
  if(noMediaResult&&sense.empty)return MediaPresence::Absent;
  if(transportOk&&sense.key<=1)return MediaPresence::Present;
  return MediaPresence::Unknown;
}
inline ReadyState readiness(bool transportOk,const SenseInfo& s,bool afterWrite) {
  if(!s.valid||s.deferred)return ReadyState::Fatal;
  if(transportOk&&s.key<=1)return ReadyState::Ready;
  if(s.key==6&&(s.asc==0x28||s.asc==0x29))return afterWrite?ReadyState::Fatal:ReadyState::Attention;
  if(s.key==2&&s.asc==4)return ReadyState::Waiting;
  return ReadyState::Fatal;
}
inline bool retryableFinalization(uint8_t key,uint8_t asc,uint8_t ascq,bool deferred) {
  return !deferred&&((key==0x0b&&asc==0x4e&&ascq==0)||(key==2&&asc==4&&(ascq==7||ascq==8)));
}
inline std::vector<uint8_t> read10Command(uint32_t lba,uint32_t sectors) {
  if(!sectors||sectors>65535||uint64_t(lba)+sectors>uint64_t(UINT32_MAX)+1)throw std::runtime_error("Invalid READ(10) range");
  std::vector<uint8_t> b(10);b[0]=0x28;
  for(int n=0;n<4;++n)b[2+n]=uint8_t(lba>>(24-n*8));b[7]=uint8_t(sectors>>8);b[8]=uint8_t(sectors);return b;
}
inline uint32_t currentWriteKBps(const std::vector<uint8_t>& b) {
  if(b.size()<8)throw std::runtime_error("DVD-DL: MODE SENSE header incomplete");
  auto declared=size_t((b[0]<<8)|b[1])+2;auto at=size_t(8)+((b[6]<<8)|b[7]);
  if(declared>b.size()||at+30>declared||(b[at]&0x7f)!=0x2a||b[at+1]<28||at+2+b[at+1]>declared)
    throw std::runtime_error("DVD-DL: Current Write Speed missing from mode page 2A");
  auto rate=uint32_t(b[at+28])<<8|b[at+29];
  if(rate==0||rate==65535)throw std::runtime_error("DVD-DL: No confirmed current write speed");return rate;
}
struct WriteProgressWatchdog {
  uint64_t lastAdvance,lastCount=0,idleLimit;bool fired=false;
  WriteProgressWatchdog(uint64_t now,uint64_t limit=180000):lastAdvance(now),idleLimit(limit){}
  void advance(uint64_t now,uint64_t count){if(count>lastCount){lastCount=count;lastAdvance=now;}}
  bool expired(uint64_t now){if(!fired&&now>=lastAdvance&&now-lastAdvance>=idleLimit){fired=true;return true;}return false;}
};
inline uint32_t writeKBpsFromSectors(uint32_t sectorsPerSecond) {
  if(!sectorsPerSecond||sectorsPerSecond>=65536)throw std::runtime_error("Invalid write sector rate");
  return uint32_t((uint64_t(sectorsPerSecond)*2048+999)/1000);
}
// IMAPI's integer sectors/s and MMC's integer kB/s have different rounding.
// Three kB/s covers one sector/s plus integer rounding, never another speed step.
inline bool matchesWriteSpeed(uint32_t actual,uint32_t requested) {
  return actual>0&&requested>0&&(actual>requested?actual-requested:requested-actual)<=3;
}
enum class WriteState {Running,Stalled,Finished};
struct WriteLifecycle {
  std::atomic<WriteState> state{WriteState::Running};
  bool running() const{return state.load()==WriteState::Running;}
  bool stall(){auto expected=WriteState::Running;return state.compare_exchange_strong(expected,WriteState::Stalled);}
  WriteState finish(){return state.exchange(WriteState::Finished);}
};
}
