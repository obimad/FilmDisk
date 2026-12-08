'use strict';
const assert=require('node:assert/strict'),path=require('node:path'),{spawnSync}=require('node:child_process');
const helper=process.argv[2]||path.resolve(__dirname,'../tools/bin/dfburn.exe');
const result=spawnSync(helper,['dvd-dl-adapter-self-test'],{encoding:'utf8',windowsHide:true});
assert.equal(result.status,0,result.stdout+result.stderr);
const value=JSON.parse(result.stdout.trim());assert.equal(value.noDeviceAccess,true);assert.ok(value.passed>=20);
console.log('PASS actual adapter safety functions, sense, readiness, CDBs and watchdog: '+value.passed);
