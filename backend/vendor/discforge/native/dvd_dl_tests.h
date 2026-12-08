#pragma once
#include "dvd_dl_protocol.h"
#include <functional>

namespace filmdisk {
struct TestDlDevice : DvdDlDevice {
  DvdDlPlan plan{3169776,1635648};
  uint32_t l0=2086912,profile=0x2b,nwa=0;
  uint32_t rate=3324;bool shortWrite=false,protectedClose=false,resetAfterWrite=false,deferredFailure=false;
  bool used=false,immutable=false,ignoreSet=false,wrongAfter=false,wrongPhysical=false,badRead=false,shortInfo=false,notClosed=false,cancelBeforeWrite=false,cancelAfterWrite=false;
  int writes=0,sets=0,sends=0,closed=0,commandFailures=0,failureKey=0x0b,failureAsc=0x4e,failureAscq=0,failureOpcode=0x35;uint64_t compared=0;bool verifiedAfterClose=true,readAfterBoundary=false;
  std::vector<std::string> events;
  Bytes get(const Bytes& cdb,uint32_t length,uint32_t=15) override {
    Bytes b(length);events.push_back("get-"+std::to_string(cdb[0])+"-"+std::to_string(cdb.size()>7?cdb[7]:0));
    switch(cdb[0]) {
      case 0x46:b[7]=uint8_t(profile);break;
      case 0x51:if(shortInfo)return {}; b[2]=writes?(notClosed?1:14):(used?14:0);break;
      case 0x52:b[2]=1;b[3]=1;b[7]=1;put32(b,12,writes?plan.sectors-(shortWrite?16:0):nwa);break;
      case 0x5a:require(cdb==Bytes({0x5a,8,0x2a,0,0,0,0,uint8_t(length>>8),uint8_t(length),0}),"Incorrect MODE SENSE speed command");b[1]=38;if(length>8){b[8]=0x2a;b[9]=30;b[36]=uint8_t(rate>>8);b[37]=uint8_t(rate);}break;
      case 0xad:
        if(cdb[7]==0x20){b[1]=10;b[4]=immutable?128:0;put32(b,8,writes&&wrongAfter?1584896:l0);}
        else {b[0]=8;b[1]=2;b[6]=0x30;put32(b,8,0x30000);put32(b,16,0x30000+(wrongPhysical?1584896:l0)-1);}
        break;
      case 0x25:put32(b,0,plan.sectors-1);put32(b,4,2048);break;
      default:throw std::runtime_error("Unexpected test read opcode");
    }
    return b;
  }
  void send(const Bytes& cdb,const Bytes& data,uint32_t) override {
    ++sends;
    if(cdb[0]==0xbf){require(cdb[7]==0x20&&cdb[9]==12&&data.size()==12&&data[1]==10,"Bad L0 command");++sets;events.push_back("set");if(!ignoreSet)l0=be32(data,8);}
    else {require(cdb==Bytes({0xb6,0,0,0,0,0,0,0,0,0,28,0})&&data.size()==28,"Unexpected speed CDB");
      require(l0==plan.l0,"Speed must be set after L0 confirmation");
      Bytes expected(28);put32(expected,8,plan.sectors-1);put32(expected,12,3324);put32(expected,16,1000);put32(expected,20,3324);put32(expected,24,1000);
      require(data==expected,"Incorrect SET STREAMING payload");events.push_back("speed");}
  }
  void noData(const Bytes& cdb,uint32_t) override {
    events.push_back(cdb[0]==0x35?"flush-"+std::to_string(cdb[1]):"close-"+std::to_string(cdb[2]));
    if(commandFailures>0&&cdb[0]==failureOpcode){--commandFailures;throw ScsiCommandError(int32_t(0x80004005),uint8_t(failureKey),uint8_t(failureAsc),uint8_t(failureAscq),"Injected command failure",deferredFailure);}
    if(cdb[0]==0x5b)++closed;else require(cdb[0]==0x35,"Unexpected test no-data opcode");}
  void writeImage(const DvdDlPlan& p) override {require(l0==p.l0,"Write before L0 confirmed");++writes;events.push_back("write");}
  void compare(uint32_t lba,uint32_t sectors) override {
    require(closed==2,"Read before disc finalized");require(lba+sectors<=plan.sectors,"Read past image");
    require(!(lba<plan.l0&&lba+sectors>plan.l0),"Read submitted across layer switch");
    if(badRead&&lba>=plan.l0+256)throw std::runtime_error("Injected unreadable sector after switch");
    if(lba==plan.l0+256)readAfterBoundary=true;compared+=sectors;
  }
  void waitReady() override {events.push_back("ready");if(writes&&resetAfterWrite)throw ScsiCommandError(int32_t(0x80004005),6,0x29,0,"Injected reset after write");}
  void beginFinalization() override {protectedClose=true;events.push_back("protect");}
  void endFinalization() override {protectedClose=false;events.push_back("unprotect");}
  void cancelCheck() override {if(!protectedClose&&((cancelBeforeWrite&&sets>0)||(cancelAfterWrite&&writes>0)))throw std::runtime_error("cancelled");}
  void progress(const char*,uint64_t=0,uint64_t=0) override {}
};
inline int runDvdDlSelfTests() {
  int passed=0;
  auto test=[&](bool ok){if(!ok)throw std::runtime_error("Native DVD-DL regression failed at check "+std::to_string(passed+1));++passed;};
  require(validRecorderClientName(RecorderClientName),"The actual recorder client name must satisfy Windows CDROM_EXCLUSIVE_LOCK restrictions");++passed;
  test(!validRecorderClientName(L"FilmDisk DVD+R DL"));
  test(!validRecorderClientName(L"")&&!validRecorderClientName(std::wstring(64,L'A'))&&!validRecorderClientName(L"FilmDisk\nBurn"));
  test(validRecorderClientName(L"FilmDisk DVD DL")&&validRecorderClientName(L"AZaz09 ., :;-_")&&validRecorderClientName(std::wstring(63,L'A')));
  auto rejects=[&](std::function<void()> action){bool failed=false;try{action();}catch(const std::runtime_error&){failed=true;}test(failed);};
  const DvdDlPlan plan{3169776,1635648};
  {TestDlDevice d;auto r=burnDvdDl(d,plan,0,3324);test(d.sets==1&&d.writes==1&&d.closed==2&&r.l0==1635648&&r.comparedSectors==0&&!d.readAfterBoundary);
    auto start=std::find(d.events.begin(),d.events.end(),"write");
    std::vector<std::string> expected{"write","protect","ready","flush-2","ready","flush-0","ready","get-82-0","close-1","ready","close-5","ready"};
    test(size_t(d.events.end()-start)>=expected.size()&&std::equal(expected.begin(),expected.end(),start));}
  {TestDlDevice d;d.ignoreSet=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0);}
  {TestDlDevice d;d.wrongAfter=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.compared==0);}
  {TestDlDevice d;d.wrongPhysical=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.compared==0);}
  for(auto profile:{0x15,0x1b,0x41}) {TestDlDevice d;d.profile=profile;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0&&d.sends==0);}
  {TestDlDevice d;d.used=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0&&d.sends==0);}
  {TestDlDevice d;d.nwa=16;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.sends==0);}
  {TestDlDevice d;d.immutable=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.sends==0);}
  {TestDlDevice d;d.immutable=true;d.l0=plan.l0;auto r=burnDvdDl(d,plan,1,3324);test(d.sets==0&&r.comparedSectors>=1024);}
  {TestDlDevice d;d.l0=1500000;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0);}
  {TestDlDevice d;d.shortInfo=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.sends==0);}
  {TestDlDevice d;d.notClosed=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.compared==0);}
  for(auto opcode:{0x35,0x5b}) {
    TestDlDevice d;d.commandFailures=1;d.failureOpcode=opcode;auto r=burnDvdDl(d,plan,1,3324);
    test(d.writes==1&&d.closed==2&&r.comparedSectors>0&&d.commandFailures==0);
    auto failed=std::find(d.events.begin(),d.events.end(),opcode==0x35?"flush-2":"close-1");
    test(failed!=d.events.end()&&*(failed+1)=="ready"&&*(failed+2)==*failed);
  }
  {TestDlDevice d;d.commandFailures=2;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.compared==0&&d.commandFailures==0);}
  {TestDlDevice d;d.commandFailures=1;d.failureKey=3;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.compared==0&&std::count(d.events.begin(),d.events.end(),"flush-2")==1);}
  {TestDlDevice d;d.cancelAfterWrite=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.closed==2&&d.compared==0);}
  {TestDlDevice d;d.shortWrite=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.closed==0&&d.compared==0);}
  {TestDlDevice d;d.rate=5540;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0);}
  {TestDlDevice d;d.rate=3326;auto r=burnDvdDl(d,plan,1,3324);test(r.comparedSectors==1664);}
  {TestDlDevice d;d.rate=3328;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0);}
  {TestDlDevice d;d.resetAfterWrite=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.closed==0&&d.compared==0);}
  for(auto ascq:{7,8}){TestDlDevice d;d.commandFailures=1;d.failureKey=2;d.failureAsc=4;d.failureAscq=ascq;auto r=burnDvdDl(d,plan,1,3324);test(d.closed==2&&r.comparedSectors==1664);}
  {TestDlDevice d;d.commandFailures=1;d.deferredFailure=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.compared==0&&std::count(d.events.begin(),d.events.end(),"flush-2")==1);}
  {TestDlDevice d;d.cancelBeforeWrite=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==0);}
  {TestDlDevice d;d.badRead=true;rejects([&]{burnDvdDl(d,plan,1,3324);});test(d.writes==1&&d.compared>0);}
  {TestDlDevice d;auto r=burnDvdDl(d,plan,1,3324);test(r.comparedSectors==1664&&d.readAfterBoundary);}
  for(auto level:{0,1,2}) {
    {TestDlDevice d;d.notClosed=true;rejects([&]{burnDvdDl(d,plan,level,3324);});test(d.closed==2&&d.compared==0);}
    {TestDlDevice d;d.wrongPhysical=true;rejects([&]{burnDvdDl(d,plan,level,3324);});test(d.closed==2&&d.compared==0);}
    {TestDlDevice d;d.wrongAfter=true;rejects([&]{burnDvdDl(d,plan,level,3324);});test(d.closed==2&&d.compared==0);}
    {TestDlDevice d;d.shortWrite=true;rejects([&]{burnDvdDl(d,plan,level,3324);});test(d.closed==0&&d.compared==0);}
  }
  {TestDlDevice d;auto r=burnDvdDl(d,plan,2,3324);test(r.comparedSectors==plan.sectors&&d.compared==plan.sectors);}
  for(auto invalid:{DvdDlPlan{3169776,1584895},DvdDlPlan{3169776,1500000},DvdDlPlan{3169775,1635648},DvdDlPlan{5000000,2500000}}) {
    TestDlDevice d;rejects([&]{burnDvdDl(d,invalid,1,3324);});test(d.events.empty());
  }
  {TestDlDevice d;rejects([&]{burnDvdDl(d,plan,3,3324);});test(d.events.empty());}
  {TestDlDevice d;rejects([&]{burnDvdDl(d,plan,1,0);});test(d.sends==0);}
  return passed;
}
} // namespace filmdisk
