'use strict';
// Copy only IFO/BUP metadata. VOB placeholders contain no original video/audio.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {prepareDvdMaster,validateLayerBreak,validateRelativeAddresses}=require('./dvd-layer-break.cjs');
const {parseIfo}=require('./dvd-safety.cjs');
const {planDvdImage}=require('./vendor/discforge/src/core/dvdiso');
const source=path.resolve(process.argv[2]),target=path.resolve(process.argv[3]);
if(fs.existsSync(target))throw Error('Fresh fixture folder required.');
fs.mkdirSync(path.join(target,'VIDEO_TS'),{recursive:true});
const originals=new Map();
for(const name of fs.readdirSync(path.join(source,'VIDEO_TS'))){
 const input=path.join(source,'VIDEO_TS',name),out=path.join(target,'VIDEO_TS',name);
 if(/\.(IFO|BUP)$/.test(name)){const b=fs.readFileSync(input);originals.set(name,b);fs.writeFileSync(out,b);}
 else if(/\.VOB$/.test(name)){const fd=fs.openSync(out,'wx');fs.ftruncateSync(fd,fs.statSync(input).size);fs.closeSync(fd);}
}
const master=prepareDvdMaster(target,'NEUTRAL_TEST');assert.ok(master);assert.equal(master.l0Sectors%16,0);
const layout=planDvdImage(target,'NEUTRAL_TEST',{videoPaddingSectors:master.videoPaddingSectors,alignTotalSectors:16});
validateRelativeAddresses(layout);const reader=f=>fs.readFileSync(path.join(target,'VIDEO_TS',f.name));
const result=validateLayerBreak(master,layout.files,reader,layout.total);assert.equal(result.physicalPlayerApproved,false);
const broken=structuredClone(master);broken.l0Sectors+=16;assert.throws(()=>validateLayerBreak(broken,layout.files,reader,layout.total),/Zellgrenze/);
const selected=layout.files.find(f=>f.name===master.ifoName),b=reader(selected),ifo=parseIfo(b),cell=ifo.pgcs[master.pgc-1].cells[master.cell-1];
b[cell.offset]|=8;fs.writeFileSync(selected.abs,b);fs.writeFileSync(selected.abs.replace('.IFO','.BUP'),b);
assert.throws(()=>validateLayerBreak(master,layout.files,reader,layout.total),/Zellgrenze/);
for(const [name,bytes] of originals)assert.ok(bytes.equals(fs.readFileSync(path.join(source,'VIDEO_TS',name))),'Original IFO/BUP untouched');
console.log('PASS real-size DVD-DL metadata fixture: planning, IFO/BUP, physical LBA, alignment, rejection of wrong L0/seamless, originals unchanged');
console.log(JSON.stringify(master));
