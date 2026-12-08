const assert = require('node:assert/strict');
const path = require('node:path');
const { execFileSync } = require('node:child_process');
const helper = process.argv[2] || path.resolve(__dirname, '../tools/bin/dfburn.exe');
// Diagnostic mode only formats HRESULTs. It never creates a recorder or accesses media.
for (const [code, expected, rejected] of [
  ['C0AA020D', /Zeit|timeout/i, /buffer underrun|write stream/i],
  ['C0AA0300', /Datenstrom|buffer underrun/i, /another application/i],
  ['C0AA020F', /Geschwindigkeit|speed/i, /defective/i],
  ['C0AA0211', /interne.*Name/i, /Benutzername|Person/i],
  ['C0AA0007', /Pr.{1,2}fung|verification/i, /success/i],
  ['C0AA0403', /Stream|Abbild/i, /disc is not supported/i],
  ['C0AA0404', /gro.|large/i, /state/i],
  ['C0AA0405', /beschrieben|blank/i, /could not be read/i],
  ['C0AA0406', /unterst.{1,2}tzt|supported/i, /larger/i],
]) {
  const result = JSON.parse(execFileSync(helper, ['error-text', code], { encoding: 'utf8' }).trim());
  assert.equal(result.code, '0x' + code); assert.match(result.message, expected); assert.doesNotMatch(result.message, rejected);
}
console.log('PASS native IMAPI HRESULT meanings: timeout, lost stream, verification, speed and media errors');
