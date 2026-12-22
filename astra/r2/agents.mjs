import {DT,clamp,dist,lead,aimYaw,headingOf,clearLine,wrap,gunner,nose,tether} from '../../petri/core.mjs';
import {trimSample} from '../sight.mjs';
import {course} from '../dipole.mjs';
import {throttle} from '../narrows.mjs';

export function accelHeading(s,vx,vy){
  return headingOf((vx-s.vx)*3+s.d.linearDrag*s.vx,(vy-s.vy)*3+s.d.linearDrag*s.vy);
}
export function goalVector(b,goal,t=0){
  const x=goal.x-b.x-b.vx*t,y=goal.y-b.y-b.vy*t;
  const l=Math.hypot(x,y)||1;
  return {x:x/l,y:y/l,l};
}

export function attach(w,s,cfg){
  const r=tether(w,s,w.cargo,{min:cfg.ropeLength,reel:3.5,snap:cfg.snap,seconds:cfg.life,...(cfg.noPull?{stiffness:0,damping:0}:{})});
  s.line=r;
  w.metrics[s.crew].ties++;
}

function glide(s,b,goal,cfg,m){
  const g=goalVector(b,goal,cfg.shotLead);
  const t=cfg.look??0,dx=b.x-s.x+(b.vx-s.vx)*t,dy=b.y-s.y+(b.vy-s.vy)*t;
  const length=Math.max(.01,Math.hypot(dx,dy)),nx=dx/length,ny=dy/length;
  const a=(cfg.skew??0)*Math.PI/180*Math.sign(nx*g.y-ny*g.x);
  const u=Math.cos(a)*g.x+Math.sin(a)*g.y,v=Math.cos(a)*g.y-Math.sin(a)*g.x;
  const c=nx*u+ny*v;
  const w=c+Math.log(length/cfg.stand);
  return {vx:b.vx+cfg.glide*(nx*w-u),vy:b.vy+cfg.glide*(ny*w-v),c};
}

function positiveShot(s,b,goal,cfg) {
  const n=nose(s),v=s.gun.speed,dx=n.x*v+s.vx,dy=n.y*v+s.vy;
  const speed=Math.hypot(dx,dy)||1;
  const B=cfg.coast??(1/b.d.linearDrag),d=goalVector(b,goal,B);
  const gain=(dx*d.x+dy*d.y)/speed;
  return gain*d.l>cfg.kick*(cfg.fixed??s.gun.dmg)*B/(2*b.d.mass);
}
export function aimAtLoad(w,s,b,goal,cfg) {
  const p=lead(s,b,s.gun.speed),x=p.x-s.x,y=p.y-s.y;
  const sigma=s.aim;
  const visible=dist(s,b)<70&&clearLine(w,s,b);
  s.holdSight=visible?(s.holdSight??0)+DT:0;
  const noise=(sigma.start+(sigma.wander-sigma.start)*Math.min(1,s.holdSight/sigma.tighten))*sigma.loose*Math.PI/180;
  const a=headingOf(x,y)+sigma.wx*noise;
  s.cmd.yaw=aimYaw(s,a);
  s.cmd.fire=visible&&dist(s,b)<s.gun.range*.95&&Math.abs(wrap(a-s.yaw))<Math.max(.055,Math.atan(1.6/dist(s,b)))&&positiveShot(s,b,goal,cfg);
}

export function minds(cfg){
  const mem=new Map();
  return {mem,act(w,crew){
    const c=w.cargo;
    c.cmd={thrust:0,strafe:0,yaw:0,fire:false};
    c.seen.length=0;
    for(const s of crew){
      trimSample(w,s);
      const view=cfg.friendlyOnly?{...w,ships:w.ships.filter(o=>!o.crew||o.crew===s.crew)}:w;
      gunner(view,s,{hold:cfg.dry});
      let m=mem.get(s.id);
      if(!m)mem.set(s.id,m={});
      if(dist(c,s)<70&&(!m.fix||(s.id+w.tick)%5===0))m.fix={x:c.x,y:c.y,vx:c.vx,vy:c.vy,t:w.t,d:c.d};
      if(!m.fix){s.cmd.thrust=s.cmd.strafe=0;continue;}
      const b={...m.fix},age=Math.min(w.t-b.t,.6);
      b.x+=age*b.vx;b.y+=age*b.vy;
      const goal=w.goals[s.crew];
      const r=dist(s,b)||1e-9,nx=(b.x-s.x)/r,ny=(b.y-s.y)/r;
      let vx=b.vx,vy=b.vy;
      if(s.crew==='bastion'){
        const q=course(s,b,goal,cfg.pushMode??'bounded');
        vx+=q.vx*cfg.push;vy+=q.vy*cfg.push;
      }
      if(s.crew==='shoal'){
        const live=w.tethers.includes(s.line);
        if(!live&&dist(c,s)<cfg.latch&&clearLine(w,s,c))attach(w,s,cfg);
        const link=w.tethers.includes(s.line);
        const g=goalVector(b,goal,cfg.pullLead);
        const L=link?s.line.len+cfg.stretch:0;
        const dx=L*g.x+b.x-s.x,dy=L*g.y+b.y-s.y;
        const v=Math.min(cfg.pullGain,cfg.pull/Math.max(1e-8,Math.hypot(dx,dy)));
        vx+=v*dx;vy+=v*dy;
      }
      if(s.crew==='veil'&&cfg.field){
        const g=goalVector(b,goal,cfg.pullLead);
        if(cfg.radial){
          const q=course(s,b,goal,'bounded');
          vx+=q.vx*cfg.push;vy+=q.vy*cfg.push;
        }else{
          const L=cfg.field-cfg.stretch;
          const dx=b.x-s.x-L*g.x,dy=b.y-s.y-L*g.y;
          const v=Math.min(cfg.pullGain,cfg.pull/Math.max(1e-8,Math.hypot(dx,dy)));
          vx+=v*dx;vy+=v*dy;
        }
        s.cmd.yaw=aimYaw(s,accelHeading(s,vx,vy));
      }else if(s.crew==='veil'){
        const q=glide(s,b,goal,cfg,m);
        vx=q.vx;vy=q.vy;
        aimAtLoad(w,s,b,goal,cfg);
        if(cfg.free&&q.c<0){s.cmd.yaw=aimYaw(s,accelHeading(s,vx,vy));s.cmd.fire=false;}
      } else s.cmd.yaw=aimYaw(s,accelHeading(s,vx,vy));
      if(cfg.dry || (s.crew==='veil'&&cfg.ghostOff))s.cmd.fire=false;
      throttle(s,vx,vy);
      m.desired={vx,vy};
    }
  }};
}

