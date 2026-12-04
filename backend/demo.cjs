'use strict';
const fs=require('node:fs'),path=require('node:path'),{execFileSync}=require('node:child_process');
const {createCanvas}=require('@napi-rs/canvas');
const format=process.argv[2]||'Dvd',root=path.resolve(__dirname,'..'),base=path.join(root,'artifacts','tests');fs.mkdirSync(base,{recursive:true});
const ffmpeg=process.env.BRENNSUITE_FFMPEG||'ffmpeg';
const ffprobe=(process.env.BRENNSUITE_FFPROBE||ffmpeg.replace(/ffmpeg(\.exe)?$/i,(_,ext)=>'ffprobe'+(ext||''))),work=path.join(base,'.brennsuite-'+require('node:crypto').randomUUID().replaceAll('-','')),menuDir=path.join(work,'menus');fs.mkdirSync(menuDir,{recursive:true});
const source=path.join(base,'source.mp4');
if(!fs.existsSync(source))execFileSync(ffmpeg,['-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=1280x720:rate=24','-f','lavfi','-i','sine=frequency=440:sample_rate=48000','-t','3','-c:v','h264_nvenc','-preset','p4','-c:a','aac','-y',source]);
const text=(Text,X,Y,Width=700,Height=100)=>({Id:Text.replace(/\W/g,''),Kind:'Button',Text,X,Y,Width,Height,FocusColor:'#43D6BF',ActiveColor:'#F5C66C'});
const project={Name:'Brennsuite Test',Format:format,Pal:true,EncodingPolicy:'Automatic',RenderEngine:'Automatic',LockIntro:true,CapacityGb:format==='Dvd'?4.7:format==='Uhd'?66:25,
Media:['main','bonus','intro'].map((Id,i)=>({Id,Path:source,Name:Id,Role:i===2?'Intro':i===1?'Bonus':'MainFilm',Chapters:[{Seconds:0},{Seconds:1}],Info:{Width:1280,Height:720,DurationSeconds:3,Codec:'h264',Fps:24,HasAudio:true,AudioCodec:'aac',AudioChannels:1},ReturnMenuId:i===1?'bonusmenu':'mainmenu'})),
Menus:[{Id:'mainmenu',Name:'Hauptmenü',DurationSeconds:2,BackgroundPath:'',BackgroundIsVideo:false,AudioPath:'',Elements:[{...text('Film starten',150,450),Action:'PlayFilm',TargetId:'main'},{...text('Bonusmaterial',150,600),Action:'OpenMenu',TargetId:'bonusmenu'}]},{Id:'bonusmenu',Name:'Bonusmaterial',DurationSeconds:2,BackgroundPath:'',BackgroundIsVideo:false,AudioPath:'',Elements:[{...text('Bonusclip',150,450),Action:'PlayFilm',TargetId:'bonus'},{...text('Zurueck',150,600),Action:'Back',TargetId:'mainmenu'}]}]};
for(const pg of project.Menus){const c=createCanvas(1920,1080),x=c.getContext('2d');x.fillStyle='#101D2C';x.fillRect(0,0,1920,1080);x.font='bold 80px Segoe UI';x.fillStyle='#ffffff';x.fillText(pg.Name,150,240);x.font='44px Segoe UI';for(const e of pg.Elements){x.fillStyle='#263B50';x.fillRect(e.X,e.Y,e.Width,e.Height);x.fillStyle='#ffffff';x.fillText(e.Text,e.X+30,e.Y+64);}fs.writeFileSync(path.join(menuDir,'page-'+pg.Id+'.png'),c.toBuffer('image/png'));}
const job={project,output:{Kind:'Iso',Path:path.join(base,`test-${format}-${Date.now()}.iso`)},work,menuDir,ffmpeg,ffprobe,capabilities:{NvidiaH264:true,NvidiaHevc:true,IntelMpeg2:true},decisions:Object.fromEntries(project.Media.map(m=>[m.Id,{CopyVideo:false,CopyAudio:false}]))};
const jobPath=path.join(work,'job.json');fs.writeFileSync(jobPath,JSON.stringify(job,null,2));
console.log(jobPath);
