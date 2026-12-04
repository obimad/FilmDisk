const fs=require('node:fs'),path=require('node:path'),{execFileSync}=require('node:child_process');
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const {encodeTitle,encodeMenu}=require('./encode.cjs');const{JobContext}=require('./vendor/discforge/src/core/util');
(async()=>{
 const root=path.resolve(__dirname,'..'),work=path.join(root,'artifacts/tests/geometry');fs.mkdirSync(work,{recursive:true});
 const ffmpeg=process.env.BRENNSUITE_FFMPEG||'ffmpeg';
 const source=path.join(work,'square.mp4');execFileSync(ffmpeg,['-hide_banner','-loglevel','error','-f','lavfi','-i','color=c=black:s=1920x1080:r=25,drawbox=x=760:y=340:w=400:h=400:color=white:t=fill','-t','1','-c:v','libx264','-preset','ultrafast','-y',source]);
 const tools={ffmpeg},ctx=new JobContext({onLog:()=>{}}),project={Format:'Dvd',RenderEngine:'Automatic',Pal:true},caps={IntelMpeg2:true};
 const t=await encodeTitle(ctx,tools,project,caps,{Name:'Quadrat',Path:source,Info:{Fps:25,DurationSeconds:1,HasAudio:false}},{CopyVideo:false,CopyAudio:true},work,1,6000,()=>{});
 const overlay=path.join(work,'overlay.png');fs.writeFileSync(overlay,createCanvas(1920,1080).toBuffer('image/png'));
 const m=await encodeMenu(ctx,tools,project,caps,{BackgroundIsVideo:true,BackgroundPath:source,BackgroundStart:0,DurationSeconds:1},overlay,work,1);
 for(const [name,file]of [['Titel',t.mpg],['Videomenü',m.mpg]]){
  const png=path.join(work,name+'.png');execFileSync(ffmpeg,['-hide_banner','-loglevel','error','-i',file,'-frames:v','1','-vf','scale=1920:1080','-y',png]);
  const c=createCanvas(1920,1080),x=c.getContext('2d');x.drawImage(await loadImage(png),0,0);const data=x.getImageData(0,0,1920,1080).data;let x0=1920,y0=1080,x1=0,y1=0;
  for(let y=0;y<1080;y++)for(let xx=0;xx<1920;xx++){let at=(y*1920+xx)*4;if(data[at]>180&&data[at+1]>180&&data[at+2]>180){x0=Math.min(x0,xx);x1=Math.max(x1,xx);y0=Math.min(y0,y);y1=Math.max(y1,y);}}
  const width=x1-x0+1,height=y1-y0+1;console.log(name,width,height);if(Math.abs(width/height-1)>.02)throw Error('FAIL DVD-Geometrie verzerrt: '+name);console.log('PASS '+name+' bleibt quadratisch nach DVD-Anamorphausgabe');
 }
})().catch(e=>{console.error(e);process.exitCode=1;});
