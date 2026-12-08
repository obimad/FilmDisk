#pragma once
#include "scsi_safety.h"
#include <functional>
namespace filmdisk {
inline int runScsiSafetyTests() {
  int passed=0;auto test=[&](bool ok){if(!ok)throw std::runtime_error("SCSI adapter safety regression");++passed;};
  auto rejects=[&](std::function<void()> f){bool rejected=false;try{f();}catch(const std::runtime_error&){rejected=true;}test(rejected);};
  std::vector<uint8_t> b(18);auto s=decodeSense(b.data(),b.size());test(s.valid&&s.empty&&readiness(true,s,true)==ReadyState::Ready);
  b[0]=0x70;b[7]=10;b[2]=3;b[12]=0x11;b[13]=5;s=decodeSense(b.data(),b.size());test(s.valid&&!s.deferred&&s.key==3&&s.asc==17&&s.ascq==5&&s.raw.size()==36);
  test(readiness(false,s,false)==ReadyState::Fatal);
  b[0]=0x71;s=decodeSense(b.data(),b.size());test(s.deferred&&readiness(true,s,false)==ReadyState::Fatal);
  for(auto response:{0x72,0x73}){std::vector<uint8_t> d{uint8_t(response),3,0x11,5,0,0,0,0};s=decodeSense(d.data(),d.size());test(s.valid&&s.key==3&&s.asc==17&&s.ascq==5&&s.deferred==(response==0x73));}
  test(!decodeSense(b.data(),7).valid);test(decodeSense(b.data(),14).valid&&decodeSense(b.data(),14).truncated);
  for(auto length:{0x10,0x18}){b[0]=0x70;b[7]=uint8_t(length);s=decodeSense(b.data(),18);test(s.valid&&s.truncated&&s.key==3&&s.asc==17);}
  test(!decodeSense(b.data(),13).valid);b[7]=5;test(!decodeSense(b.data(),18).valid);
  {std::vector<uint8_t> d{0x72,2,4,8,0,0,0,24};s=decodeSense(d.data(),8);test(s.valid&&s.truncated&&s.key==2&&s.asc==4&&s.ascq==8);}
  for(auto pair:{std::pair<uint32_t,uint32_t>{1352,2770},{2028,4155},{4057,8310},{4058,8310},{1623,3324},{2705,5540}})test(matchesWriteSpeed(pair.second,writeKBpsFromSectors(pair.first)));
  test(!matchesWriteSpeed(5540,3324)&&!matchesWriteSpeed(0,3324)&&!matchesWriteSpeed(8314,8310));
  b[0]=0x74;test(!decodeSense(b.data(),18).valid);
  for(auto asc:{0x28,0x29}) {b.assign(18,0);b[0]=0x70;b[7]=10;b[2]=6;b[12]=uint8_t(asc);s=decodeSense(b.data(),18);test(readiness(false,s,false)==ReadyState::Attention);test(readiness(false,s,true)==ReadyState::Fatal);}
  b[2]=2;b[12]=4;b[13]=7;s=decodeSense(b.data(),18);test(readiness(false,s,true)==ReadyState::Waiting);
  test(retryableFinalization(11,0x4e,0,false));test(retryableFinalization(2,4,7,false));test(retryableFinalization(2,4,8,false));
  test(!retryableFinalization(11,0x4e,0,true));test(!retryableFinalization(3,0x11,5,false));
  test(read10Command(0x12345678,0x1234)==std::vector<uint8_t>({0x28,0,0x12,0x34,0x56,0x78,0,0x12,0x34,0}));
  rejects([&]{read10Command(0,0);});rejects([&]{read10Command(UINT32_MAX,2);});
  std::vector<uint8_t> mode(40);mode[1]=38;mode[8]=0x2a;mode[9]=30;mode[36]=0x15;mode[37]=0xa4;
  test(currentWriteKBps(mode)==5540);mode[37]=0;mode[36]=0;rejects([&]{currentWriteKBps(mode);});mode.resize(20);rejects([&]{currentWriteKBps(mode);});
  WriteProgressWatchdog watch(100,1000);test(!watch.expired(1099));watch.advance(500,10);watch.advance(800,10);test(!watch.expired(1499));test(watch.expired(1500));test(!watch.expired(2500));
  {WriteLifecycle life;test(life.finish()==WriteState::Running&&!life.stall()&&!life.running());}
  {WriteLifecycle life;test(life.stall()&&!life.stall()&&life.finish()==WriteState::Stalled&&!life.running());}
  {std::vector<uint8_t> v(18);auto sense=decodeSense(v.data(),v.size());
    test(mediaPresence(true,false,sense)==MediaPresence::Present);
    test(mediaPresence(false,false,sense)==MediaPresence::Unknown);
    test(mediaPresence(false,true,sense)==MediaPresence::Absent);
    v[0]=0x70;v[7]=10;v[2]=2;v[12]=0x3a;sense=decodeSense(v.data(),18);
    test(mediaPresence(true,false,sense)==MediaPresence::Absent);test(mediaPresence(false,false,sense)==MediaPresence::Absent);
    v[0]=0x71;test(mediaPresence(false,false,decodeSense(v.data(),18))==MediaPresence::Unknown);
    v[0]=0x70;v[12]=4;test(mediaPresence(false,false,decodeSense(v.data(),18))==MediaPresence::Unknown);
    v[2]=6;v[12]=0x28;test(mediaPresence(false,false,decodeSense(v.data(),18))==MediaPresence::Unknown);
    v[2]=2;v[12]=0x3a;test(mediaPresence(false,true,decodeSense(v.data(),13))==MediaPresence::Unknown);
    v={0x72,2,0x3a,2,0,0,0,0};test(mediaPresence(true,false,decodeSense(v.data(),8))==MediaPresence::Absent);
  }
  return passed;
}
}
