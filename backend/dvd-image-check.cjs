'use strict';
const fs=require('node:fs'),path=require('node:path');
const {assertSingleLayer,parseIfo,validateVideoEntries}=require('./dvd-safety.cjs');
const emit=value=>process.stdout.write(JSON.stringify(value)+'\n');
(async()=>{
 const image=process.argv[2];if(!image||path.extname(image).toLowerCase()!=='.iso')throw Error('Eine lokale ISO-Datei wählen.');
 const stat=fs.statSync(image);if(!stat.isFile())throw Error('Keine reguläre ISO-Datei.');
 const fd=fs.openSync(image,'r');
 const read=(position,size)=>{if(!Number.isSafeInteger(position)||!Number.isSafeInteger(size)||position<0||size<0||size>16*1024*1024||position+size>stat.size)throw Error('ISO-Verweis außerhalb der Datei.');const buffer=Buffer.alloc(size);let offset=0;while(offset<size){const count=fs.readSync(fd,buffer,offset,size-offset,position+offset);if(!count)throw Error('ISO unvollständig gelesen.');offset+=count;}return buffer;};
 try{
  const pvd=read(16*2048,2048);
  if(pvd[0]!==1||pvd.toString('ascii',1,6)!=='CD001'){
   const ids=read(16*2048,Math.min(65536,stat.size-16*2048)).toString('ascii');
   if(ids.includes('NSR02'))throw Error('UDF-1.02-Abbild ohne prüfbare DVD-Bridge: Keine DVD-Freigabe.');
   emit({type:'done',dvd:false});return;
  }
  function directory(lba,size){if(size>1024*1024)throw Error('Ungültige ISO-Verzeichnisgröße.');const b=read(lba*2048,size),rows=[];for(let i=0;i<b.length;){const n=b[i];if(!n){i=(Math.floor(i/2048)+1)*2048;continue;}if(n<34||i+n>b.length)throw Error('Ungültiger ISO-Verzeichniseintrag.');rows.push({name:b.subarray(i+33,i+33+b[i+32]).toString('latin1').replace(/;\d+$/,''),lba:b.readUInt32LE(i+2),size:b.readUInt32LE(i+10),directory:!!(b[i+25]&2)});i+=n;}return rows;}
  const root=directory(pvd.readUInt32LE(158),pvd.readUInt32LE(166)),video=root.find(row=>row.directory&&row.name==='VIDEO_TS');
  if(!video){emit({type:'done',dvd:false});return;}
  assertSingleLayer(stat.size);
  const files=directory(video.lba,video.size);
  for(const entry of files.filter(row=>/^VTS_\d\d_0\.IFO$/.test(row.name)))parseIfo(read(entry.lba*2048,entry.size));
  let last=-1;const result=await validateVideoEntries(files,entry=>({read:(buffer,size,pos)=>fs.readSync(fd,buffer,0,size,entry.lba*2048+pos),close:()=>{}}),null,f=>{const percent=Math.floor(f*100);if(percent!==last){last=percent;emit({type:'progress',percent,message:'DVD-Abbild: Video-Einsprungpunkte prüfen'});}});
  const after=fs.statSync(image);if(after.size!==stat.size||after.mtimeMs!==stat.mtimeMs)throw Error('Das ISO-Abbild wurde während der Prüfung verändert.');
  emit({type:'done',dvd:true,gops:result.gops});
 }finally{fs.closeSync(fd);}
})().catch(error=>{emit({type:'error',message:error.message});process.exitCode=1;});
