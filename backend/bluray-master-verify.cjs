'use strict';
// Verify the actual UDF image through 7-Zip's file reader. Never mounts media.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),assert=require('node:assert/strict'),{spawn}=require('node:child_process');
const {buildPlan,snapChapters}=require('./plans.cjs');
const iso=path.resolve(process.argv[2]),work=path.resolve(process.argv[3]),out=path.resolve(process.argv[4]);
const ffmpeg=path.resolve(process.argv[5]),seven=process.argv[6]||path.join(process.env.ProgramFiles||'C:/Program Files','7-Zip','7z.exe');
fs.mkdirSync(out,{recursive:true});
const initial=fs.statSync(iso),authored=path.join(work,'authored');
const job=JSON.parse(fs.readFileSync(path.join(work,'job.json'),'utf8').replace(/^\uFEFF/,''));
const project=structuredClone(job.project);snapChapters(project,job.decisions,()=>{});const plan=buildPlan(project);
const media=[...plan.films,...project.Media.filter(m=>m.Role==='Intro')];
const report={isoFile:path.basename(iso),bytes:initial.size,started:new Date().toISOString(),files:[],playlists:[],complete:false,physicalPlayerApproved:false};
const save=()=>fs.writeFileSync(path.join(out,'structure-and-decode.json'),JSON.stringify(report,null,2));
function command(exe,args){return new Promise((resolve,reject)=>{
 const child=spawn(exe,args,{windowsHide:true});const chunks=[];let size=0,error='';
 child.stdout.on('data',b=>{size+=b.length;if(size>32*1024*1024){child.kill();reject(Error('Metadata output too large'));return;}chunks.push(b);});
 child.stderr.on('data',b=>error=(error+b).slice(-6000));child.on('error',reject);child.on('close',code=>code===0?resolve(Buffer.concat(chunks)):reject(Error(path.basename(exe)+': '+error)));
});}
function filePath(name){const file=path.resolve(authored,name.replaceAll('\\',path.sep));assert.ok(file.startsWith(authored+path.sep));return file;}
function drain(decoder,name){return new Promise((resolve,reject)=>{
 const cleanup=()=>{decoder.stdin.off('drain',ready);decoder.stdin.off('error',failed);decoder.off('close',closed);};
 const ready=()=>{cleanup();resolve();},failed=error=>{cleanup();reject(error);},closed=code=>failed(Error('Decoder ended while reading '+name+' (code '+code+')'));
 decoder.stdin.once('drain',ready);decoder.stdin.once('error',failed);decoder.once('close',closed);
});}
async function imageFile(name){return command(seven,['x','-so','-bsp0','-bso0','-bse2',iso,name]);}
function mpls(bytes){
 assert.equal(bytes.toString('ascii',0,4),'MPLS');const pl=bytes.readUInt32BE(8),marks=bytes.readUInt32BE(12);
 assert.ok(pl+10<=bytes.length&&marks+6<=bytes.length);assert.equal(bytes.readUInt16BE(pl+6),1,'Single-clip playlist expected');
 const at=pl+10,clip=bytes.toString('ascii',at+2,at+7),start=bytes.readUInt32BE(at+14),end=bytes.readUInt32BE(at+18);
 const chapters=[];for(let n=0;n<bytes.readUInt16BE(marks+4);n++){const mark=marks+6+n*14;assert.ok(mark+14<=bytes.length);if(bytes[mark+1]===1){assert.equal(bytes.readUInt16BE(mark+2),0);chapters.push((bytes.readUInt32BE(mark+4)-start)/45000);}}
 return {clip,duration:(end-start)/45000,chapters,appUop:bytes.readBigUInt64BE(48),itemUop:bytes.readBigUInt64BE(at+22)};
}
async function compareAndDecode(entry){
 const source=filePath(entry.name),size=fs.statSync(source).size;assert.equal(size,entry.size);
 const fd=fs.openSync(source,'r'),hash=crypto.createHash('sha256');let offset=0,decoder=null,stdoutFd=null,stderrFd=null;
 const extract=spawn(seven,['x','-so','-bsp0','-bso0','-bse2',iso,entry.name],{windowsHide:true});let archiveError='';
 extract.stderr.on('data',b=>archiveError=(archiveError+b).slice(-4000));
 const extracted=new Promise(resolve=>{extract.on('error',e=>{archiveError=e.message;});extract.on('close',resolve);});
 let decoded=null;
 try{
  if(/^BDMV\\STREAM\\\d{5}\.m2ts$/i.test(entry.name)){
   const label=path.basename(entry.name.replaceAll('\\','/'));
   stdoutFd=fs.openSync(path.join(out,label+'-decode.log'),'w');stderrFd=fs.openSync(path.join(out,label+'-decode-errors.log'),'w');
   decoder=spawn(ffmpeg,['-hide_banner','-v','error','-xerror','-err_detect','explode','-threads','8','-progress','pipe:1','-stats_period','1','-nostats','-protocol_whitelist','pipe,file','-i','pipe:0','-map','0:v:0','-map','0:a','-f','null','NUL'],{windowsHide:true,stdio:['pipe',stdoutFd,stderrFd]});
   decoder.stdin.on('error',()=>{});decoded=new Promise(resolve=>decoder.once('close',resolve));
  }
  for await(const chunk of extract.stdout){
   const original=Buffer.allocUnsafe(chunk.length);assert.equal(fs.readSync(fd,original,0,original.length,offset),chunk.length);assert.ok(chunk.equals(original),entry.name+' differs from actual ISO');hash.update(chunk);offset+=chunk.length;
   if(decoder&&!decoder.stdin.write(chunk))await drain(decoder,entry.name);
  }
  assert.equal(await extracted,0,archiveError);assert.equal(offset,size);
  if(decoder){decoder.stdin.end();assert.equal(await decoded,0,'Full decoder failed: '+entry.name);}
 }catch(error){extract.kill();decoder?.kill();throw error;}
 finally{fs.closeSync(fd);if(stdoutFd!==null)fs.closeSync(stdoutFd);if(stderrFd!==null)fs.closeSync(stderrFd);}
 const row={name:entry.name,bytes:offset,sha256:hash.digest('hex'),byteIdentical:true};
 if(decoder){const clip=path.basename(entry.name.replaceAll('\\','/')).slice(0,5),log=fs.readFileSync(path.join(out,clip+'.m2ts-decode.log'),'utf8');row.decodedFrames=Number([...log.matchAll(/^frame=(\d+)/gm)].at(-1)?.[1]);assert.ok(row.decodedFrames>0);
  const playlist=report.playlists.find(p=>p.clip===clip),meta=fs.readFileSync(path.join(work,'clip_'+Number(clip)+'.meta'),'utf8'),fps=Number(meta.match(/^V_[^\r\n]+,\s*fps=([\d.]+)\s*$/m)?.[1]);
  assert.ok(playlist&&fps>0);row.expectedFrames=Math.round(playlist.duration*fps);assert.ok(Math.abs(row.decodedFrames-row.expectedFrames)<=2,'Incomplete video frame count: '+entry.name);row.fullVideoAudioDecode=true;}
 report.files.push(row);save();console.log('PASS '+entry.name+(decoder?' · full video/audio decode · '+row.decodedFrames+' frames':' · byte-identical'));
}
(async()=>{
 const listing=(await command(seven,['l','-slt','-ba','-sccUTF-8',iso])).toString('utf8');
 const entries=listing.split(/\r?\n\r?\n/).map(block=>Object.fromEntries(block.split(/\r?\n/).filter(l=>l.includes(' = ')).map(l=>{const at=l.indexOf(' = ');return[l.slice(0,at),l.slice(at+3)];}))).filter(e=>e.Path&&e.Folder==='-').map(e=>({name:e.Path,size:Number(e.Size)}));
 assert.ok(entries.length>20);const actual=[];function walk(folder,prefix=''){for(const dir of fs.readdirSync(folder,{withFileTypes:true})){const name=prefix+dir.name;if(dir.isDirectory())walk(path.join(folder,dir.name),name+'\\');else actual.push(name);}}walk(authored);
 assert.deepEqual(entries.map(e=>e.name).sort(),actual.sort(),'Complete UDF file tree must match authored output');
 for(const entry of entries.filter(e=>/\.mpls$/i.test(e.name)&&!e.name.includes('BACKUP'))){
  const b=await imageFile(entry.name),info=mpls(b),num=Number(path.basename(entry.name.replaceAll('\\','/')).slice(0,5));
  assert.ok(entries.some(e=>e.name==='BDMV\\STREAM\\'+info.clip+'.m2ts'));
  const index=num-project.Menus.length-1;
  if(index>=0){const asset=media[index];assert.ok(asset);assert.ok(Math.abs(info.duration-asset.Info.DurationSeconds)<.15,'Playlist duration differs from source');const wanted=plan.chapters.get(asset.Id)||[0];assert.equal(info.chapters.length,wanted.length,'Chapter count');for(let n=0;n<wanted.length;n++)assert.ok(Math.abs(info.chapters[n]-wanted[n])<.002,'Chapter position');
   if(asset.Role==='Intro'&&project.LockIntro){assert.equal(info.appUop,0xfffffc0000000000n);assert.equal(info.itemUop,0xfffffc0000000000n);}}
  assert.ok(b.equals(await imageFile(entry.name.replace('BDMV\\','BDMV\\BACKUP\\'))),'MPLS backup differs');
  report.playlists.push({number:num,clip:info.clip,duration:info.duration,chapters:info.chapters,introLocked:index>=0&&media[index].Role==='Intro'&&project.LockIntro});
 }
 save();console.log('PASS actual UDF file tree, all playlist references, chapter marks and intro locks');
 for(const entry of entries)await compareAndDecode(entry);
 const sha=crypto.createHash('sha256');for await(const chunk of fs.createReadStream(iso,{highWaterMark:8*1024*1024}))sha.update(chunk);
 report.sha256=sha.digest('hex');const after=fs.statSync(iso);assert.equal(initial.size,after.size);assert.equal(initial.mtimeMs,after.mtimeMs);
 fs.writeFileSync(iso+'.sha256',report.sha256+'  '+path.basename(iso)+'\n');report.complete=true;report.finished=new Date().toISOString();save();console.log('PASS actual Blu-ray ISO: complete byte comparison, all stream decoding, structure and SHA256');
})().catch(error=>{report.error=error.message;save();console.error(error);process.exitCode=1;});
