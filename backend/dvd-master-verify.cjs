'use strict';
// Read-only verification of the actual ISO and its authored source files.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),assert=require('node:assert/strict'),{spawn}=require('node:child_process');
const {parseIfo}=require('./dvd-safety.cjs');
const iso=path.resolve(process.argv[2]),work=path.resolve(process.argv[3]),out=path.resolve(process.argv[4]);
fs.mkdirSync(out,{recursive:true});
const root=path.resolve(__dirname,'..'),ffmpeg=process.argv[5]?path.resolve(process.argv[5]):path.join(root,'tools/bin/ffmpeg/ffmpeg.exe');
const job=JSON.parse(fs.readFileSync(path.join(work,'job.json'),'utf8').replace(/^\uFEFF/,'')),result=JSON.parse(fs.readFileSync(path.join(work,'result.json')));
const report={isoFile:path.basename(iso),started:new Date().toISOString(),tests:[],complete:false,physicalPlayerApproved:false};
const save=()=>fs.writeFileSync(path.join(out,'structure-and-decode.json'),JSON.stringify(report,null,2));
const passed=(test,data={})=>{report.tests.push({test,...data});save();console.log('PASS '+test+' '+JSON.stringify(data));};
function command(exe,args,label){return new Promise((resolve,reject)=>{
 const child=spawn(exe,args,{windowsHide:true}),log=fs.createWriteStream(path.join(out,label+'.log'));let stdout='',stderr='';
 child.stdout.on('data',b=>{const s=b.toString();stdout+=s;log.write(s);});child.stderr.on('data',b=>{stderr=(stderr+b.toString()).slice(-4000);log.write(b);});
 child.on('error',reject);child.on('close',code=>{log.end();if(code)reject(Error(label+': '+stderr));else resolve(stdout);});
});}
(async()=>{
 await command(process.execPath,[path.join(__dirname,'dvd-image-check.cjs'),iso,'--master-test'],'iso-safety');
 passed('actual-ISO video headers, IFO/BUP, relative sectors, layer boundary and SHA256');
 const fd=fs.openSync(iso,'r'),stat=fs.fstatSync(fd),read=(pos,size)=>{assert.ok(pos>=0&&size>=0&&size<=16*1024*1024&&pos+size<=stat.size);const b=Buffer.alloc(size);fs.readSync(fd,b,0,size,pos);return b;};
 const directory=(lba,size)=>{const b=read(lba*2048,size),rows=[];for(let i=0;i<b.length;){const n=b[i];if(!n){i=(Math.floor(i/2048)+1)*2048;continue;}assert.ok(n>=34&&i+n<=b.length);const name=b.subarray(i+33,i+33+b[i+32]).toString('latin1').replace(/;\d+$/,'');if(name!=='\x00'&&name!=='\x01')rows.push({name,lba:b.readUInt32LE(i+2),size:b.readUInt32LE(i+10)});i+=n;}return rows;};
 const pvd=read(16*2048,2048),video=directory(pvd.readUInt32LE(158),pvd.readUInt32LE(166)).find(f=>f.name==='VIDEO_TS'),files=directory(video.lba,video.size);
 try{
  // Every authored byte must be present in the image before decoding the folder.
  const buffer=Buffer.alloc(8*1024*1024);
  for(const entry of files){
   const file=path.join(work,'authored','VIDEO_TS',entry.name),s=fs.statSync(file);assert.equal(s.size,entry.size);
   const original=fs.openSync(file,'r'),a=crypto.createHash('sha256'),b=crypto.createHash('sha256');
   try{for(let pos=0;pos<entry.size;pos+=buffer.length){const size=Math.min(buffer.length,entry.size-pos);assert.equal(fs.readSync(fd,buffer,0,size,entry.lba*2048+pos),size);a.update(buffer.subarray(0,size));assert.equal(fs.readSync(original,buffer,0,size,pos),size);b.update(buffer.subarray(0,size));}}finally{fs.closeSync(original);}
   assert.equal(a.digest('hex'),b.digest('hex'),entry.name+' must match actual ISO');
  }
  passed('all authored files byte-identical with actual ISO', {files:files.length});
  if(job.project.LockIntro&&job.project.Media.some(m=>m.Role==='Intro')){
   const intro=files.find(f=>f.name==='VTS_02_0.IFO'),b=read(intro.lba*2048,intro.size),table=b.readUInt32BE(0xcc)*2048,pgc=table+b.readUInt32BE(table+12);
   assert.equal(b.readUInt32BE(pgc+8),0x01ffffff,'Intro PGC user-operation prohibitions');
   const signature=Buffer.from([0,0,1,0xbf,3,0xd4,0]);let navs=0;
   for(const vob of files.filter(f=>/^VTS_02_[1-9]\.VOB$/.test(f.name)))for(let pos=0;pos<vob.size;pos+=8*1024*1024){const data=read(vob.lba*2048+pos,Math.min(8*1024*1024,vob.size-pos));for(let at=0;(at=data.indexOf(signature,at))>=0;at+=signature.length){assert.equal(data.readUInt32BE(at+15),0x01ffffff,'Intro NAV user-operation prohibitions');navs++;}}
   assert.ok(navs>0);passed('intro skip-prohibition masks present in actual IFO and every NAV',{navs});
  }
  const main=files.find(f=>f.name==='VTS_01_0.IFO'),ifo=parseIfo(read(main.lba*2048,main.size));
  const planned=result.resolvedDvdChapters;
  assert.equal(ifo.titles.length,planned.length);
  for(let n=0;n<planned.length;n++)assert.equal(ifo.titles[n].length,planned[n].seconds.length);
  passed('actual chapter tables match resolved project', {chapters:ifo.titles.map(t=>t.length)});
  for(const entry of files.filter(f=>/^VTS_\d\d_0\.IFO$/.test(f.name))){
   const tables=parseIfo(read(entry.lba*2048,entry.size)),vob=files.find(f=>f.name===entry.name.replace('_0.IFO','_1.VOB'));
   for(let title=0;title<tables.titles.length;title++)for(let chapter=0;chapter<tables.titles[title].length;chapter++){
    const cell=tables.titles[title][chapter],sample=path.join(out,'entry-sample.mpg');
    fs.writeFileSync(sample,read((vob.lba+cell.first)*2048,Math.min((cell.last-cell.first+1)*2048,4*1024*1024)));
    const text=await command(ffmpeg,['-hide_banner','-v','error','-f','mpeg','-i',sample,'-map','0:v:0','-frames:v','1','-f','framemd5','pipe:1'],entry.name+'-title'+(title+1)+'-chapter'+(chapter+1));
    assert.match(text,/^0,\s*\d+,\s*\d+,\s*\d+,\s*\d+,\s*[a-f0-9]{32}/m,'An actual video frame must decode independently');
   }
  }
  passed('every actual ISO chapter independently decodes a video frame');
 }finally{fs.closeSync(fd);}
 const groups=new Map();
 for(const f of files.filter(f=>/\.VOB$/.test(f.name))){const key=f.name==='VIDEO_TS.VOB'?'VMGM':f.name.slice(0,6)+(f.name[7]==='0'?'-menu':'-titles');if(!groups.has(key))groups.set(key,[]);groups.get(key).push(f.name);}
 for(const [name,names] of groups){
  names.sort();const source='concat:'+names.map(n=>path.join(work,'authored','VIDEO_TS',n)).join('|');
  const progress=await command(ffmpeg,['-hide_banner','-v','error','-xerror','-err_detect','explode','-threads','8','-progress','pipe:1','-stats_period','1','-nostats','-protocol_whitelist','file,concat,pipe','-i',source,'-map','0:v:0','-map','0:a?','-f','null','NUL'],'full-decode-'+name);
  const frames=Number([...progress.matchAll(/^frame=(\d+)/gm)].at(-1)?.[1]);assert.ok(frames>0,'Video frames must be fully decoded');
  passed('full video and audio decode', {group:name,frames});
 }
 const after=fs.statSync(iso);assert.equal(after.size,stat.size);assert.equal(after.mtimeMs,stat.mtimeMs);
 report.complete=true;report.finished=new Date().toISOString();save();console.log('PASS actual master ISO structure and full decode complete');
})().catch(error=>{report.error=error.message;save();console.error(error);process.exitCode=1;});
