'use strict';
const fs=require('node:fs');
const signature=Buffer.from([0,0,1,0xbf,3,0xd4,0]);
function inspectSector(sector){
 const at=sector.indexOf(signature);if(at<0)return null;
 const h=at+7+96;if(h+46+36*18>sector.length)throw Error('Unvollständiges DVD-Navigationspaket.');
 const count=sector[h+17]&63,groups=(sector[h+14]>>4)&3;
 if(!count)return null;
 if(!groups||count>Math.floor(36/groups))throw Error('Ungültige DVD-Button-Gruppe.');
 const displayTypes=[sector[h+14]&7,(sector[h+15]>>4)&7,sector[h+15]&7];
 for(let group=0;group<groups;group++){
  if(!displayTypes[group])continue;
  for(let i=0;i<count;i++){
   const offset=h+46+18*(group*Math.floor(36/groups)+i),b=sector.subarray(offset,offset+18);
   const x0=((b[0]&63)<<4)|(b[1]>>4),x1=((b[1]&3)<<8)|b[2],y0=((b[3]&63)<<4)|(b[4]>>4),y1=((b[4]&3)<<8)|b[5];
   if(x1<=x0||y1<=y0||!b.subarray(10).some(v=>v!==0))throw Error(`DVD-Menü: Button ${i+1} hat keine gültige Trefferfläche oder keinen Navigationsbefehl. Die Ausgabe wird nicht als fertig freigegeben.`);
  }
 }
 return count;
}
function validateMenuNavigation(file){
 const fd=fs.openSync(file,'r'),sector=Buffer.alloc(2048);let checked=0;
 try{while(fs.readSync(fd,sector,0,2048,null)===2048)if(inspectSector(sector)!==null)checked++;}finally{fs.closeSync(fd);}
 if(!checked)throw Error('Keine bedienbare DVD-Menünavigation gefunden.');return checked;
}
module.exports={inspectSector,validateMenuNavigation};
