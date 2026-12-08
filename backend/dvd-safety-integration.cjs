const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),{spawnSync}=require('node:child_process');
const {createCanvas}=require('@napi-rs/canvas');
const {parseIfo,validateDvdFolder,validateTitleChapters}=require('./dvd-safety.cjs');
const root=path.resolve(__dirname,'..'),ffmpeg=path.resolve(process.argv[2]||'tools/bin/ffmpeg/ffmpeg.exe'),ffprobe=ffmpeg.replace(/ffmpeg\.exe$/,'ffprobe.exe');
const base=path.join(root,'artifacts','dvd-repair-tests');fs.mkdirSync(base,{recursive:true});
function command(exe,args,label){const r=spawnSync(exe,args,{encoding:'utf8',timeout:120000,windowsHide:true});fs.writeFileSync(path.join(base,label+'.log'),(r.stdout||'')+(r.stderr||''));assert.equal(r.status,0,label+': '+(r.stderr||'').slice(-2000)+(r.stdout||'').slice(-1500));return r;}
const source=path.join(base,'source.mp4');
if(!fs.existsSync(source))command(ffmpeg,['-hide_banner','-v','error','-y','-f','lavfi','-i','testsrc2=size=1280x720:rate=25','-t','5','-c:v','libx264','-preset','ultrafast','-pix_fmt','yuv420p',source],'source');
(async()=>{
 for(const [name,pal,intel,multi] of [['pal-cpu',true,false,false],['pal-qsv',true,true,true],['ntsc-cpu',false,false,false],['ntsc-qsv',false,true,false]]){
  const work=path.join(base,'.brennsuite-'+require('node:crypto').randomUUID().replaceAll('-','')),menuDir=path.join(work,'menus');fs.mkdirSync(menuDir,{recursive:true});
  // PAL reproduces the reported close-marker failure. In NTSC, 1.2/1.24
  // can legitimately straddle a GOP, so use two marks inside the same GOP.
  const media=(id,role)=>({Id:id,Name:id,Role:role,Path:source,Info:{DurationSeconds:5,Fps:25,Width:1280,Height:720,Codec:'h264',HasAudio:false,AudioStreams:[]},Chapters:[{Seconds:0},{Seconds:pal?1.2:.7},{Seconds:pal?1.24:.71},{Seconds:2.4}],ReturnMenuId:'mainmenu'});
  const button=(id,text,y,action,target,seconds=0)=>({Id:id,Kind:'Button',Text:text,X:140,Y:y,Width:600,Height:90,Action:action,TargetId:target,ChapterSeconds:seconds,FocusColor:'#43D6BF',ActiveColor:'#F5C66C'});
  const p={Name:'DVD Repair Test',Format:'Dvd',CapacityGb:4.7,Pal:pal,EncodingPolicy:'Automatic',RenderEngine:intel?'Automatic':'Cpu',Quality:'Fast',LockIntro:true,Media:[media('main','MainFilm')],Menus:[{Id:'mainmenu',Name:'Hauptmenü',DurationSeconds:1,BackgroundPath:'',BackgroundIsVideo:false,AudioPath:'',Elements:[button('start','Film starten',350,'PlayFilm','main'),button('chapter','Kapitel starten',500,'Chapter','main',2.4)]}]};
  if(multi){p.Media.push(media('bonus','Bonus'),media('intro','Intro'));p.Menus.push({Id:'bonusmenu',Name:'Bonus',DurationSeconds:1,BackgroundPath:'',BackgroundIsVideo:false,AudioPath:'',Elements:[button('bonusplay','Bonus starten',350,'PlayFilm','bonus'),button('back','Zurück',500,'Back','mainmenu')]});p.Menus[0].Elements.push(button('bonusopen','Bonus',650,'OpenMenu','bonusmenu'));p.Media[1].ReturnMenuId='bonusmenu';}
  for(const page of p.Menus){const c=createCanvas(1920,1080),x=c.getContext('2d');x.fillStyle='#101D2C';x.fillRect(0,0,1920,1080);x.font='42px Arial';x.fillStyle='white';for(const b of page.Elements)x.fillText(b.Text,b.X,b.Y+55);fs.writeFileSync(path.join(menuDir,'page-'+page.Id+'.png'),c.toBuffer('image/png'));}
  const image=path.join(base,name+'-'+Date.now()+'.iso'),job={project:p,output:{Kind:'Iso',Path:image},work,menuDir,ffmpeg,ffprobe,capabilities:{IntelMpeg2:intel},decisions:Object.fromEntries(p.Media.map(m=>[m.Id,{CopyVideo:false,CopyAudio:false}]))};
  const jobPath=path.join(work,'job.json');fs.writeFileSync(jobPath,JSON.stringify(job));command(process.execPath,[path.join(__dirname,'bridge.cjs'),jobPath],name);
  const authored=path.join(work,'authored'),ifo=parseIfo(fs.readFileSync(path.join(authored,'VIDEO_TS/VTS_01_0.IFO')));
  assert.equal(ifo.titles[0].length,3,'GOP-nahe Kapitel müssen vor Menüerstellung zusammengeführt werden');
  assert.throws(()=>validateTitleChapters(authored,ifo.titles.map((chapters,n)=>({fps:pal?25:30000/1001,chapters:n===0?[0,1.2,1.24,2.4]:chapters.map(c=>c.start)}))),/Kapitel geplant/,'Ungültige Kapitelnummerierung muss die Ausgabe sperren');
  await validateDvdFolder(authored);
  const start=ifo.titles[0][1].first,bytes=fs.readFileSync(path.join(authored,'VIDEO_TS/VTS_01_1.VOB')),sample=path.join(work,'chapter2.mpg');fs.writeFileSync(sample,bytes.subarray(start*2048));
  command(ffmpeg,['-hide_banner','-v','error','-f','mpeg','-i',sample,'-map','0:v:0','-frames:v','1','-f','null','NUL'],name+'-seek');
  command(process.execPath,[path.join(__dirname,'dvd-image-check.cjs'),image],name+'-image');
  fs.writeFileSync(path.join(base,name+'-result.json'),JSON.stringify({image,authored,chapters:ifo.titles[0].length,chapter2Sector:start,pal,intel,multi}));
  console.log('PASS '+name+': actual pipeline → chapter mapping → video restart → DVD-ISO safety');
 }
})().catch(error=>{console.error(error);process.exitCode=1;});
