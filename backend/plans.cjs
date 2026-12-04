'use strict';
const fs=require('node:fs');

function buildPlan(p){
  const films=p.Media.filter(x=>x.Role!=='Intro');
  const chapters=new Map(films.map(m=>[m.Id,[...new Set([0,...m.Chapters.map(x=>x.Seconds),...p.Menus.flatMap(pg=>pg.Elements.filter(e=>e.Kind==='Button'&&e.Action==='Chapter'&&e.TargetId===m.Id).map(e=>e.ChapterSeconds))])].sort((a,b)=>a-b)]));
  const pages=p.Menus.map((page,pageIndex)=>{
    const els=page.Elements.filter(e=>e.Kind==='Button');
    return {source:page,buttons:els.map((e,i)=>{
      let action;
      if(e.Action==='OpenMenu'||e.Action==='Back'){
        const n=p.Menus.findIndex(pg=>pg.Id===e.TargetId);if(n<0)throw Error('Zielmenü fehlt: '+e.Text);
        action={type:'page',pageIndex:n};
      }else{
        const n=films.findIndex(m=>m.Id===e.TargetId);if(n<0)throw Error('Zielfilm fehlt: '+e.Text);
        action={type:'play',title:n+1,chapter:e.Action==='Chapter'?chapters.get(e.TargetId).indexOf(e.ChapterSeconds):0};
      }
      const nearest=(dir)=>{
        const cx=e.X+e.Width/2,cy=e.Y+e.Height/2;
        const candidates=els.map((b,j)=>({j,dx:b.X+b.Width/2-cx,dy:b.Y+b.Height/2-cy})).filter(b=>b.j!==i&&(dir==='up'?b.dy<0:dir==='down'?b.dy>0:dir==='left'?b.dx<0:b.dx>0));
        candidates.sort((a,b)=>{const score=x=>Math.hypot(x.dx,x.dy)+2*(dir==='up'||dir==='down'?Math.abs(x.dx):Math.abs(x.dy));return score(a)-score(b);});
        return candidates.length?candidates[0].j+1:i+1;
      };
      action.returnPageIndex=pageIndex;
      return {id:i+1,source:e,action,returnPageIndex:pageIndex,navIds:Object.fromEntries(['up','down','left','right'].map(k=>[k,nearest(k)]))};
    })};
  });
  return {films,chapters,pages};
}
function snapChapters(p,decisions,report){
  for(const m of p.Media){
    if(!decisions[m.Id]?.CopyVideo||!m.Info.KeyframeSeconds?.length)continue;
    const keys=m.Info.KeyframeSeconds;
    const snap=seconds=>{const actual=keys.filter(t=>t<=seconds+1e-5).at(-1)??0;if(Math.abs(actual-seconds)>1/(m.Info.Fps||25))report(`${m.Name}: Kapitel ${seconds.toFixed(3)} s → Einsprungpunkt ${actual.toFixed(3)} s (${(actual-seconds).toFixed(3)} s).`);return actual;};
    m.Chapters.forEach(c=>c.Seconds=snap(c.Seconds));
    for(const page of p.Menus)for(const e of page.Elements)if(e.Kind==='Button'&&e.Action==='Chapter'&&e.TargetId===m.Id)e.ChapterSeconds=snap(e.ChapterSeconds);
  }
}
function patchDvdIfo(buffer){
  if(buffer.toString('ascii',0,12)!=='DVDVIDEO-VTS')throw Error('Ungültige VTS-IFO');
  const table=buffer.readUInt32BE(0xcc)*2048;
  if(table+16>buffer.length||buffer.readUInt16BE(table)<1)throw Error('Intro-PGC fehlt');
  const pgc=table+buffer.readUInt32BE(table+12);
  if(pgc+12>buffer.length)throw Error('Ungültiger PGC-Offset');
  buffer.writeUInt32BE(0x01ffffff,pgc+8);return buffer;
}
function patchBlurayPlaylist(buffer){
  if(buffer.toString('ascii',0,4)!=='MPLS')throw Error('Ungültige Playlist');
  const mask=0xfffffc0000000000n;
  buffer.writeBigUInt64BE(mask,48);
  const pl=buffer.readUInt32BE(8),count=buffer.readUInt16BE(pl+6);let item=pl+10;
  for(let i=0;i<count;i++){
    if(item+30>buffer.length)throw Error('Ungültiger PlayItem-Offset');
    buffer.writeBigUInt64BE(mask,item+22);item+=2+buffer.readUInt16BE(item);
  }
  return buffer;
}
function lockDvdIntro(root,vts=2){
  const path=require('node:path'),prefix=`VTS_${String(vts).padStart(2,'0')}`;
  for(const ext of ['IFO','BUP']){const f=path.join(root,'VIDEO_TS',`${prefix}_0.${ext}`);fs.writeFileSync(f,patchDvdIfo(fs.readFileSync(f)));}
  // NAV PCI has a fixed PES packet identifier, 0x03d4-byte PCI and substream 0.
  const signature=Buffer.from([0,0,1,0xbf,3,0xd4,0]);
  for(const name of fs.readdirSync(path.join(root,'VIDEO_TS')).filter(n=>n.startsWith(prefix+'_')&&n.endsWith('.VOB')&&!n.endsWith('_0.VOB'))){
    const file=path.join(root,'VIDEO_TS',name),fd=fs.openSync(file,'r+'),sector=Buffer.alloc(2048),size=fs.fstatSync(fd).size;
    try{for(let pos=0;pos<size;pos+=2048){fs.readSync(fd,sector,0,2048,pos);const at=sector.indexOf(signature);if(at>=0&&at+19<2048){sector.writeUInt32BE(0x01ffffff,at+15);fs.writeSync(fd,sector,0,2048,pos);}}}finally{fs.closeSync(fd);}
  }
}
module.exports={buildPlan,snapChapters,patchDvdIfo,patchBlurayPlaylist,lockDvdIntro};
