'use strict';
const fs=require('node:fs'),path=require('node:path');
const {run}=require('./vendor/discforge/src/core/util');
const {runFfmpeg}=require('./progress.cjs');
const N=n=>String(Number(n).toFixed(6)).replace(/0+$/,'').replace(/\.$/,'');
function rate(f,uhd){const allowed=uhd?[23.976023976,24,25,29.97002997,30,50,59.94005994,60]:[23.976023976,24];return allowed.find(x=>Math.abs(x-f)<.02)||23.976023976;}
function fpsExpr(f){return Math.abs(f-23.976023976)<.001?'24000/1001':Math.abs(f-29.97002997)<.001?'30000/1001':Math.abs(f-59.94005994)<.001?'60000/1001':N(f);}
async function staticHdr(tools,ctx,source){
  const r=await run(ctx,tools.ffprobe,['-v','error','-select_streams','v:0','-read_intervals','%+#1','-show_frames','-of','json',source],{capture:true});
  const data=JSON.parse(r.stdout);const side=data.frames?.[0]?.side_data_list||[];
  const md=side.find(x=>x.side_data_type==='Mastering display metadata');
  const cll=side.find(x=>x.side_data_type==='Content light level metadata');
  const rational=(s,m)=>{const a=String(s).split('/').map(Number);return Math.round(a[0]/(a[1]||1)*m);};
  if(!md)throw Error('HDR-Neukodierung benötigt nachgewiesene Mastering-Display-Metadaten. Bitte kompatibles UHD-Material unverändert übernehmen oder einen SDR-Master verwenden.');
  let opts=`:master-display=G(${rational(md.green_x,50000)},${rational(md.green_y,50000)})B(${rational(md.blue_x,50000)},${rational(md.blue_y,50000)})R(${rational(md.red_x,50000)},${rational(md.red_y,50000)})WP(${rational(md.white_point_x,50000)},${rational(md.white_point_y,50000)})L(${rational(md.max_luminance,10000)},${rational(md.min_luminance,10000)})`;
  if(cll)opts+=`:max-cll=${cll.max_content||0},${cll.max_average||0}`;
  return opts;
}
function encoderArgs(format,engine,caps,bitrate,fps,hdr='',quality='High',peakKbps=9000){
  const g=String(Math.round(fps));
  if(format==='Dvd'){
    const intel=engine!=='Cpu'&&caps.IntelMpeg2;
    return ['-c:v',intel?'mpeg2_qsv':'mpeg2video',...(intel?['-preset',quality==='Fast'?'fast':quality==='Balanced'?'medium':'slow']:['-mbd',quality==='Fast'?'simple':quality==='Balanced'?'bits':'rd','-trellis',quality==='Fast'?'0':'1']),'-b:v',`${bitrate}k`,'-maxrate',`${peakKbps}k`,'-bufsize',intel?'1792k':'1835008','-g',g==='25'?'15':'18','-bf','2','-flags','+cgop',...(intel?[]:['-sc_threshold','1000000000']),'-pix_fmt',intel?'nv12':'yuv420p','-aspect','16:9','-f','mpeg2video'];
  }
  const uhd=format==='Uhd',nv=(engine==='Automatic'||engine==='Nvidia')&&(uhd?caps.NvidiaHevc:caps.NvidiaH264)&&!hdr;
  if(nv)return ['-c:v',uhd?'hevc_nvenc':'h264_nvenc','-preset',quality==='Fast'?'p4':quality==='Balanced'?'p5':'p6','-tune','hq','-rc','vbr','-multipass','qres','-spatial-aq','1','-b:v',`${bitrate}k`,'-maxrate',uhd?'90000k':'38000k','-bufsize',uhd?'90000k':'30000k','-profile:v',uhd?'main10':'high','-level:v',uhd?'5.1':'4.1','-bluray-compat','1','-aud','1','-g',g,'-bf','3','-b_ref_mode','disabled','-pix_fmt',uhd?'p010le':'yuv420p',...(uhd?['-tier','high']:[]),'-f',uhd?'hevc':'h264'];
  if((engine==='Intel'||engine==='Automatic')&&!hdr&&(uhd?caps.IntelHevc:caps.IntelH264))return ['-c:v',uhd?'hevc_qsv':'h264_qsv','-preset',quality==='Fast'?'fast':quality==='Balanced'?'medium':'slow','-profile:v',uhd?'main10':'high','-level:v',uhd?'51':'41','-b:v',`${bitrate}k`,'-maxrate',uhd?'90000k':'38000k','-bufsize',uhd?'90000k':'30000k','-g',g,'-bf','3','-flags','+cgop','-forced_idr','1','-pix_fmt',uhd?'p010le':'nv12','-f',uhd?'hevc':'h264'];
  const preset=quality==='Fast'?'fast':quality==='Balanced'?'medium':'slow';
  return uhd?['-c:v','libx265','-preset',preset,'-b:v',`${bitrate}k`,'-pix_fmt','yuv420p10le','-x265-params',`uhd-bd=1:keyint=${g}:min-keyint=1:open-gop=0:repeat-headers=1:aud=1:hrd=1:vbv-maxrate=90000:vbv-bufsize=90000:pools=12:frame-threads=4${hdr}`,'-f','hevc']:['-c:v','libx264','-preset',preset,'-profile:v','high','-level:v','4.1','-b:v',`${bitrate}k`,'-pix_fmt','yuv420p','-x264-params',`bluray-compat=1:keyint=${g}:min-keyint=1:open-gop=0:vbv-maxrate=38000:vbv-bufsize=30000:nal-hrd=vbr:slices=4:aud=1`,'-f','h264'];
}
async function encodeTitle(ctx,tools,project,caps,media,decision,work,index,bitrate,report,onProgress=()=>{}){
  const info=media.Info,format=project.Format,uhd=format==='Uhd',dvd=format==='Dvd';
  const selected=info.AudioStreams?.length?info.AudioStreams.filter(a=>a.Enabled):info.HasAudio?[{Index:1,Codec:info.AudioCodec,Channels:info.AudioChannels,Language:'und',Enabled:true}]:[];
  const audioBits=selected.length?selected.reduce((sum,a)=>sum+((decision.AudioStreams?.find(d=>d.Index===a.Index)?.Copy??decision.CopyAudio)?(a.BitRate||info.AudioBitRate||640000):a.Channels>2?448000:256000),0):192000;
  const peakKbps=dvd?Math.min(9000,Math.floor(9500-audioBits/1000)):9000;
  if(dvd){if(peakKbps<1000)throw Error('Zu viele Tonspuren für das DVD-Gesamtbitbudget.');bitrate=Math.min(bitrate,Math.floor(peakKbps*.90));if(decision.CopyVideo&&info.DeclaredPeakBitrate>peakKbps*1000)throw Error('Kopierte DVD-Video- und Audiostreams überschreiten zusammen das Multiplexbudget.');}
  if(info.HasDynamicHdr)throw Error(`${media.Name}: Dolby Vision/HDR10+ ist noch nicht sicher nachgewiesen; keine automatische Verarbeitung.`);
  const fps=decision.CopyVideo?info.Fps:dvd?(project.Pal?25:30000/1001):rate(info.Fps,uhd),fpsText=fpsExpr(fps);
  const codec=dvd?'mpeg2':uhd?'hevc':'h264';
  const video=path.join(work,`title_${index}.${dvd?'m2v':uhd?'hevc':'h264'}`),audio=path.join(work,`title_${index}.ac3`);
  report(`${media.Name}: ${decision.CopyVideo?'Video unverändert übernehmen':'Video kodieren'}`);
  const tick=(start,weight,label)=>(f,detail)=>onProgress(start+weight*f,detail||label,f*100);
  const videoLabel=`${media.Name}: ${decision.CopyVideo?'Video übernehmen':'Video kodieren'}`;
  const base=['-y','-hide_banner','-nostdin','-i',media.Path,'-map','0:v:0','-an','-sn','-dn'];
  if(decision.CopyVideo)await runFfmpeg(ctx,tools,[...base,'-c:v','copy',...(!dvd?['-bsf:v',uhd?'hevc_mp4toannexb':'h264_mp4toannexb']:[]),'-f',dvd?'mpeg2video':codec,video],info.DurationSeconds,videoLabel,tick(0,.8,videoLabel));
  else{
    const w=dvd?720:uhd?3840:1920,h=dvd?(project.Pal?576:480):uhd?2160:1080;
    let hdr='';
    if(info.HasHdrMetadata&&uhd){hdr=`:hdr10=1:hdr10-opt=1:colorprim=bt2020:transfer=${info.ColorTransfer==='arib-std-b67'?'arib-std-b67':'smpte2084'}:colormatrix=bt2020nc`+await staticHdr(tools,ctx,media.Path);report('HDR10-Metadaten erhalten: libx265 für diesen Titel.');}
    const fitW=dvd?1920:w,fitH=dvd?1080:h;
    let filter=`scale=w=trunc(iw*sar/2)*2:h=ih,setsar=1,scale=${fitW}:${fitH}:force_original_aspect_ratio=decrease:flags=lanczos,pad=${fitW}:${fitH}:(ow-iw)/2:(oh-ih)/2${dvd?`,scale=${w}:${h}:flags=lanczos`:''},setsar=${dvd?(project.Pal?'64/45':'32/27'):'1'},fps=${fpsText}`;
    if(info.HasHdrMetadata&&!uhd)filter=`zscale=t=linear:npl=100,format=gbrpf32le,tonemap=tonemap=hable:desat=0,zscale=p=bt709:t=bt709:m=bt709:r=tv,${filter}`;
    const args=encoderArgs(format,project.RenderEngine,caps,bitrate,fps,hdr,project.Quality,peakKbps);
    report(`${media.Name}: Encoder ${args[args.indexOf('-c:v')+1]} · ${project.RenderEngine==='Automatic'?'automatisch nach Disc-Format und verfügbarer Hardware':'manuelle Vorgabe'}`);
    await runFfmpeg(ctx,tools,[...base,'-vf',filter,...args,video],info.DurationSeconds,videoLabel,tick(0,.8,videoLabel));
  }
  const tracks=[];
  for(const [trackIndex,a] of selected.entries()){
    const copy=decision.AudioStreams?.find(d=>d.Index===a.Index)?.Copy??decision.CopyAudio;
    const pcm=copy&&a.Codec.startsWith('pcm'),file=path.join(work,`title_${index}_a${a.Index}.${pcm?'wav':'ac3'}`);
    const lang=/^[a-z]{3}$/i.test(a.Language)?a.Language:'und';
    const args=['-y','-hide_banner','-nostdin','-i',media.Path,'-map',`0:${a.Index}`,'-vn','-sn'];
    report(`${media.Name}: Tonspur ${a.Index} (${lang}) ${copy?'übernehmen':'in AC-3 umwandeln'}`);
    if(copy)args.push('-c:a','copy');else args.push('-c:a','ac3','-b:a',a.Channels>2?'448k':'256k','-ar','48000','-ac',a.Channels>2?'6':'2');
    await runFfmpeg(ctx,tools,[...args,file],info.DurationSeconds,`${media.Name}: Tonspur ${a.Index}`,tick(.8+.15*trackIndex/selected.length,.15/selected.length,''));tracks.push({file,lang,codec:pcm?'lpcm':'ac3'});
  }
  if(!tracks.length){await runFfmpeg(ctx,tools,['-y','-hide_banner','-f','lavfi','-i','anullsrc=r=48000:cl=stereo','-t',N(info.DurationSeconds),'-c:a','ac3','-b:a','192k',audio],info.DurationSeconds,`${media.Name}: stille Tonspur`,tick(.8,.15,''));tracks.push({file:audio,lang:'und',codec:'ac3'});}
  if(dvd){const mpg=path.join(work,`title_${index}.mpg`);await runFfmpeg(ctx,tools,['-y','-hide_banner','-fflags','+genpts','-r',fpsText,'-i',video,...tracks.flatMap(a=>['-i',a.file]),'-map','0:v',...tracks.flatMap((_,j)=>['-map',`${j+1}:a`]),'-c','copy','-bsf:v','dump_extra=freq=keyframe','-f','dvd','-muxrate','10080000',mpg],info.DurationSeconds,`${media.Name}: Bild und Ton zusammenführen`,tick(.95,.05,''));return {mpg,audio:tracks,subs:[],fps,duration:info.DurationSeconds};}
  onProgress(1,`${media.Name}: Bild und Ton vorbereitet`);
  return {video,videoCodec:codec,audio:tracks,subs:[],fps,duration:info.DurationSeconds};
}
async function encodeMenu(ctx,tools,p,caps,page,png,work,index,onProgress=()=>{}){
  const dvd=p.Format==='Dvd',uhd=p.Format==='Uhd',w=dvd?720:uhd?3840:1920,h=dvd?(p.Pal?576:480):uhd?2160:1080;
  const fps=dvd?(p.Pal?25:30000/1001):24000/1001,fpsText=fpsExpr(fps);
  const motion=page.BackgroundIsVideo&&page.BackgroundPath,duration=page.DurationSeconds;
  const video=path.join(work,`menu_${index}.${dvd?'m2v':uhd?'hevc':'h264'}`),audio=path.join(work,`menu_${index}.ac3`);
  const input=motion?['-stream_loop','-1','-ss',N(page.BackgroundStart),'-i',page.BackgroundPath,'-loop','1','-i',png]:['-loop','1','-framerate',fpsText,'-i',png];
  const viewW=dvd?1920:w,viewH=dvd?1080:h;
  const vf=motion?`[0:v]scale=w=trunc(iw*sar/2)*2:h=ih,setsar=1,scale=${viewW}:${viewH}:force_original_aspect_ratio=increase,crop=${viewW}:${viewH},scale=${w}:${h},fps=${fpsText}[bg];[1:v]scale=${w}:${h}[art];[bg][art]overlay=0:0,setsar=${dvd?(p.Pal?'64/45':'32/27'):'1'}[v]`:`[0:v]scale=${w}:${h}:flags=lanczos,fps=${fpsText},setsar=${dvd?(p.Pal?'64/45':'32/27'):'1'}[v]`;
  await runFfmpeg(ctx,tools,['-y','-hide_banner','-nostdin',...input,'-filter_complex',vf,'-map','[v]','-an','-t',N(duration),...encoderArgs(p.Format,p.RenderEngine,caps,dvd?6000:uhd?16000:8000,fps,'',p.Quality),video],duration,`Menü ${page.Name}: Video`,(f,s)=>onProgress(.8*f,s,f*100));
  let backgroundAudio=false;
  if(motion&&!page.AudioPath){const probe=await run(ctx,tools.ffprobe||tools.ffmpeg.replace(/ffmpeg(\.exe)?$/i,'ffprobe$1'),['-v','error','-select_streams','a','-show_entries','stream=index','-of','json',page.BackgroundPath],{capture:true});backgroundAudio=JSON.parse(probe.stdout).streams?.length>0;}
  const ain=page.AudioPath?['-stream_loop','-1','-i',page.AudioPath]:backgroundAudio?['-stream_loop','-1','-ss',N(page.BackgroundStart),'-i',page.BackgroundPath]:['-f','lavfi','-i','anullsrc=r=48000:cl=stereo'];
  await runFfmpeg(ctx,tools,['-y','-hide_banner',...ain,'-vn','-t',N(duration),'-c:a','ac3','-b:a','192k','-ar','48000','-ac','2',audio],duration,`Menü ${page.Name}: Ton`,(f,s)=>onProgress(.8+.15*f,s,f*100));
  if(dvd){const mpg=path.join(work,`menu_${index}.mpg`);await runFfmpeg(ctx,tools,['-y','-hide_banner','-fflags','+genpts','-r',fpsText,'-i',video,'-i',audio,'-c','copy','-bsf:v','dump_extra=freq=keyframe','-f','dvd','-muxrate','10080000',mpg],duration,`Menü ${page.Name}: Bild und Ton zusammenführen`,(f,s)=>onProgress(.95+.05*f,s,f*100));return {mpg};}
  onProgress(1,`Menü ${page.Name}: fertig`);
  return {video,audio,spec:{width:w,height:h,fps,codec:uhd?'hevc':'h264',igWidth:1920,igHeight:1080}};
}
module.exports={encodeTitle,encodeMenu,encoderArgs};
