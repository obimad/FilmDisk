#pragma once
#include "burn_completion.h"
#include "dvd_dl_protocol.h"
#include <functional>

namespace filmdisk {
inline int runBurnCompletionTests() {
  int passed=0;
  auto test=[&](bool ok){require(ok,"Burn completion regression failed");++passed;};
  using A=CompletionAction;
  for(bool cancelled:{false,true}) {
    BurnCompletion c;c.locked=c.mcn=c.prevented=c.writeStarted=true;
    std::vector<A> actions;int warnings=0;
    auto run=[&]{c.finish([&](A a){actions.push_back(a);},[&](A,std::exception_ptr){++warnings;});};
    try {if(cancelled)throw std::runtime_error("original cancellation");run();}
    catch(const std::runtime_error& e){run();test(std::string(e.what())=="original cancellation");}
    run();
    test(actions==std::vector<A>{A::Ready,A::AllowRemoval,A::Eject,A::EnableMcn,A::ReleaseExclusive}&&warnings==0&&c.ejected);
  }
  {BurnCompletion c;c.locked=c.mcn=c.prevented=true;std::vector<A> actions;
    c.finish([&](A a){actions.push_back(a);},[](A,std::exception_ptr){});
    test(actions==std::vector<A>{A::AllowRemoval,A::EnableMcn,A::ReleaseExclusive}&&!c.ejected);}
  {BurnCompletion c;int accesses=0;c.finish([&](A){++accesses;},[](A,std::exception_ptr){});test(accesses==0);}
  {BurnCompletion c;c.writeStarted=c.mcn=true;std::vector<A> actions;
    c.finish([&](A a){actions.push_back(a);},[](A,std::exception_ptr){});
    test(actions==std::vector<A>{A::Ready,A::Eject,A::EnableMcn}&&c.ejected);}
  {BurnCompletion c;c.locked=c.mcn=c.prevented=c.writeStarted=true;c.ejectRequested=false;std::vector<A> actions;
    c.finish([&](A a){actions.push_back(a);},[](A,std::exception_ptr){});
    test(actions==std::vector<A>{A::Ready,A::AllowRemoval,A::EnableMcn,A::ReleaseExclusive}&&!c.ejected);}
  for(auto bad:{A::Ready,A::AllowRemoval,A::Eject,A::EnableMcn,A::ReleaseExclusive}) {
    BurnCompletion c;c.locked=c.mcn=c.prevented=c.writeStarted=true;
    std::vector<A> actions;int warnings=0;
    auto cleanup=[&]{c.finish([&](A a){actions.push_back(a);if(a==bad)throw std::runtime_error("cleanup failure");},[&](A,std::exception_ptr){++warnings;});};
    try {throw std::runtime_error("original verification failure");}
    catch(const std::runtime_error& e){cleanup();test(std::string(e.what())=="original verification failure");}
    cleanup();test(warnings==1&&(bad==A::Ready?actions==std::vector<A>{A::Ready}:actions.back()==A::ReleaseExclusive));
    test(c.ejected==(bad==A::EnableMcn||bad==A::ReleaseExclusive));
    if(bad==A::Ready)test(std::find(actions.begin(),actions.end(),A::AllowRemoval)==actions.end()&&c.mcn&&c.locked);
  }
  return passed;
}
}
