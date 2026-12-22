import fs from 'node:fs';
import {scene,PILOTS} from '../../lead/table.mjs';
import {late} from '../../opus/r3/pilots.mjs';
import {DT,foes,dist,step,clearLine,rocksNear,wrap,headingOf} from '../../petri/core.mjs';

const radius=(s,n)=>{
  const d=s.d,q=1/(1+DT*d.linearDrag);
  const push=Math.hypot(Math.max(d.fwd,d.rev),d.maxStrafe)/d.mass;
  let v=0,L=0;
  for(let i=0;i<n;i++){v=Math.min(d.maxSpeed,v*q+push*DT);L+=v*DT;}
  return L;
};
function bound(seed){
  const S=scene(seed,'bastion','new'),{w,J}=S,h=w.hero,crew=foes(w);
  const pilot=late(PILOTS.burn(S)),goal=J.stops[0];
  w.ships=w.ships.filter(s=>s.side!==1);
  const eyes=crew.map(()=>null),K=['launch','first','actual','alone','range'];
  const gaps=Object.fromEntries(K.map(k=>[k,Infinity]));
  let first=Infinity,actual=Infinity,range=Infinity;
  for(let t=0;t<12/DT&&dist(h,goal)>7;t++){
    for(let i=0;i<crew.length;i++){
      const q=crew[i];
      if(!eyes[i]&&dist(q,h)<70&&clearLine(w,q,h)){
        eyes[i]={t,delay:t+Math.ceil(q.aim.delay/DT)};
        first=Math.min(first,t);actual=Math.min(actual,eyes[i].delay);
      }
    }
    if(dist(h,goal)<58)range=Math.min(range,t);
    for(const [i,q] of crew.entries()){
      const clearance=dist(h,q)-h.d.radius-q.d.radius;
      const from=[0,first,actual,eyes[i]?.delay??Infinity,Math.max(actual,range)];
      for(const [j,k] of K.entries())gaps[k]=Math.min(gaps[k],clearance-radius(q,Math.max(0,t-from[j])));
    }
    pilot.act(w,h);step(w);
  }
  return {seed,t:w.t,seen:first*DT,relayed:actual*DT,rangeStart:range*DT,entered:+(dist(h,goal)<=7),...gaps};
}
const file='bound.csv',a=[];
for(let seed=431201;seed<=431264;seed++)a.push(bound(seed));
const keys=Object.keys(a[0]);
fs.writeFileSync(file,[keys.join(','),...a.map(r=>keys.map(k=>+r[k].toFixed(6)).join(','))].join('\n')+'\n',{flag:'wx'});
for(const k of keys.slice(5))console.log(k,a.filter(z=>z.entered&&z[k]>0).length,'of',a.filter(z=>z.entered).length);

