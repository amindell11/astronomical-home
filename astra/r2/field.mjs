import { dist, clearLine, clamp, DT } from '../../petri/core.mjs';
import {addImpulse} from './pulse.mjs';

export function repel(w,crew,cfg){
  const b=w.cargo;
  const forces=[];
  for(const s of crew){
    if(s.crew!=='veil'&&!s.magnetic)continue;
    const r=dist(s,b),gap=cfg.field-r;
    if(gap<=0||!clearLine(w,s,b))continue;
    const x=(s.x-b.x)/r,y=(s.y-b.y)/r;
    const speed=(s.vx-b.vx)*x+(s.vy-b.vy)*y;
    const force=clamp((cfg.stiff??5000)*gap-(cfg.damping??1800)*speed,0,cfg.maxForce??14000);
    if(force>0)forces.push({s,x,y,force});
  }
  for(const {s,x,y,force} of forces){
    const a=x*force*DT,d=y*force*DT;
    addImpulse(s,a,d);addImpulse(b,-a,-d);
    const m=w.metrics.veil;
    m.fieldX-=a;m.fieldY-=d;m.active++;
  }
  w.emitters=forces;
}

