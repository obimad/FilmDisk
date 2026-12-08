'use strict';
const assert=require('node:assert/strict'),path=require('node:path'),{spawnSync}=require('node:child_process');
const helper=process.argv[2]||path.resolve(__dirname,'../tools/bin/dfburn.exe');
const regressions=spawnSync(helper,['completion-self-test'],{encoding:'utf8',windowsHide:true});
assert.equal(regressions.status,0,regressions.stdout+regressions.stderr);
const tested=JSON.parse(regressions.stdout.trim());assert.ok(tested.passed>=20);
for(const [args,eject] of [[[],true],[['--no-eject'],false]]){
 const result=spawnSync(helper,['completion-option',...args],{encoding:'utf8',windowsHide:true});
 assert.equal(result.status,0,'Completion options must be tested without device access: '+result.stdout+result.stderr);
 const value=JSON.parse(result.stdout.trim());assert.equal(value.eject,eject);assert.equal(value.noDeviceAccess,true);
}
console.log('PASS burn cleanup ordering, error preservation and cancellation: '+tested.passed+'; default ejection and explicit CLI opt-out');
