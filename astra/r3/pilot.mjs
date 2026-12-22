import {dash,DT,aimYaw,headingOf,lead,wrap,dist,rng,clamp} from '../../petri/core.mjs';
import {drive,visible} from './aim.mjs';
import {mouth} from './port.mjs';

const deg=Math.PI/180;
export function pilot(w,c){
  const h=w.hero,random=rng(w.seed*113+739);
  const interval=Math.round(c.interval/DT),delay=Math.round(c.delay/DT);
  const px=c.tap?c.R*c.sign*Math.SQRT1_2:c.diag?(c.sign>0?c.R:0):(c.aimX??c.R)*c.sign;
  const py=c.tap?-c.R*Math.SQRT1_2:c.diag?(c.sign>0?0:-c.R):0;
  const approach=headingOf(px-h.x,py-h.y),bearing=h.yaw;
  const orders=[];
  let route=0;
  let order={thrust:0,strafe:0,head:h.yaw,fire:false,job:'idle'},dashed=false;
  function issue(){
    const noise=random.gauss()*c.aim*deg;
    const goal=Math.round(c.leave/DT);
    const working=w.tick<goal;
    let head=0,fire=false,job='hunt';
    if(working){
      head=headingOf(px-h.x,py-h.y)+noise;
      fire=c.sign!==0&&Math.abs(wrap(h.yaw-head))<.26;job='nudge';
      drive(h,0,0);
      if(c.ram){
        if(c.ram==='line')head=approach+noise;
        h.cmd.strafe=0;h.cmd.thrust=1;
        if(!c.blast)fire=false;
      }
      if(c.dash==='body'){
        head=bearing+noise;fire=false;
        h.cmd.thrust=c.sign?1:0;h.cmd.strafe=c.sign;
      }
    }else{
      let target=null,D=Infinity,score=Infinity;
      for(const s of w.ships)if(s.side===1&&s.alive&&s!==w.cargo){
        const d=dist(h,s),value=d+(c.prefer&&(s.badge??s.law)!==c.prefer?100:0);
        if(value<score&&visible(w,h,s)){target=s;D=d;score=value;}
      }
      const trip=c.roam==='trip'&&w.t<(c.returnAt??54);
      if(target&&c.roam!=='gone'&&!trip){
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
      if(c.roam==='hold'||trip||c.roam==='trip'||w.t>=c.returnAt){
        vx=clamp(-h.x*1.2,-17,17);
        vy=clamp((-(trip?c.far??64:c.station??c.off)-h.y)*1.2,-17,17);
      }
      if(c.dodge&&w.drum.p.some(p=>visible(w,h,p))){
        const u=mouth(w),cos=nx*u.x+ny*u.y,side=u.x*ny-u.y*nx;
        if(cos>.5){
          const q=Math.sign(side)||1;
          const speed=clamp(40*(cos-.5),0,18);
          vx-=q*speed*ny;vy+=q*speed*nx;
        }
      }
      if(c.choose&&w.t>=c.returnAt){
        if(!route&&w.drum.p.some(p=>visible(w,h,p))){
          const u=mouth(w);
          route=u.y<-.5?(u.x>0?-1:1):2;
        }
        if(Math.abs(route)===1){
          vx=clamp((c.station*route-h.x)*1.2,-17,17);
          vy=clamp(-h.y*1.2,-17,17);
        }
      }
      drive(h,vx,vy);
    }
    const key=x=>c.keys?Math.round(x):x;
    orders.push({tick:w.tick+delay,thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe),head,fire,job});
  }
  return ()=>{
    if(w.tick%interval===0)issue();
    if(orders.length&&orders[0].tick<=w.tick)order=orders.shift();
    if(c.dash&&order.job==='nudge'&&!dashed&&c.sign!==0){
      const a=order.head,dx=-Math.sin(a),dy=Math.cos(a);
      if(c.dash==='body'){
        const nx=-Math.sin(h.yaw),ny=Math.cos(h.yaw);
        dash(w,h,nx*order.thrust+ny*order.strafe,ny*order.thrust-nx*order.strafe);
      }else if(c.dash==='keys')dash(w,h,Math.round(dx),Math.round(dy));
      else dash(w,h,dx,dy);
      dashed=true;
    }
    h.job=order.job;
    h.cmd.thrust=order.thrust;h.cmd.strafe=order.strafe;
    h.cmd.yaw=aimYaw(h,order.head);
    h.cmd.fire=order.fire;
  };
}

