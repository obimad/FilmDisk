'use strict';
const {run}=require('./vendor/discforge/src/core/util');
function clock(seconds){seconds=Number.isFinite(seconds)?Math.max(0,Math.floor(seconds)):0;return [Math.floor(seconds/3600),Math.floor(seconds/60)%60,seconds%60].map(x=>String(x).padStart(2,'0')).join(':');}
function createFfmpegProgress(duration,callback){
  let state={},last=0;
  return line=>{
    const m=/^([a-z_]+)=(.*)$/.exec(line);if(!m)return;
    state[m[1]]=m[2];if(m[1]!=='progress')return;
    const raw=Number(state.out_time_us),seconds=Number.isFinite(raw)?Math.max(0,raw/1e6):last*duration,speed=Number(String(state.speed||'').replace(/x$/,''));
    const fraction=Math.max(last,Math.min(.999,seconds/Math.max(.001,duration)));last=fraction;
    callback(fraction,`${clock(seconds)} / ${clock(duration)}${speed>0?` · ${speed.toFixed(2)}× · Rest ca. ${clock(Math.max(0,duration-seconds)/speed)}`:''}`);
    state={};
  };
}
async function runFfmpeg(ctx,tools,args,duration,label,report){
  report?.(0,label);
  await run(ctx,tools.ffmpeg,['-progress','pipe:1','-stats_period','0.5','-nostats',...args],{captureStdout:false,onLine:createFfmpegProgress(duration,(f,detail)=>report?.(f,`${label} · ${detail}`))});
  report?.(1,`${label} · fertig`);
}
function durationWeights(media){const total=media.reduce((s,m)=>s+Math.max(1,m.Info.DurationSeconds),0);let done=0;return media.map(m=>{const start=done/total;done+=Math.max(1,m.Info.DurationSeconds);return {start,weight:Math.max(1,m.Info.DurationSeconds)/total};});}
module.exports={createFfmpegProgress,runFfmpeg,durationWeights,clock};
