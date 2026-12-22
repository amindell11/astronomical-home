import {createWorld} from '../../petri/core.mjs';
import {attachPhysicalWeld,WELD_SLOTS} from '../../neon/brains/scrap_weld.mjs';
import {writeFileSync} from 'node:fs';
const w=createWorld({seed:410035,density:0,team:{faction:'shoal',rivals:0,minions:1}});
const tug=w.ships[1],S=[{lx:0,ly:0}];Object.assign(tug,{x:0,y:0,vx:10,vy:0,yaw:0,yawRate:0});
const results=[];
for(const [i,slot] of WELD_SLOTS.entries()){
  S.push(slot);
  const sum=f=>S.reduce((a,p)=>a+f(p),0),cx=sum(p=>p.lx)/S.length,cy=sum(p=>p.ly)/S.length;
  const polar=100*S.length+215*sum(p=>(p.lx-cx)**2+(p.ly-cy)**2);
  const wreck={id:200+i,cls:'ValisMinion',gunName:'LightRippers',x:slot.lx,y:slot.ly,vx:0,vy:0,inertia:100,d:{mass:215,radius:1}};
  attachPhysicalWeld(w,tug,wreck);
  results.push({count:i+1,cx,cy,polar,computed:tug.d.inertia,expectedPx:2150,computedPx:tug.d.mass*tug.vx,
    expectedVx:10/S.length,computedVx:tug.vx,expectedSpin:cy*2150/polar,computedSpin:tug.yawRate,radius:tug.d.radius});
}
console.log(results);
writeFileSync('weld_check.json',JSON.stringify(results,null,2));

