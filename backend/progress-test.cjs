'use strict';
const assert=require('node:assert/strict');
const {run}=require('./vendor/discforge/src/core/util');
const {runFfmpeg}=require('./progress.cjs');
(async()=>{
 const lines=[];
 await run(null,process.execPath,['-e',"process.stdout.write('out_t');setTimeout(()=>{process.stdout.write('ime_us=500000\\nprogress=continue\\nlast');},100)"],{onLine:s=>lines.push(s)});
 assert.deepEqual(lines,['out_time_us=500000','progress=continue','last']);
 console.log('PASS Prozessausgabe setzt getrennte Datenpakete korrekt zu Zeilen zusammen');
 if(process.argv[2]){
   const ticks=[];await runFfmpeg(null,{ffmpeg:process.argv[2]},['-hide_banner','-loglevel','error','-re','-f','lavfi','-i','color=size=64x64:rate=25','-t','2','-f','null','NUL'],2,'Live-Test',(f,s)=>ticks.push({f,s}));
   assert.ok(ticks.length>=4);assert.equal(ticks.at(-1).f,1);assert.ok(ticks.slice(1).every((x,i)=>x.f>=ticks[i].f));assert.ok(ticks.some(x=>x.s.includes('Rest ca.')));
   console.log(`PASS echter FFmpeg-Lauf liefert ${ticks.length} monotone Fortschrittsmeldungen mit Restzeit`);
 }
})().catch(e=>{console.error(e);process.exitCode=1;});
