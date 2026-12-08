#pragma once
#include <exception>

namespace filmdisk {
enum class CompletionAction { Ready, AllowRemoval, Eject, EnableMcn, ReleaseExclusive };

// Device-free policy shared by both native burn paths. Cleanup never replaces
// the burn/verification exception. MCN stays disabled until after tray opening.
struct BurnCompletion {
  bool ejectRequested=true,locked=false,mcn=false,prevented=false,writeStarted=false,finished=false,ejected=false;
  template<class Action,class Warning> void finish(Action action,Warning warning) {
    if(finished)return;
    finished=true;
    auto attempt=[&](CompletionAction step) {
      try {action(step);return true;}
      catch(...) {warning(step,std::current_exception());return false;}
    };
    bool ready=true;
    if(writeStarted&&(ejectRequested||prevented))ready=attempt(CompletionAction::Ready);
    // Do not actively re-enable notifications or release exclusivity while the
    // recorder may still be closing. OS teardown may release these at exit;
    // we cannot promise an indefinite device lock across process termination.
    if(!ready)return;
    bool removable=!prevented;
    if(prevented&&ready)removable=attempt(CompletionAction::AllowRemoval);
    if(writeStarted&&ejectRequested&&ready&&removable)ejected=attempt(CompletionAction::Eject);
    if(mcn)attempt(CompletionAction::EnableMcn);
    if(locked)attempt(CompletionAction::ReleaseExclusive);
  }
};
}
