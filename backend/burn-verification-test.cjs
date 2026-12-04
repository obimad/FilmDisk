const assert = require('node:assert/strict');
const path = require('node:path');
const { spawnSync } = require('node:child_process');
const helper = process.argv[2] || path.resolve(__dirname, '../tools/bin/dfburn.exe');
// Pure argument diagnostics, no recorder creation, media queries, or physical reads.
for (const [args, expected] of [
  [[], 0], [['--verification', 'none'], 0], [['--verification', 'quick'], 1], [['--verification', 'full'], 2], [['--verify'], 2],
]) {
  const result = spawnSync(helper, ['verification-option', ...args], { encoding: 'utf8' });
  assert.equal(result.status, 0, result.stdout + result.stderr);
  assert.equal(JSON.parse(result.stdout.trim()).level, expected);
}
for (const args of [['--verification'], ['--verification', 'invalid'], ['--verification', 'quick', '--verify'], ['--verification', 'none', '--verification', 'full']]) {
  const result = spawnSync(helper, ['verification-option', ...args], { encoding: 'utf8' });
  assert.notEqual(result.status, 0); assert.equal(JSON.parse(result.stdout.trim()).type, 'error');
}
console.log('PASS native verification arguments: none=0, quick=1, full=2, legacy full, invalid/conflicting options rejected without device access');
