'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const {dvdMasks}=require('./bridge.cjs');
(async()=>{
 const work=path.resolve('artifacts/tests/dvd-menu-regression');fs.mkdirSync(work,{recursive:true});
 const buttons=Array.from({length:6},(_,i)=>({id:i+1,source:{Id:'b'+i,Shape:'Rounded',X:i?133:1390,Y:i?474+(i-1)*100:909,Width:i?600:440,Height:80,FocusColor:'#43D6BF',ActiveColor:'#F5C66C',Color:'#FFFFFF',Opacity:i?.7:.5},navIds:{up:1,down:2,left:1,right:1}}));
 for(const b of buttons)for(const state of ['focus','active']){
   const c=createCanvas(b.source.Width,80),x=c.getContext('2d');x.globalAlpha=b.source.Opacity;x.fillStyle=state==='focus'?b.source.FocusColor:b.source.ActiveColor;x.fillRect(0,0,c.width,c.height);x.font='italic 52px Segoe Script';x.fillStyle='white';x.fillText('Bonus '+b.id,30,58);fs.writeFileSync(path.join(work,`${state}-page-${b.source.Id}.png`),c.toBuffer('image/png'));
 }
 const masks=await dvdMasks({source:{Id:'page'},buttons},true,work,0,work);
 const canvas=createCanvas(720,576),ctx=canvas.getContext('2d');ctx.drawImage(await loadImage(masks.highlight),0,0);
 for(const button of masks.buttons){const bytes=ctx.getImageData(button.x0+4,button.y0+4,button.x1-button.x0-8,button.y1-button.y0-8).data;assert.ok(bytes.every((v,i)=>i%4!==3||v===0),'DVD-Fokus übermalt den eingebrannten Text nicht');}
 console.log('PASS sechs DVD-Buttons mit unterschiedlicher Transparenz: Fokus innen transparent, keine Schriftquantisierung');
})().catch(e=>{console.error(e);process.exitCode=1;});
