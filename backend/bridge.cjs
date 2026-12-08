'use strict';
const fs=require('node:fs'),path=require('node:path');
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const {JobContext,run,escapeXml,secToTimestamp,dirSize}=require('./vendor/discforge/src/core/util');
const dvd=require('./vendor/discforge/src/core/dvd/author');
const bd=require('./vendor/discforge/src/core/bd/author');
const {writeDvdIso}=require('./vendor/discforge/src/core/dvdiso');
const {makeIso}=require('./vendor/discforge/src/core/disc');
const {buildPlan,snapChapters,lockDvdIntro,patchBlurayPlaylist}=require('./plans.cjs');
const {encodeTitle,encodeMenu}=require('./encode.cjs');
const {durationWeights}=require('./progress.cjs');
const {validateMenuNavigation}=require('./dvd-navigation.cjs');
const {assertSingleLayer,resolveEncodedChapters,validateTitleChapters,validateDvdFolder}=require('./dvd-safety.cjs');
const {prepareDvdMaster,validateLayerBreak,imageSha256}=require('./dvd-layer-break.cjs');
const root=path.resolve(__dirname,'..');
function emit(percent,message,stagePercent=null){process.stdout.write(JSON.stringify({percent,message,stagePercent})+'\n');}
function css(color){return /^#[0-9a-f]{8}$/i.test(color)?'#'+color.slice(3)+color.slice(1,3):color;}
function colorKey(color){const c=createCanvas(1,1),x=c.getContext('2d');x.fillStyle=css(color);x.fillRect(0,0,1,1);return Array.from(x.getImageData(0,0,1,1).data).slice(0,3).join(',');}
function local(file){if(!path.isAbsolute(file)||/[|\r\n]/.test(file)||!fs.statSync(file).isFile())throw Error('Keine gültige lokale Datei: '+file);return file;}
function safeId(s){if(!/^[a-zA-Z0-9_-]{1,80}$/.test(s))throw Error('Ungültige Objektkennung');}
function guardWork(work){if(!path.isAbsolute(work)||!(/^(?:\.brennsuite-[a-f0-9]{32}|Brennsuite-\d{8}-\d{6}-[a-f0-9]{8})$/i.test(path.basename(work))))throw Error('Ungültiger Arbeitsordner');return path.resolve(work);}

async function dvdMasks(page,pal,work,index,menuDir){
  const W=720,H=pal?576:480,buttons=[];
  const hl=createCanvas(W,H),ac=createCanvas(W,H),hc=hl.getContext('2d'),sc=ac.getContext('2d');
  const colors=new Set();
  for(const b of page.buttons){
    const e=b.source,x=Math.round(e.X/1920*W),y=Math.floor(e.Y/1080*H/2)*2,w=Math.max(4,Math.round(e.Width/1920*W)),h=Math.max(4,Math.floor(e.Height/1080*H/2)*2);
    colors.add(e.FocusColor);colors.add(e.ActiveColor);
    for(const [c,col,state]of [[hc,e.FocusColor,'focus'],[sc,e.ActiveColor,'active']]){
      // Text stays antialiased in the MPEG-2 video. Matching, text-free contours
      // avoid both glyph damage and incompatible focus/action colour triplets.
      const element=createCanvas(w,h),ec=element.getContext('2d');ec.strokeStyle=`rgb(${colorKey(col)})`;ec.lineWidth=2;
      ec.strokeRect(1,1,w-2,h-2);
      c.drawImage(element,x,y);
    }
    buttons.push({name:'b'+b.id,x0:x,y0:y,x1:Math.min(W,x+w),y1:Math.min(H,y+h),nav:b.navIds});
  }
  // Each image has at most three opaque colours plus transparent; DVD subpictures are 2-bit.
  if(new Set(page.buttons.map(b=>colorKey(b.source.FocusColor)+'/'+colorKey(b.source.ActiveColor))).size>3)throw Error('DVD: je Menü höchstens drei unterschiedliche Paare aus Fokus- und Aktivfarbe.');
  const highlight=path.join(work,`highlight_${index}.png`),select=path.join(work,`selected_${index}.png`);
  fs.writeFileSync(highlight,hl.toBuffer('image/png'));fs.writeFileSync(select,ac.toBuffer('image/png'));
  return {highlight,select,buttons};
}
async function bdHighlights(page,menuDir){return Promise.all(page.buttons.map(async button=>{
  const e=button.source,w=Math.max(4,Math.round(e.Width)),h=Math.max(4,Math.round(e.Height));
  function bitmap(color){const canvas=createCanvas(w,h),c=canvas.getContext('2d');c.fillStyle=css(color);c.fillRect(0,0,w,5);c.fillRect(0,h-5,w,5);c.fillRect(0,0,5,h);c.fillRect(w-5,0,5,h);return {data:Buffer.from(c.getImageData(0,0,w,h).data),width:w,height:h};}
  async function state(name,color){const file=path.join(menuDir,`${name}-${page.source.Id}-${e.Id}.png`);if(!fs.existsSync(file))return bitmap(color);const c=createCanvas(w,h),ctx=c.getContext('2d');ctx.drawImage(await loadImage(file),0,0,w,h);return{data:Buffer.from(ctx.getImageData(0,0,w,h).data),width:w,height:h};}
  return {button,rect:{x:Math.round(e.X),y:Math.round(e.Y),w,h},selected:await state('focus',e.FocusColor),activated:await state('active',e.ActiveColor)};
}));}

async function authorDvd(ctx,tools,p,plan,titles,intro,menus,out,work){
  const fmt=p.Pal?'pal':'ntsc',wide=' widescreen="nopanscan"',router=menus.length+1;
  const blank=path.join(work,'blank.mpg');await dvd.makeBlank(ctx,tools,{dvd:{standard:p.Pal?'pal':'ntsc',aspect:'16:9'}},blank);
  const routes=menus.map((m,i)=>`if(g5 == ${i+1}) jump menu ${i+1};`).join(' ');
  let xml=`<dvdauthor dest="${escapeXml(out)}" jumppad="yes"><vmgm><fpc>{g5=1; ${intro?`jump title ${titles.length+1};`:'jump menu 1;'} }</fpc><menus><video format="${fmt}" aspect="16:9"${wide}/><audio lang="de"/><subpicture><stream id="0" mode="widescreen"/></subpicture>`;
  menus.forEach((m,i)=>{
    xml+=`<pgc${i===0?' entry="title"':''}><vob file="${escapeXml(m.mpg)}"/>`;
    for(const b of plan.pages[i].buttons){const a=b.action;const cmd=a.type==='page'?`jump menu ${a.pageIndex+1};`:`g5=${i+1}; jump title ${a.title} chapter ${a.chapter+1};`;xml+=`<button name="b${b.id}">{${cmd}}</button>`;}
    xml+='<post>jump cell 1;</post></pgc>';
  });
  xml+=`<pgc><pre>{${routes} jump menu 1;}</pre><vob file="${escapeXml(blank)}"/></pgc></menus></vmgm>`;
  function titleset(list,isIntro){
    let s=`<titleset><menus><video format="${fmt}" aspect="16:9"${wide}/><pgc entry="root"><pre>{jump vmgm menu ${isIntro?1:router};}</pre><vob file="${escapeXml(blank)}"/></pgc></menus><titles><video format="${fmt}" aspect="16:9"${wide}/>`;
    for(let n=0;n<Math.max(1,...list.map(t=>t.audio.length));n++){const lang=list[0].audio[n]?.lang||'und';s+=`<audio lang="${lang==='deu'?'de':lang==='eng'?'en':lang.slice(0,2)}"/>`;}
    list.forEach(t=>{let post=`call vmgm menu ${isIntro?1:router};`;if(!isIntro&&t.explicitReturn!=null)post=`g5=${t.explicitReturn+1}; ${post}`;s+=`<pgc><vob file="${escapeXml(t.mpg)}" chapters="${t.chapters.map(x=>secToTimestamp(x)).join(',')}"/><post>{${post}}</post></pgc>`;});
    return s+'</titles></titleset>';
  }
  xml+=titleset(titles,false);if(intro)xml+=titleset([intro],true);xml+='</dvdauthor>';
  const file=path.join(work,'dvdauthor.xml');fs.writeFileSync(file,xml);
  await run(ctx,tools.dvdauthor,['-x',file],{env:{VIDEO_FORMAT:p.Pal?'PAL':'NTSC'}});
  validateTitleChapters(out,titles);
  ctx.log(`DVD-Menünavigation geprüft: ${validateMenuNavigation(path.join(out,'VIDEO_TS','VIDEO_TS.VOB'))} NAV-Pakete mit gültigen Buttons.`);
  if(intro&&p.LockIntro)lockDvdIntro(out,2);
}

async function main(){
  const job=JSON.parse(fs.readFileSync(process.argv[2],'utf8').replace(/^\uFEFF/,''));
  const p=job.project,output=job.output,work=guardWork(job.work),menuDir=path.resolve(job.menuDir);
  if(p.Format==='Dvd'&&p.CapacityGb>4.7&&output.Kind==='Burn')assertSingleLayer(p.CapacityGb*1e9);
  if(menuDir!==path.join(work,'menus'))throw Error('Menüordner liegt außerhalb des Jobs.');
  for(const m of p.Media){safeId(m.Id);local(m.Path);}
  for(const page of p.Menus){safeId(page.Id);if(page.BackgroundPath)local(page.BackgroundPath);if(page.AudioPath)local(page.AudioPath);for(const e of page.Elements){safeId(e.Id);if(e.ImagePath)local(e.ImagePath);}}
  const tools={ffmpeg:local(job.ffmpeg),ffprobe:local(job.ffprobe),dvdauthor:path.join(root,'tools/bin/dvd/dvdauthor.exe'),spumux:path.join(root,'tools/bin/dvd/spumux.exe'),tsmuxer:path.join(root,'tools/bin/tsmuxer/tsMuxeR.exe')};
  for(const key of p.Format==='Dvd'?['dvdauthor','spumux']:['tsmuxer'])local(tools[key]);
  let percent=10,stageFraction=null,phase='Disc vorbereiten',phaseStarted=Date.now();
  const update=(pc,message,stagePercent=null)=>{stageFraction=stagePercent;percent=Math.max(percent,Math.min(99.9,pc));phase=message;phaseStarted=Date.now();emit(percent,message,stageFraction);};
  const heartbeat=setInterval(()=>emit(percent,`${phase} · aktiv seit ${Math.floor((Date.now()-phaseStarted)/1000)} s`,stageFraction),3000);heartbeat.unref();
  const ctx=new JobContext({onLog:message=>emit(percent,message,stageFraction)});
  const cancel=()=>{ctx.cancel();};process.on('SIGINT',cancel);process.on('SIGTERM',cancel);
  snapChapters(p,job.decisions,message=>emit(percent,message));
  let plan=buildPlan(p);const caps=job.capabilities;
  const totalDuration=p.Media.reduce((s,m)=>s+m.Info.DurationSeconds,0);
  const audioBudget=Math.max(1,...p.Media.map(m=>m.Info.AudioStreams?.filter(a=>a.Enabled).length||1))*448000;
  const budget=Math.floor((p.CapacityGb*1e9*.90*8/Math.max(1,totalDuration)-audioBudget)/1000);
  const max=p.Format==='Dvd'?8000:p.Format==='Uhd'?65000:28000;
  if(budget<1000)throw Error('Das Projekt ist für diese Disc-Kapazität zu lang. Größeres Medium wählen.');
  const bitrate=Math.min(max,budget),titles=[];
  const authorProject={format:p.Format==='Dvd'?'dvd':p.Format==='Uhd'?'uhd':'bd',dvd:{standard:p.Pal?'pal':'ntsc',aspect:'16:9'},bd:{resolution:'1080'},menu:{enabled:true,skipMenu:false,popup:false},output:{label:p.Name,defaultAudio:1,defaultSubtitle:0},encoding:{loopWithoutMenu:false}};
  const media=[...plan.films,...p.Media.filter(m=>m.Role==='Intro')];const weights=durationWeights(media);let intro=null;
  for(let n=0;n<media.length;n++){
    ctx.check();update(10+65*weights[n].start,`Film ${n+1}/${media.length} vorbereiten`);
    const m=media[n],d=job.decisions[m.Id];
    if(p.EncodingPolicy==='Never'&&m.Role!=='Intro'&&(!d.CopyVideo||!d.CopyAudio))throw Error(m.Name+': Neukodierung ist gesperrt.');
    const t=await encodeTitle(ctx,tools,p,caps,m,d,work,n+1,bitrate,message=>update(percent,message),(f,message,stage)=>update(10+65*(weights[n].start+weights[n].weight*f),message,stage));
    t.number=n+1;t.bonus=m.Role==='Bonus';t.intro=m.Role==='Intro';t.chapters=plan.chapters.get(m.Id)||[0];
    const explicit=p.Menus.findIndex(pg=>pg.Id===m.ReturnMenuId),linked=plan.pages.findIndex(pg=>pg.buttons.some(b=>b.action.type==='play'&&b.action.title===t.number));
    t.returnPageIndex=explicit>=0?explicit:Math.max(0,linked);t.explicitReturn=explicit>=0?explicit:null;
    if(t.intro)intro=t;else titles.push(t);
  }
  if(p.Format==='Dvd'){
    update(75,'DVD-Kapitel mit tatsächlichen Video-Einsprüngen abgleichen …');
    await resolveEncodedChapters(ctx,tools,p,titles,message=>emit(percent,message));
    plan=buildPlan(p);titles.forEach((title,index)=>title.chapters=plan.chapters.get(plan.films[index].Id));
  }
  const menus=[];
  for(let n=0;n<plan.pages.length;n++){
    ctx.check();update(75+13*n/plan.pages.length,'Menüs erzeugen');const pg=plan.pages[n],page=pg.source;
    const nativePng=path.join(menuDir,`${page.BackgroundIsVideo?'overlay':'page'}-dvd-${page.Id}.png`);
    const png=local(p.Format==='Dvd'&&fs.existsSync(nativePng)?nativePng:path.join(menuDir,`${page.BackgroundIsVideo?'overlay':'page'}-${page.Id}.png`));
    emit(percent,`Menü ${n+1}/${plan.pages.length}: ${page.Name}`);
    const clip=await encodeMenu(ctx,tools,p,caps,page,png,work,n+1,(f,message,stage)=>update(75+13*(n+f*.9)/plan.pages.length,message,stage));
    if(p.Format==='Dvd'){
      const masks=await dvdMasks(pg,p.Pal,work,n,menuDir),xmlFile=path.join(work,`spumux_${n}.xml`),mpg=path.join(work,`menu_final_${n}.mpg`);
      fs.writeFileSync(xmlFile,dvd.spumuxMenuXml(authorProject,masks,masks.highlight,masks.select));
      await dvd.spumux(ctx,tools,xmlFile,clip.mpg,mpg,0);menus.push({mpg,page:pg,still:false});
    }else menus.push({page:pg,bgPng:png,clip,still:!page.BackgroundIsVideo&&!page.AudioPath,highlights:await bdHighlights(pg,menuDir)});
  }
  const authored=path.join(work,'authored');update(88,'Disc-Struktur und Navigation erzeugen …');
  if(p.Format==='Dvd')await authorDvd(ctx,tools,p,plan,titles,intro,menus,authored,work);
  else{
    const all=[...titles,...(intro?[intro]:[])];
    await bd.authorBluray(ctx,tools,authorProject,{titles:all,menuPages:menus,menuOpts:{duration:15},popup:null},authored,work,f=>update(88+6*f,'Blu-ray-Struktur und Menünavigation …'));
    if(intro&&p.LockIntro){for(const sub of ['','BACKUP']){const f=path.join(authored,'BDMV',sub,'PLAYLIST',String(intro.clipNum).padStart(5,'0')+'.mpls');fs.writeFileSync(f,patchBlurayPlaylist(fs.readFileSync(f)));}}
  }
  if(p.Format==='Dvd'){
    update(93,'DVD-Video und Decoder-Einsprungpunkte prüfen …');
    await validateDvdFolder(authored,ctx,f=>update(93+f*.8,'DVD-Video und Decoder-Einsprungpunkte prüfen …',f*100));
  }
  const dvdMaster=p.Format==='Dvd'&&output.Kind!=='Folder'?prepareDvdMaster(authored,p.Name):null;
  if(dvdMaster)emit(percent,`DVD-DL-Master: Layer 0 ${dvdMaster.l0Sectors} Sektoren · VTS ${dvdMaster.vts}, PGC ${dvdMaster.pgc}, Zelle ${dvdMaster.cell}. Physische Player-Abnahme steht aus.`);
  ctx.check();const size=dirSize(authored);
  if(size>p.CapacityGb*1e9*.99)throw Error(`Disc-Struktur ist ${(size/1e9).toFixed(2)} GB groß und passt nicht auf ${p.CapacityGb} GB. Keine automatische Qualitätsänderung.`);
  update(94,'Disc-Dateien fertigstellen');const finalPath=path.resolve(output.Path);
  if(output.Kind==='Folder'){
    if(fs.existsSync(finalPath)&&fs.readdirSync(finalPath).length)throw Error('Ausgabeordner ist nicht leer.');
    fs.cpSync(authored,finalPath,{recursive:true,errorOnExist:true,force:false});
  }else{
    if(p.Format==='Dvd'&&!dvdMaster)assertSingleLayer(size);
    if(fs.existsSync(finalPath)&&!output.Overwrite)throw Error('Zieldatei existiert bereits.');
    const partial=finalPath+'.partial';
    if(fs.existsSync(partial))throw Error('Eine unvollständige Ausgabe existiert bereits: '+partial);
    emit(percent,'ISO-Datei erstellen – ohne Brennerzugriff …');
    try{
      if(p.Format==='Dvd'){
        const written=await writeDvdIso(authored,partial,p.Name.replace(/[^A-Za-z0-9_]/g,'_').slice(0,32),{ctx,...(dvdMaster?{videoPaddingSectors:dvdMaster.videoPaddingSectors,alignTotalSectors:16}:{}),onProgress:f=>update(94+5.9*f,`DVD-ISO schreiben · ${(100*f).toFixed(1)} %`,f*100)});
        if(dvdMaster){
          validateLayerBreak(dvdMaster,written.files,f=>fs.readFileSync(path.join(authored,'VIDEO_TS',f.name)),written.sectors);
          dvdMaster.isoFile=path.basename(finalPath);dvdMaster.bytes=written.sectors*2048;
          dvdMaster.sha256=await imageSha256(partial,ctx,f=>update(99.9,'DVD-DL-Master: ISO-Prüfsumme erstellen …',f*100));
          fs.writeFileSync(partial+'.dvd-master.json',JSON.stringify(dvdMaster,null,2));
        }
      }
      else await makeIso(ctx,authored,partial,p.Name,'bd',f=>update(94+5.9*f,`UDF-2.50-ISO schreiben · ${(100*f).toFixed(1)} %`,f*100));
      ctx.check();fs.renameSync(partial,finalPath);
      if(dvdMaster)fs.renameSync(partial+'.dvd-master.json',finalPath+'.dvd-master.json');
    }catch(error){emit(percent,'Ausgabe unvollständig; .partial bleibt zur Prüfung erhalten.');throw error;}
  }
  fs.writeFileSync(path.join(work,'result.json'),JSON.stringify({format:p.Format,size,output:finalPath,introLocked:!!intro&&p.LockIntro,isoUdf:p.Format==='Dvd'?'1.02':'2.50',...(p.Format==='Dvd'?{resolvedDvdChapters:plan.films.map(m=>({id:m.Id,name:m.Name,seconds:plan.chapters.get(m.Id)})),dvdMaster}:{})},null,2));
  clearInterval(heartbeat);emit(100,'Ausgabe fertig: '+finalPath);
}
if(require.main===module)main().catch(error=>{emit(0,'FEHLER: '+error.message);process.stderr.write(error.stack+'\n');process.exitCode=1;});
module.exports={dvdMasks,bdHighlights,authorDvd};
