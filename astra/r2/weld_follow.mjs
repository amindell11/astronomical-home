import {createWorld,step,dist,foes} from '../../petri/core.mjs';
import scrap,{attachPhysicalWeld,weldWorldPos,WELD_SLOTS} from '../../neon/brains/scrap_weld.mjs';
import {BOTS} from '../../petri/bots/index.mjs';
import {writeFileSync} from 'node:fs';
const cross=(x,y,u,v)=>x*v-y*u;
const sample=seed=>createWorld({seed,density:0,team:{faction:'shoal',rivals:0,minions:1}});
const welds=[];
const first=Number(process.argv[2]??410701),file=process.argv[3]??'weld_follow';
for(const y of [2.05,-5]){
  const w=sample(y>0?410037:410038),s=w.ships[1];
  Object.assign(s,{x:0,y:0,yaw:0,yawRate:0,vx:5,vy:0});
  const dead={id:200,cls:'ValisMinion',gunName:'LightRippers',x:0,y,vx:-5,vy:0,inertia:100,d:{mass:215,radius:1}};
  const pre=215*y*5;
  attachPhysicalWeld(w,s,dead);
  const post=s.d.inertia*s.yawRate;
  const pos=weldWorldPos(s,s.welds[0]);
  welds.push({y,pre,post,mountJump:dist(pos,dead),polar:s.d.inertia,omega:s.yawRate,vx:s.vx});
}
const w=sample(410039),s=w.ships[1];
Object.assign(s,{x:16,y:0,yaw:0,yawRate:0,vx:0,vy:0});
const dead={id:200,cls:'ValisMinion',gunName:'LightRippers',x:16,y:2.05,vx:0,vy:0,inertia:100,d:{mass:215,radius:1}};
attachPhysicalWeld(w,s,dead);
s.yawRate=1;
function center(){
  const p=weldWorldPos(s,s.welds[0]);
  return {x:(s.x+p.x)/2,y:(s.y+p.y)/2};
}
const old=center();
step(w);
const shift=dist(old,center());
const events=[];
for(let seed=first;seed<first+8;seed++){
  const a=createWorld({seed,density:.35,team:{faction:'shoal',rivals:1,minions:3}});
  const brain=scrap('weld'),bot=BOTS.kite();
  while(a.t<30&&a.hero.alive&&foes(a).length){
    const before=a.ships.map(u=>({...u,d:{...u.d}}));
    const e0=a.events.length;
    bot.act(a,a.hero);brain.act(a,foes(a));
    for(const e of a.events.slice(e0))if(e.e==='weld'){
      const old=before[e.id],now=a.ships[e.id],wreck=brain.stats().cousins.find(z=>z.id===e.cousinId);
      const wp=weldWorldPos(now,now.welds[e.count-1]);
      const x0=old.x+(old.comLx??0)*Math.cos(old.yaw)-(old.comLy??0)*Math.sin(old.yaw);
      const y0=old.y+(old.comLx??0)*Math.sin(old.yaw)+(old.comLy??0)*Math.cos(old.yaw);
      const mu=old.d.mass*wreck.d.mass/(old.d.mass+wreck.d.mass);
      const l=old.d.inertia*old.yawRate+wreck.inertia*wreck.yawRate+
        mu*cross(wreck.x-x0,wreck.y-y0,wreck.vx-old.vx,wreck.vy-old.vy);
      events.push({seed,t:a.t,count:e.count,from:dist(old,wreck),jump:dist(wp,wreck),preL:l,postL:now.d.inertia*now.yawRate,rate:now.yawRate,cap:now.d.maxYawRate*Math.PI/180,incoming:.5*mu*((wreck.vx-old.vx)**2+(wreck.vy-old.vy)**2)+.5*(old.d.inertia*old.yawRate**2+wreck.inertia*wreck.yawRate**2),rotational:.5*now.d.inertia*now.yawRate**2});
    }
    step(a);
  }
}
console.log({welds,shift,actual:events.length,signChanges:events.filter(x=>x.preL*x.postL<0).length});
writeFileSync(file+'.json',JSON.stringify({welds,shift,events},null,2));

