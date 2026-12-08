'use strict';
const fs=require('node:fs'),path=require('node:path');
const {run}=require('./vendor/discforge/src/core/util');
const SECTOR=2048,SINGLE_LAYER_LIMIT=4_700_000_000,START_CODE=Buffer.from([0,0,1]);
function assertSingleLayer(bytes){if(bytes>SINGLE_LAYER_LIMIT)throw Error('DVD-Dual-Layer ist für ISO/Brennen vorläufig gesperrt: Ein verlässlich gesteuerter physischer Layer-Break ist noch nicht abgenommen. DVD 4,7 GB wählen oder einen Disc-Ordner für externes Mastering ausgeben.');}
function resolveChapterTimes(points,keyframes){
 if(!keyframes.length)throw Error('DVD: Keine geprüften Video-Einsprungpunkte vorhanden.');
 const keys=[...new Set(keyframes.map(x=>Math.round(x*1000)/1000))].sort((a,b)=>a-b);
 return points.map(value=>{
  if(!Number.isFinite(value)||value<0)throw Error('Ungültige DVD-Kapitelposition.');
  const wanted=Math.round(value*1000)/1000;let lo=0,hi=keys.length;
  while(lo<hi){const mid=(lo+hi)>>1;if(keys[mid]<=wanted+.001)lo=mid+1;else hi=mid;}
  return keys[Math.max(0,lo-1)];
 });
}
function inspectMpegVideo(){
 let carry=Buffer.alloc(0),sequenceReady=false,gops=0,sequences=0;
 return {
  feed(payload){const b=Buffer.concat([carry,payload]);for(let at=0;(at=b.indexOf(START_CODE,at))>=0;at+=4){if(at+3>=b.length)break;const code=b[at+3];if(code===0xb3){sequences++;sequenceReady=true;}if(code===0xb8){gops++;if(!sequenceReady)throw Error('DVD-Video: Sequenzheader vor einem GOP-/Video-Einsprungpunkt fehlt. Ausgabe wird nicht freigegeben.');sequenceReady=false;}}carry=Buffer.from(b.subarray(Math.max(0,b.length-3)));},
  finish(){if(!gops||!sequences)throw Error('DVD-Video: Keine vollständigen MPEG-2-Einsprunginformationen gefunden.');return {gops,sequences};}
 };
}
function feedVideoSector(sector,tracker){
 if(sector.readUInt32BE(0)!==0x000001ba)throw Error('DVD: Ungültiger MPEG-Pack-Sektor.');
 let at=14+(sector[13]&7);
 while(at+6<=sector.length){
  if(sector[at]!==0||sector[at+1]!==0||sector[at+2]!==1)break;
  const id=sector[at+3];if(id===0xb9)break;
  const end=at+6+sector.readUInt16BE(at+4);if(end>sector.length||end<=at+6)throw Error('DVD: Ungültige PES-Paketlänge.');
  if(id>=0xe0&&id<=0xef){if((sector[at+6]&0xc0)!==0x80)throw Error('DVD: MPEG-2-PES-Header fehlt.');const start=at+9+sector[at+8];if(start>end)throw Error('DVD: Ungültiger Video-PES-Header.');tracker.feed(sector.subarray(start,end));}
  at=end;
 }
}
function parseIfo(b){
 if(b.length<0xd0||b.toString('ascii',0,12)!=='DVDVIDEO-VTS')throw Error('DVD: Ungültige Titel-IFO.');
 const table=b.readUInt32BE(0xcc)*SECTOR,tt=b.readUInt32BE(0xc8)*SECTOR;
 const inside=(at,n)=>{if(!Number.isSafeInteger(at)||at<0||at+n>b.length)throw Error('DVD: IFO-Verweis außerhalb der Datei.');};
 inside(table,8);inside(tt,8);const pgcs=[];
 const dvdTime=at=>{inside(at,4);const dec=v=>10*(v>>4)+(v&15),fps=(b[at+3]>>6)===1?25:30000/1001;return dec(b[at])*3600+dec(b[at+1])*60+dec(b[at+2])+dec(b[at+3]&63)/fps;};
 for(let i=0;i<b.readUInt16BE(table);i++){
  inside(table+12+8*i,4);const at=table+b.readUInt32BE(table+12+8*i);inside(at,236);
  const map=at+b.readUInt16BE(at+230),cp=at+b.readUInt16BE(at+232),cells=[];inside(map,b[at+2]);inside(cp,b[at+3]*24);
  let time=0;for(let j=0;j<b[at+3];j++){const c=cp+j*24,duration=dvdTime(c+4);cells.push({start:time,first:b.readUInt32BE(c+8),last:b.readUInt32BE(c+20),offset:c,seamless:!!(b[c]&8)});time+=duration;}
  const programs=[];for(let j=0;j<b[at+2];j++){const index=b[map+j]-1;if(!cells[index])throw Error('DVD: Programm verweist auf fehlende Zelle.');programs.push(cells[index]);}
  pgcs.push({programs,cells});
 }
 const titles=[];const count=b.readUInt16BE(tt),last=b.readUInt32BE(tt+4)+1;inside(tt,last);
 for(let i=0;i<count;i++){
  inside(tt+8+i*4,4);const start=b.readUInt32BE(tt+8+i*4),end=i+1<count?b.readUInt32BE(tt+12+i*4):last;
  if(start<8+count*4||end<start||(end-start)%4)throw Error('DVD: Ungültige Kapiteltabelle.');inside(tt+start,end-start);
  const chapters=[];for(let p=start;p<end;p+=4){const pgc=pgcs[b.readUInt16BE(tt+p)-1],program=pgc?.programs[b.readUInt16BE(tt+p+2)-1];if(!program)throw Error('DVD: Kapitel verweist auf fehlendes Programm.');chapters.push(program);}
  titles.push(chapters);
 }
 return {titles,pgcs};
}
function validateTitleChapters(folder,titles){
 const ifo=parseIfo(fs.readFileSync(path.join(folder,'VIDEO_TS','VTS_01_0.IFO')));
 if(ifo.titles.length!==titles.length)throw Error('DVD: Anzahl der erzeugten Filmtitel stimmt nicht.');
 for(let n=0;n<titles.length;n++){
  const expected=titles[n].chapters,actual=ifo.titles[n],frame=1/titles[n].fps;
  if(expected.length!==actual.length)throw Error(`DVD: Titel ${n+1}: ${expected.length} Kapitel geplant, ${actual.length} tatsächlich erzeugt. Keine Freigabe mit ungültigen Menü-Kapitelnummern.`);
  for(let i=0;i<expected.length;i++)if(Math.abs(expected[i]-actual[i].start)>frame*2+.002)throw Error(`DVD: Titel ${n+1}, Kapitel ${i+1}: Einsprungposition stimmt nicht mit der erzeugten DVD überein.`);
 }
 return ifo;
}
async function resolveEncodedChapters(ctx,tools,project,titles,report=()=>{}){
 const films=project.Media.filter(m=>m.Role!=='Intro');
 for(let n=0;n<films.length;n++){
  const keys=[];let first=null;
  await run(ctx,tools.ffprobe,['-v','error','-select_streams','v:0','-skip_frame','nokey','-show_frames','-show_entries','frame=key_frame,best_effort_timestamp_time','-of','compact',titles[n].mpg],{captureStdout:false,onLine:line=>{if(!line.startsWith('frame|'))return;const match=line.match(/best_effort_timestamp_time=([-\d.]+)/);if(!match)return;const at=Number(match[1]);if(!Number.isFinite(at))return;first??=at;keys.push(Math.max(0,at-first));}});
  const film=films[n],buttons=project.Menus.flatMap(pg=>pg.Elements.filter(e=>e.Kind==='Button'&&e.Action==='Chapter'&&e.TargetId===film.Id));
  const items=[...film.Chapters.map(c=>({item:c,field:'Seconds'})),...buttons.map(item=>({item,field:'ChapterSeconds'}))];
  const resolved=resolveChapterTimes(items.map(x=>x.item[x.field]),keys);
  items.forEach((value,i)=>{const previous=value.item[value.field];value.item[value.field]=resolved[i];if(Math.abs(previous-resolved[i])>.001)report(`${film.Name}: DVD-Kapitel ${previous.toFixed(3)} s → tatsächlicher Einsprung ${resolved[i].toFixed(3)} s.`);});
 }
}
function vobGroups(entries){
 const groups=new Map();for(const e of entries){let group;if(e.name==='VIDEO_TS.VOB')group='VMGM';else{const m=/^(VTS_\d\d)_(\d)\.VOB$/.exec(e.name);if(!m)continue;group=m[1]+(m[2]==='0'?'-menu':'-titles');}if(!groups.has(group))groups.set(group,[]);groups.get(group).push(e);}
 return [...groups.values()].map(group=>group.sort((a,b)=>a.name.localeCompare(b.name)));
}
async function validateVideoEntries(entries,open,ctx,onProgress=()=>{}){
 const groups=vobGroups(entries),total=groups.flat().reduce((s,e)=>s+e.size,0),chunk=Buffer.alloc(8*1024*1024);let done=0,gops=0;
 for(const group of groups){const tracker=inspectMpegVideo();for(const entry of group){const reader=open(entry);try{for(let pos=0;pos<entry.size;){ctx?.check();const size=Math.min(chunk.length,entry.size-pos);if(size%SECTOR)throw Error('DVD: VOB endet nicht auf einer Sektorgrenze.');const bytes=reader.read(chunk,size,pos);if(bytes!==size)throw Error('DVD: VOB unvollständig gelesen.');for(let at=0;at<bytes;at+=SECTOR)feedVideoSector(chunk.subarray(at,at+SECTOR),tracker);pos+=bytes;done+=bytes;onProgress(done/Math.max(1,total));await new Promise(resolve=>setImmediate(resolve));}}finally{reader.close();}}gops+=tracker.finish().gops;}
 if(!groups.length)throw Error('DVD: Keine Videodateien vorhanden.');return {gops};
}
async function validateDvdFolder(folder,ctx,onProgress){
 const base=path.join(folder,'VIDEO_TS'),entries=fs.readdirSync(base).map(name=>({name,size:fs.statSync(path.join(base,name)).size}));
 for(const e of entries.filter(e=>/^VTS_\d\d_0\.IFO$/.test(e.name)))parseIfo(fs.readFileSync(path.join(base,e.name)));
 return validateVideoEntries(entries,e=>{const fd=fs.openSync(path.join(base,e.name),'r');return {read:(buffer,size,pos)=>fs.readSync(fd,buffer,0,size,pos),close:()=>fs.closeSync(fd)};},ctx,onProgress);
}
module.exports={SINGLE_LAYER_LIMIT,assertSingleLayer,resolveChapterTimes,inspectMpegVideo,parseIfo,validateTitleChapters,resolveEncodedChapters,validateDvdFolder,validateVideoEntries};
