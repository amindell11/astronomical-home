import fs from 'node:fs';
import {wall} from './wall.mjs';
import {plan,settle} from './sector.mjs';
import {step,DT,clamp} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {rays} from '../r4/rays.mjs';

const base=438201,count=32;
function crossed(s,b){
  const dx=-b.vx*DT,dy=-b.vy*DT,x=b.x-s.x,y=b.y-s.y;
  const t=clamp(-(x*dx+y*dy)/(dx*dx+dy*dy),0,1);
  return Math.hypot(x+t*dx,y+t*dy)<s.d.radius;
}
function run(seed){
  const A=wall(seed),w=A.w,tracked=new Map();
  const z={seed,active:0,target:0,seeing:0,received:0,pressure:0,returnFire:0,working:0,
    decisions:0,gunDecisions:0,exposed:0,bShots:0,sShots:0,hits:0,selected:0,seen:0,onDeck:0,wouldFire:0,
    fatal:0,correct:0,inSight:0,detected:0,capable:0,physicallyPresent:0,first:null,last:null,closeAtDeath:0,chosenAtDeath:0};
  for(let k=0;k<3000&&A.B.some(o=>o.alive);k++){
    plan(A);
    const live=A.B.filter(s=>s.alive),who=A.seen[0];
    const snapshot={target:who?.id,poses:{}};
    for(const s of live){
      const fresh=s.known&&w.t-s.known.t<3;
      const risk=s.threat>.02,eligible=s.threat>=settings.fireRisk&&!s.mark?.body;
      z.active+=DT;
      if(who?.alive)z.target+=DT;
      if(s.seesFoe)z.seeing+=DT;
      if(fresh)z.received+=DT;
      if(risk)z.pressure+=DT;
      if(eligible)z.returnFire+=DT;
      if(s.mark?.body)z.working+=DT;
      if((w.tick+s.id*2)%settings.step===0){
        z.decisions++;
        const h=s.known??w.briefing,age=w.t-h.t,dt=Math.min(age,1.5);
        const sample={x:h.x+h.vx*dt,y:h.y+h.vy*dt,yaw:h.yaw,yawRate:h.yawRate,age};
        const r=rays({...w,hatches:A.deck},settings,sample);
        if(Math.abs(r.threat-s.threat)>1e-9)throw Error('Sighting differed');
        if(r.lines.some(l=>l.source==='gun'))z.gunDecisions++;
        if(r.threat>=settings.fireRisk)z.exposed++;
      }
      snapshot.poses[s.id]={saw:s.seesFoe,risk,eligible,home:Math.hypot(s.x-clamp(s.x,-6,6),s.y)<=8};
    }
    step(w);settle(A);
    for(const b of A.prior.flight)if(b.by.side===3&&b.id>=A.prior.seq)tracked.set(b.id,snapshot);
    for(let j=A.prior.n;j<w.events.length;j++){
      const e=w.events[j],q=w.ships[e.id],a=w.ships[e.by];
      if(e.e!=='hit'||q.side!==1||a?.side!==3||e.dmg!==a.gun.dmg)continue;
      const candidates=A.prior.flight.filter(b=>b.by===a&&b.left>0&&!w.shots.includes(b)&&crossed(q,b));
      if(candidates.length!==1)throw Error('Ambiguous projectile '+seed+' '+candidates.length);
      const sent=tracked.get(candidates[0].id),view=sent.poses[q.id],same=sent.target===a.id;
      z.hits++;z.selected+=+same;z.seen+=+(same&&view.saw);z.onDeck+=+view.risk;z.wouldFire+=+view.eligible;
      if(w.events[j+1]?.e==='kill'){
        z.first??=w.t;z.last=w.t;
        z.fatal++;z.correct+=+same;z.inSight+=+(same&&view.saw);
        z.detected+=+view.risk;z.capable+=+view.eligible;z.physicallyPresent+=+view.home;
        z.closeAtDeath+=+(Math.hypot(q.x-clamp(q.x,-6,6),q.y)<=8);
        z.chosenAtDeath+=+(who===a);
      }
    }
  }
  z.bShots=A.stats.bShots;z.sShots=A.stats.sShots;
  return z;
}
const src=fs.readFileSync('causes.csv','utf8').trim().split(/\r?\n/);
const file=fs.openSync((process.argv[2]??'sightlines')+'.csv','wx');
for(let i=0;i<count;i++){
  const z=run(base+i);
  if(!i)fs.writeSync(file,Object.keys(z).join(',')+'\n');
  const line=src.find(r=>r.startsWith('live,'+z.seed+',')).split(',');
  if(z.fatal!==+line[4])throw Error('Different death count');
  fs.writeSync(file,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');
}
fs.closeSync(file);
console.log('Every lethal projectile matches causes.csv. Each replan reproduced the measured threat.');
