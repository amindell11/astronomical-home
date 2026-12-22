import {clearLine,dist,clamp,aimYaw,nose,headingOf} from '../../petri/core.mjs';
import {throttle} from '../narrows.mjs';
import {accelHeading} from './agents.mjs';

export function bait(w,mode,m,cfg){
  const h=w.hero;
  h.cmd.fire=false;
  if(mode==='still'){h.cmd.thrust=h.cmd.strafe=h.cmd.yaw=0;return;}
  const c=w.cargo;
  if(clearLine(w,h,c))m.last={x:c.x,y:c.y,vx:c.vx,vy:c.vy};
  const b=m.last??{x:0,y:0,vx:0,vy:0};
  const offset=cfg.baitRange??21;
  let x=b.x,y=b.y;
  if(mode==='east')x+=offset;
  if(mode==='west')x-=offset;
  if(mode==='north')y+=offset;
  if(mode==='south')y-=offset;
  if(['screen','wrong','return','pair'].includes(mode)){
    if(!m.aim||w.tick%10===0) {
      let best=Infinity;
      const visible=w.ships.filter(s=>s.crew&&s.alive&&dist(s,h)<70&&clearLine(w,h,s));
      for(const s of visible)for(const other of visible){
        if(other.crew===s.crew)continue;
        const n=nose(s),L=dist(s,other),dx=(other.x-s.x)/L,dy=(other.y-s.y)/L;
        const aim=n.x*dx+n.y*dy;
        const reward=dist(h,other)+.4*L+(mode==='pair'?0:18*(1-aim));
        if(reward>=best)continue;
        best=reward;
        const r=mode==='wrong'?-dy:mode==='return'?-dx:dx;
        const q=mode==='wrong'?dx:mode==='return'?-dy:dy;
        m.aim={x:other.x+r*offset,y:other.y+q*offset};
      }
    }
    if(m.aim){x=m.aim.x;y=m.aim.y;}
  }
  const dx=x-h.x,dy=y-h.y,scale=Math.min(2,24/Math.max(1e-6,Math.hypot(dx,dy)));
  const vx=b.vx+dx*scale,vy=b.vy+dy*scale;
  h.cmd.yaw=aimYaw(h,accelHeading(h,vx,vy));throttle(h,vx,vy);
}

