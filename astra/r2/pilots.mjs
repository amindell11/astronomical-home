import {dist,clamp,lead,headingOf,aimYaw,wrap,clearLine,foes,nose,dash,rng} from '../../petri/core.mjs';
import {BOTS} from '../../petri/bots/index.mjs';
import {retrieve} from '../reclaim.mjs';
import {longKite} from '../range.mjs';
import {throttle} from '../narrows.mjs';
import {course} from '../dipole.mjs';
import {goalVector,accelHeading} from './agents.mjs';

function aim(w,h,p,m,fire) {
  const l=lead(h,p,h.gun.speed),head=headingOf(l.x-h.x,l.y-h.y)+m.error;
  h.cmd.yaw=aimYaw(h,head);
  h.cmd.fire=!!(fire&&dist(h,p)<.94*h.gun.range&&Math.abs(wrap(head-h.yaw))<.06&&
      clearLine(w,h,p)&&h.gun.heatNow<85);
}
export function player(cfg) {
  const mode=cfg.bot;
  const m={rand:rng(cfg.seed*773+2),error:0},bot=['long','finish49','hunt49'].includes(mode)?longKite():BOTS[mode]?.();
  return w=>{
    const h=w.hero,c=w.cargo;
    h.cmd.fire=false;
    if(mode==='watch'){h.cmd.yaw=h.cmd.thrust=h.cmd.strafe=0;return;}
    if(bot){
      if(mode==='long'||!['finish49','hunt49'].includes(mode)){bot.act(w,h);return;}
      const active=foes(w).filter(o=>o!==c);
      if(active.length){
        bot.act(mode==='hunt49'?{...w,ships:w.ships.filter(o=>o!==c)}:w,h);
        return;
      }
      retrieve(w,'shove',m,{...cfg,closeFirst:8});return;
    }
    if(w.tick%5===0)m.error=.018*m.rand.gauss();
    const seen=clearLine(w,h,c);
    if(seen)m.track={x:c.x,y:c.y,vx:c.vx,vy:c.vy,t:w.t};
    const b={...(m.track??{x:0,y:0,vx:0,vy:0,t:0})},t=Math.min(.6,w.t-b.t);
    b.x+=b.vx*t;b.y+=b.vy*t;
    const g=goalVector(b,w.recovery);
    if(mode==='snipe'||mode==='wild') {
      const d=dist(h,b)||1;
      if(mode==='snipe')throttle(h,clamp((d-30)*1.4,-9,14)*(b.x-h.x)/d,clamp((d-30)*1.4,-9,14)*(b.y-h.y)/d);
      aim(w,h,b,m,seen);return;
    }
    if(['blue','shove','brush','bump'].includes(mode)) {
      retrieve(w,mode==='blue'?'shove':mode,m,cfg);
      return;
    }
    if(['cut','tail','first','kill','nearest','striker','repeat','ramcrew'].includes(mode)){
      const crew=foes(w).filter(s=>s!==c&&clearLine(w,h,s));
      if(m.mark&&!m.mark.alive&&['kill','repeat'].includes(mode))m.mark=null;
      if(crew.length&&!m.mark){
        const score=a=>mode==='nearest'||mode==='kill'?dist(a,b):mode==='first'||mode==='repeat'?dist(a,h):mode==='striker'?-Math.hypot(a.vx-b.vx,a.vy-b.vy):((a.x-b.x)*g.x+(a.y-b.y)*g.y)*(mode==='tail'?1:-1);
        m.mark=crew.sort((a,b)=>score(a)-score(b))[0];
      }
      if(m.mark?.alive&&crew.includes(m.mark)){
        const a=m.mark;
        aim(w,h,a,m,true);
        const pace=mode==='ramcrew'?24:8;
        throttle(h,clamp(a.x-h.x,-pace,pace),clamp(a.y-h.y,-pace,pace));
        return;
      }
    }
    const q=course(h,b,w.recovery,mode==='mirror'?'bounded':'dipole');
    const n=nose(h),ux=h.vx+n.x*h.gun.speed,uy=h.vy+n.y*h.gun.speed;
    const B=cfg.coast??(1/c.d.linearDrag),desired=goalVector(b,w.recovery,B);
    const gain=(ux*desired.x+uy*desired.y)/(Math.hypot(ux,uy)||1);
    const helpful=gain*desired.l>cfg.kick*(cfg.fixed??h.gun.dmg)*B/(2*c.d.mass);
    if(['shoot','bank','stand','kiss','lean','wide'].includes(mode)) {
      const L=({stand:39,bank:9,kiss:4.5,lean:13,wide:28})[mode]??20;
      const x=b.x-g.x*L-h.x,y=b.y-g.y*L-h.y;
      const scale=Math.min(2,24/Math.max(1e-6,Math.hypot(x,y)));
      throttle(h,b.vx+x*scale,b.vy+y*scale);
    }else{
      const charge=mode==='burst'||mode==='drive'?25:12;
      throttle(h,b.vx+q.vx*charge,b.vy+q.vy*charge);
    }
    if(mode==='drive')h.cmd.yaw=aimYaw(h,accelHeading(h,b.vx+q.vx*25,b.vy+q.vy*25));
    else aim(w,h,b,m,seen&&helpful);
  };
}

