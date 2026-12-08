'use strict';
const assert=require('node:assert/strict'),path=require('node:path'),{spawnSync}=require('node:child_process');
const helper=process.argv[2]||path.resolve(__dirname,'../tools/bin/dfburn.exe');
const test=spawnSync(helper,['dvd-dl-self-test'],{encoding:'utf8',windowsHide:true});
assert.equal(test.status,0,'Native DVD-DL regression scenarios must pass: '+test.stdout+test.stderr);
const result=JSON.parse(test.stdout.trim());
assert.equal(result.type,'dvd-dl-self-test');
assert.ok(result.passed>=15,'Cover failed readback, bad media, wrong boundary, cancellation and successful verification');
const capabilities=spawnSync(helper,['dvd-dl-capabilities'],{encoding:'utf8',windowsHide:true});
assert.equal(capabilities.status,0,capabilities.stdout+capabilities.stderr);
const capability=JSON.parse(capabilities.stdout.trim());assert.equal(capability.fixedLayerBreak,true);assert.equal(capability.noDeviceAccess,true);
assert.equal(capability.clientNameValid,true);
assert.equal(capability.protocol,4);assert.equal(capability.completionEject,true);assert.equal(capability.safetyChecks,true);assert.equal(capability.verificationModes,true);
if(process.argv[3]) {
  // Invalid recorder ID is a second safeguard: this cannot write a real disc.
  const missing=spawnSync(helper,['burn',process.argv[3],'__no_physical_recorder__'],{encoding:'utf8',windowsHide:true});
  assert.notEqual(missing.status,0);assert.match(JSON.parse(missing.stdout.trim().split(/\r?\n/).at(-1)).message,/DVD-DL braucht eine gepruefte, feste Schichtgrenze/);
}
console.log('PASS native DVD-DL protocol and failure regressions: '+result.passed);
