'use strict';
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const {planDvdImage}=require('./vendor/discforge/src/core/dvdiso');
const {parseIfo,SINGLE_LAYER_LIMIT}=require('./dvd-safety.cjs');
const SECTOR=2048,MAX_L0=2_086_912,MAX_TOTAL=4_173_824;

function chooseLayerBreak(totalSectors,cells){
 if(!Number.isSafeInteger(totalSectors)||totalSectors<=0||totalSectors>MAX_TOTAL)throw Error('DVD-DL: Kapazität für DVD+R DL überschritten.');
 const candidates=[];
 for(const cell of cells){
  if(!Number.isSafeInteger(cell.lba)||cell.lba<=0||cell.lba>=totalSectors)continue;
  const padding=(16-cell.lba%16)%16,l0=cell.lba+padding,total=Math.ceil((totalSectors+padding)/16)*16;
  if(total<=MAX_TOTAL&&l0<=MAX_L0&&l0>=total-l0)candidates.push({...cell,l0Sectors:l0,totalSectors:total,videoPaddingSectors:padding});
 }
 candidates.sort((a,b)=>a.l0Sectors-b.l0Sectors);
 if(!candidates.length)throw Error('DVD-DL: Kein zulässiger Zellanfang für einen ECC-ausgerichteten Layer-Break vorhanden.');
 return candidates[0];
}

function validateRelativeAddresses(layout,read=file=>fs.readFileSync(file.abs)){
 const files=new Map(layout.files.map(f=>[f.name,f])),vmg=files.get('VIDEO_TS.IFO');
 if(!vmg)throw Error('DVD: VMG fehlt.');
 const data=read(vmg),tt=data.readUInt32BE(0xc4)*SECTOR;
 if(data.toString('ascii',0,12)!=='DVDVIDEO-VMG'||tt+8>data.length)throw Error('DVD: Ungültige VMG-Titeltabelle.');
 for(let n=0;n<data.readUInt16BE(tt);n++){
  const at=tt+8+n*12;if(at+12>data.length)throw Error('DVD: VMG-Titeltabelle unvollständig.');
  const file=files.get(`VTS_${String(data[at+6]).padStart(2,'0')}_0.IFO`);
  if(!file||data.readUInt32BE(at+8)!==file.lba-vmg.lba)throw Error('DVD: VTS-Sektoradresse stimmt nicht mit dem ISO-Layout überein.');
 }
 for(const file of layout.files.filter(f=>f.name==='VIDEO_TS.IFO'||/^VTS_\d\d_0\.IFO$/.test(f.name))){
  const b=read(file),isVmg=file.name==='VIDEO_TS.IFO',prefix=isVmg?'VIDEO_TS':file.name.slice(0,6);
  const backup=files.get(isVmg?'VIDEO_TS.BUP':prefix+'_0.BUP');
  if(!backup||!b.equals(read(backup)))throw Error('DVD: IFO und BUP stimmen nicht überein.');
  if(b.readUInt32BE(12)!==backup.lba+backup.size/SECTOR-file.lba-1)throw Error('DVD: Endsektor des Titelsets stimmt nicht.');
  for(const [offset,name] of [[0xc0,isVmg?'VIDEO_TS.VOB':prefix+'_0.VOB'],...(!isVmg?[[0xc4,prefix+'_1.VOB']]:[])]){
   const target=files.get(name);if(b.readUInt32BE(offset)!==(target?target.lba-file.lba:0))throw Error('DVD: VOB-Sektoradresse stimmt nicht mit dem ISO-Layout überein.');
  }
  if(!isVmg){const vobs=layout.files.filter(f=>new RegExp('^'+prefix+'_[1-9]\\.VOB$').test(f.name)).sort((a,b)=>a.name.localeCompare(b.name));for(let n=1;n<vobs.length;n++)if(vobs[n].lba!==vobs[n-1].lba+vobs[n-1].size/SECTOR)throw Error('DVD: Titel-VOB-Dateien sind nicht zusammenhängend.');}
 }
}

function prepareDvdMaster(folder,label){
 const initial=planDvdImage(folder,label);validateRelativeAddresses(initial);
 if(initial.total*SECTOR<=SINGLE_LAYER_LIMIT)return null;
 const candidates=[];
 for(const file of initial.files.filter(f=>/^VTS_\d\d_0\.IFO$/.test(f.name))){
  const vob=initial.files.find(f=>f.name===file.name.replace('_0.IFO','_1.VOB'));if(!vob)continue;
  const ifo=parseIfo(fs.readFileSync(file.abs));
  ifo.pgcs.forEach((pgc,p)=>pgc.cells.forEach((c,n)=>candidates.push({lba:vob.lba+c.first,vts:Number(file.name.slice(4,6)),ifoName:file.name,pgc:p+1,cell:n+1,time:c.start,firstSector:c.first})));
 }
 const chosen=chooseLayerBreak(initial.total,candidates),file=initial.files.find(f=>f.name===chosen.ifoName),buffer=fs.readFileSync(file.abs),parsed=parseIfo(buffer);
 // Shared cell references must agree about the same physical cell's playback mode.
 for(const pgc of parsed.pgcs)for(const cell of pgc.cells)if(cell.first===chosen.firstSector)buffer[cell.offset]&=~8;
 for(const name of [chosen.ifoName,chosen.ifoName.replace('.IFO','.BUP')])fs.writeFileSync(path.join(folder,'VIDEO_TS',name),buffer);
 const layout=planDvdImage(folder,label,{videoPaddingSectors:chosen.videoPaddingSectors,alignTotalSectors:16});validateRelativeAddresses(layout);
 if(layout.total!==chosen.totalSectors)throw Error('DVD-DL: Masterlayout hat sich nach der Planung geändert.');
 return {version:1,medium:'DVD+R DL',trackPath:'OTP',physicalPlayerApproved:false,...chosen};
}

async function imageSha256(file,ctx,onProgress=()=>{}){
 const hash=crypto.createHash('sha256'),total=fs.statSync(file).size;let bytes=0;
 for await(const chunk of fs.createReadStream(file,{highWaterMark:8*1024*1024})){ctx?.check();hash.update(chunk);bytes+=chunk.length;onProgress(bytes/total);}
 return hash.digest('hex');
}

function validateLayerBreak(manifest,files,read,totalSectors){
 if(manifest.version!==1||manifest.medium!=='DVD+R DL'||manifest.trackPath!=='OTP'||manifest.totalSectors!==totalSectors||totalSectors%16||totalSectors>MAX_TOTAL)throw Error('DVD-DL: Ungültiges Master-Protokoll.');
 const l0=manifest.l0Sectors;
 if(!Number.isSafeInteger(l0)||l0%16||l0>MAX_L0||l0<totalSectors-l0)throw Error('DVD-DL: Ungültige Layer-Kapazitäten.');
 const file=files.find(f=>f.name===manifest.ifoName),vob=files.find(f=>f.name===manifest.ifoName.replace('_0.IFO','_1.VOB'));
 if(!file||!vob)throw Error('DVD-DL: Titelset des Layer-Break fehlt.');
 const buffer=read(file),ifo=parseIfo(buffer),cell=ifo.pgcs[manifest.pgc-1]?.cells[manifest.cell-1];
 const backup=files.find(f=>f.name===manifest.ifoName.replace('.IFO','.BUP'));
 if(!backup||!buffer.equals(read(backup)))throw Error('DVD-DL: IFO/BUP des Layer-Break stimmen nicht überein.');
 if(!cell||cell.seamless||cell.first!==manifest.firstSector||vob.lba+cell.first!==l0)throw Error('DVD-DL: Layer-Break liegt nicht auf der geplanten nicht-nahtlosen Zellgrenze.');
 return {l0Sectors:l0,l1Sectors:totalSectors-l0,vts:manifest.vts,pgc:manifest.pgc,cell:manifest.cell,time:cell.start,physicalPlayerApproved:false};
}
module.exports={chooseLayerBreak,prepareDvdMaster,validateRelativeAddresses,validateLayerBreak,imageSha256};
