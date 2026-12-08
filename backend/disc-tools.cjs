'use strict';
const fs=require('node:fs'),path=require('node:path');
const {makeIso}=require('./vendor/discforge/src/core/disc');
const {JobContext}=require('./vendor/discforge/src/core/util');
const {writeDvdIso}=require('./vendor/discforge/src/core/dvdiso');
const {assertSingleLayer,validateDvdFolder}=require('./dvd-safety.cjs');
let lastPercent=0;
const emit=(percent,message)=>{lastPercent=Math.max(lastPercent,percent);process.stdout.write(JSON.stringify({percent:lastPercent,message})+'\n');};
(async()=>{
 const job=JSON.parse(fs.readFileSync(process.argv[2],'utf8').replace(/^\uFEFF/,''));
 const source=path.resolve(job.source),target=path.resolve(job.destination);
 if(!fs.statSync(source).isDirectory()||fs.existsSync(target)||!target.toLowerCase().endsWith('.iso'))throw Error('Ungültiger Disc-Ordner oder Ausgabeziel existiert bereits.');
 const partial=target+'.partial';if(fs.existsSync(partial))throw Error('Eine unvollständige Ausgabe existiert bereits. Bitte einen neuen Namen wählen.');
 const ctx=new JobContext({onLog:message=>emit(0,message)});emit(0,'Vorhandene Disc-Dateien als ISO verpacken – keine Neukodierung …');
 if(job.kind==='dvd'){
  const {dirSize}=require('./vendor/discforge/src/core/util');assertSingleLayer(dirSize(source));
  await validateDvdFolder(source,ctx,f=>emit(f*20,'DVD-Video vor ISO-Erstellung prüfen …'));
  await writeDvdIso(source,partial,job.label||'DISC',{ctx,onProgress:f=>emit(20+79*f,'DVD-ISO schreiben …')});
 }else await makeIso(ctx,source,partial,job.label||'DISC','bd',f=>emit(Math.min(99,f*100),'ISO schreiben … '+(f*100).toFixed(1)+' %'));
 fs.renameSync(partial,target);emit(100,'ISO fertig: '+target);
})().catch(e=>{process.stderr.write(e.stack+'\n');process.exitCode=1;});
