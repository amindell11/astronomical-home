import {DT,aimYaw,headingOf,lead,wrap,dist,rng,clamp} from '../../petri/core.mjs';
import {drive,visible} from './aim.mjs';

const deg=Math.PI/180;
export function pilot(w,c){
  const h=w.hero,random=rng(w.seed*113+739);
  const interval=Math.round(c.interval/DT),delay=Math.round(c.delay/DT);
  const orders=[];
  let order={thrust:0,strafe:0,head:0,fire:false,job:'idle'};
  function issue(){
    const noise=random.gauss()*c.aim*deg;
    const goal=Math.round(c.leave/DT);
    const working=w.tick<goal;
    let head=0,fire=false,job='hunt';
    if(working){
      const x=(c.aimX??c.R)*c.sign;
      head=headingOf(x-h.x,-h.y)+noise;
      fire=c.sign!==0&&Math.abs(wrap(h.yaw-head))<.26;job='nudge';
      drive(h,0,0);
    }else{
      let target=null,D=Infinity;
      for(const s of w.ships)if(s.side===1&&s.alive&&s!==w.cargo&&dist(h,s)<D&&visible(w,h,s)){
        target=s;D=dist(h,s);
      }
      if(target&&c.roam!=='gone'){
        const t=lead(h,target,h.gun.speed);
        head=headingOf(t.x-h.x,t.y-h.y)+noise;
        fire=D<h.gun.range*.95&&Math.abs(wrap(head-h.yaw))<.24;
      }
      const r=Math.hypot(h.x,h.y)||1,nx=h.x/r,ny=h.y/r;
      const u=clamp((c.off-r)*1.2,-16,19),speed=c.orbit??5;
      let vx=nx*u-ny*speed,vy=ny*u+nx*speed;
      if(target&&c.roam==='duel'){
        const close=clamp(.9*(D-8),-6,15),out=clamp((c.off-r)*1.4,0,24);
        vx=(target.x-h.x)/D*close+nx*out;vy=(target.y-h.y)/D*close+ny*out;
      }
      drive(h,vx,vy);
    }
    const key=x=>c.keys?Math.round(x):x;
    orders.push({tick:w.tick+delay,thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe),head,fire,job});
  }
  return ()=>{
    if(w.tick%interval===0)issue();
    if(orders.length&&orders[0].tick<=w.tick)order=orders.shift();
    h.job=order.job;
    h.cmd.thrust=order.thrust;h.cmd.strafe=order.strafe;
    h.cmd.yaw=aimYaw(h,order.head);
    h.cmd.fire=order.fire;
  };
}

