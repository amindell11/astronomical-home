import {rng,foes,tether,aimYaw,dist,dash,clearLine,headingOf,clamp,lead,wrap} from '../petri/core.mjs';
import {course} from './dipole.mjs';
import {throttle} from './narrows.mjs';

function drive(h,vx,vy) {
  h.desiredYaw=headingOf(3*(vx-h.vx)+h.vx*h.d.linearDrag,3*(vy-h.vy)+h.vy*h.d.linearDrag);
  h.cmd.yaw=aimYaw(h,h.desiredYaw);
  throttle(h,vx,vy);
}
function screen(h,b,s) {
  const p=lead(h,s,h.gun.speed),a=headingOf(p.x-h.x,p.y-h.y);
  const x=b.x-h.x,y=b.y-h.y,L=-x*Math.sin(a)+y*Math.cos(a);
  return L>0&&L<dist(h,s)&&Math.abs(x*Math.cos(a)+y*Math.sin(a))<b.d.radius+.5;
}
export function retrieve(w,bot,state,cfg={}) {
  const h=w.hero,b=w.cargo,goal=w.recovery;
  h.cmd.fire=false;
  if(clearLine(w,h,b))state.info={x:b.x,y:b.y,vx:b.vx,vy:b.vy,t:w.t,d:b.d};
  const seen=state.info??{x:0,y:0,vx:0,vy:0,t:0,d:b.d};
  const age=Math.min(.6,w.t-seen.t);
  const p={...seen,x:seen.x+age*seen.vx,y:seen.y+age*seen.vy};
  if(cfg.closeFirst&&!state.near){
    const d=dist(p,h);
    if(d>cfg.closeFirst){
      drive(h,p.vx+25*(p.x-h.x)/d,p.vy+25*(p.y-h.y)/d);
      h.desiredYaw=headingOf(p.x-h.x,p.y-h.y);
      h.cmd.yaw=aimYaw(h,h.desiredYaw);
      return;
    }
    state.near=true;
  }
  if(cfg.overtake&&!state.passed){
    const ax=p.x-goal.x,ay=p.y-goal.y,L=Math.hypot(ax,ay)||1,dx=ax/L,dy=ay/L;
    const along=(h.x-p.x)*dx+(h.y-p.y)*dy;
    state.side??=Math.sign(dx*(h.y-p.y)-dy*(h.x-p.x))||1;
    if(along<cfg.overtake){
      const tx=p.x+dx*(cfg.overtake+15)-state.side*dy*7-h.x;
      const ty=p.y+dy*(cfg.overtake+15)+state.side*dx*7-h.y;
      const r=Math.hypot(tx,ty)||1;
      drive(h,25*tx/r,25*ty/r);
      if(cfg.launch===true&&w.tick===0)dash(w,h,tx,ty);
      if(cfg.launch==='keys' && w.tick===(cfg.delay??0)){
        const nose=h.yaw+Math.PI/2,step=Math.PI/4;
        const angle=nose+step*Math.round((Math.atan2(ty,tx)-nose)/step);
        dash(w,h,Math.cos(angle),Math.sin(angle));
      }
      return;
    }
    state.passed=true;
  }
  const pull=bot==='grapple'||bot==='hybrid';
  const G=dist(h,goal)||1;
  if(pull) {
    if(!state.rope && dist(h,b)<h.d.radius+b.d.radius+.2) state.rope=tether(w,h,b,{min:2.8,snap:10,seconds:6.5});
    if(state.rope && !w.tethers.includes(state.rope))state.rope=null;
    if(state.rope){
      drive(h,23*(goal.x-h.x)/G,23*(goal.y-h.y)/G);
      if(h.dash<=0 && G>26)dash(w,h,goal.x-h.x,goal.y-h.y);
      return;
    }
  }
  if(bot==='hybrid' && w.t<3.2){
    const target=foes(w).filter(s=>s!==b&&clearLine(w,h,s)&&!screen(h,p,s)).sort((a,b)=>dist(a,p)-dist(b,p))[0];
    if(target){
      const u=lead(h,target,h.gun.speed),a=headingOf(u.x-h.x,u.y-h.y);
      h.cmd.yaw=aimYaw(h,a);
      h.cmd.fire=Math.abs(wrap(a-h.yaw))<.05&&dist(h,target)<52;
      throttle(h,clamp(p.x-h.x,-15,15),clamp(p.y-h.y,-15,15));return;
    }
  }
  if(bot==='flank') {
    const R=h.d.radius+p.d.radius;
    const dx=p.x-goal.x,dy=p.y-goal.y,L=Math.hypot(dx,dy)||1;
    const x=dx/L,y=dy/L,al=(h.x-p.x)*x+(h.y-p.y)*y;
    const side=(h.y-p.y)*x-(h.x-p.x)*y;
    if(al<R*.45){
      const a=Math.sign(side)||1;
      drive(h,p.vx+4*(p.x+1.7*R*x-1.35*R*a*y-h.x),p.vy+4*(p.y+1.7*R*y+1.35*R*a*x-h.y));
    } else {
      drive(h,p.vx+5*(p.x-h.x)+7*side*y,p.vy+5*(p.y-h.y)-7*side*x);
    }
    return;
  }
  const method=pull?'blind':bot==='nudge'?'offset':'dipole';
  const preview=cfg.preview??0;
  const carrier={x:p.x+p.vx*preview,y:p.y+p.vy*preview,d:p.d};
  const pilot={x:h.x+h.vx*preview,y:h.y+h.vy*preview,d:h.d};
  const direction=course(pilot,carrier,goal,method);
  const speed=cfg.pace??(bot==='brush'?12:25);
  drive(h,p.vx+speed*direction.vx,p.vy+speed*direction.vy);
  if(cfg.cursor){
    h.desiredYaw=cfg.cursor==='hull'?headingOf(p.x-h.x,p.y-h.y):headingOf(goal.x-p.x,goal.y-p.y);
    h.cmd.yaw=aimYaw(h,h.desiredYaw);
    const gain=cfg.gain??3;
    const ax=(p.vx+speed*direction.vx-h.vx)*gain+h.vx*h.d.linearDrag;
    const ay=(p.vy+speed*direction.vy-h.vy)*gain+h.vy*h.d.linearDrag;
    const s=Math.sin(h.yaw),c=Math.cos(h.yaw),f=(-s*ax+c*ay)*h.d.mass;
    h.cmd.thrust=clamp(f/(f<0?h.d.rev:h.d.fwd),-1,1);
    h.cmd.strafe=clamp((c*ax+s*ay)*h.d.mass/h.d.minStrafe,-1,1);
  }
  if(bot==='bump'&&direction.c>.92&&direction.range<10&&direction.range>5&&h.dash<=0)
    dash(w,h,direction.vx,direction.vy);
}

