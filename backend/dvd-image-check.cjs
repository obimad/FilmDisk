'use strict';
const fs=require('node:fs'),path=require('node:path');
const {assertSingleLayer,parseIfo,validateVideoEntries}=require('./dvd-safety.cjs');
const {validateRelativeAddresses,validateLayerBreak,imageSha256}=require('./dvd-layer-break.cjs');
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
  const masterTest=process.argv.slice(3).some(arg=>arg==='--master-test'||arg==='--burn-plan');
  if(!masterTest)assertSingleLayer(stat.size);
  const files=directory(video.lba,video.size);
  const readFile=entry=>read(entry.lba*2048,entry.size);
  validateRelativeAddresses({files},readFile);
  let layerBreak=null,master=null;
  if(masterTest&&stat.size>4_700_000_000){
   const sidecar=image+'.dvd-master.json';if(!fs.existsSync(sidecar))throw Error('DVD-DL: Master-Protokoll (.dvd-master.json) fehlt. ISO und Protokoll zusammen aufbewahren oder einen neuen DVD-DL-Master mit FilmDisk erstellen.');if(fs.statSync(sidecar).size>65536)throw Error('DVD-DL: Master-Protokoll zu groß.');
   master=JSON.parse(fs.readFileSync(sidecar,'utf8'));if(master.isoFile!==path.basename(image)||master.bytes!==stat.size)throw Error('DVD-DL: Master-Protokoll gehört nicht zum gewählten ISO.');
   layerBreak=validateLayerBreak(master,files,readFile,stat.size/2048);
  }
  for(const entry of files.filter(row=>/^VTS_\d\d_0\.IFO$/.test(row.name)))parseIfo(read(entry.lba*2048,entry.size));
  let last=-1;const result=await validateVideoEntries(files,entry=>({read:(buffer,size,pos)=>fs.readSync(fd,buffer,0,size,entry.lba*2048+pos),close:()=>{}}),null,f=>{const percent=Math.floor(f*100);if(percent!==last){last=percent;emit({type:'progress',percent,message:'DVD-Abbild: Video-Einsprungpunkte prüfen'});}});
  const after=fs.statSync(image);if(after.size!==stat.size||after.mtimeMs!==stat.mtimeMs)throw Error('Das ISO-Abbild wurde während der Prüfung verändert.');
  if(master){const sha=await imageSha256(image,null,f=>emit({type:'progress',percent:Math.floor(f*100),message:'DVD-Master: SHA256 abgleichen'}));if(sha!==master.sha256)throw Error('DVD-DL: ISO-Prüfsumme stimmt nicht mit dem Master-Protokoll überein.');}
  emit({type:'done',dvd:true,gops:result.gops,layerBreak,bytes:stat.size,masterSha256:master?.sha256??null});
 }finally{fs.closeSync(fd);}
})().catch(error=>{emit({type:'error',message:error.message});process.exitCode=1;});
