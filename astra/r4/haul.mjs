import {DT,aimYaw,headingOf,lead,dist,clamp,rng,wrap} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {live,seeing} from './yard.mjs';
import {press} from './trawl.mjs';

const rad=Math.PI/180;
export function haul(w,c){
  const h=w.hero,p=w.boat,u=w.trawl;
  h.yaw=headingOf(p.x-h.x,p.y-h.y);
  const R=rng(w.seed*4477+17),scatter=rng(w.seed*733+781);
  const start=c.wind??1.05,duration=c.burn+(2*scatter()-1)*(c.jitter??0);
  const lag=Math.round(c.delay/DT),period=Math.round(c.input/DT),orders=[];
  let command={head:h.yaw,thrust:0,strafe:0},requested=false;
  function issue(k){
    const t=k*DT,noise=c.error*rad*R.gauss(),a=Math.cos(noise),b=Math.sin(noise);
    const hookNow=k===0,fire=u.cable&&!requested&&(t>=c.throwAt||p.x>=c.throwX);
    if(fire)requested=true;
    let head=c.crab?Math.PI:-Math.PI/2,thrust=0,strafe=0,cursor=null;
    if(hookNow||fire){
      let x=p.x,y=p.y;
      if(fire){
        x=c.toX??15;y=c.toY??0;
        if(c.aimBoat){
          const q=live(w).sort((a,b)=>b.x-a.x)[0];
          if(q){x=q.x;y=q.y;}
        }
        if(c.through){
          x=p.x+29*Math.cos(c.through*rad);y=p.y+29*Math.sin(c.through*rad);
        }
      }
      const dx=x-h.x,dy=y-h.y;
      cursor={x:h.x+a*dx-b*dy,y:h.y+b*dx+a*dy};
      head=headingOf(dx,dy);
    }
    if(t>=start&&t<start+duration-1e-6){thrust=c.crab?0:1;strafe=c.crab?-1:0;}
    let shoot=false;
    if(u.release!==undefined||u.failed){
      head=-Math.PI/2;
      drive(h,clamp(55-h.x,-13,19),clamp(c.heroY-h.y,-13,13));
      if(c.combat&&t>=8&&t<98){
        const q=live(w).filter(o=>seeing(w,h,o)).sort((a,b)=>dist(a,h)-dist(b,h))[0];
        if(q){
          const point=lead(h,q,h.gun.speed),D=dist(h,q);
          head=headingOf(point.x-h.x,point.y-h.y);
          shoot=D<56&&Math.abs(wrap(head-h.yaw))<.25;
          const a=clamp(1.4*(D-c.combat),-16,19)/D;
          drive(h,(q.x-h.x)*a,(q.y-h.y)*a);
        }else drive(h,clamp(-h.x,-15,15),clamp(-h.y,-15,15));
      }
      thrust=Math.round(h.cmd.thrust);strafe=Math.round(h.cmd.strafe);
    }
    if(c.pilotTow&&t>=.5){
      head=c.north?0:Math.PI;
      drive(h,clamp((c.x-h.x)*1.1,-12,18),clamp((c.heroY-h.y)*1.1,-12,12));
      thrust=Math.round(h.cmd.thrust);strafe=Math.round(h.cmd.strafe);
    }
    orders.push({tick:k+lag,head:head+noise,thrust,strafe,cursor,shoot});
  }
  return k=>{
    h.cloaked=k<0;
    if(k<0){h.cmd={yaw:0,thrust:0,strafe:0,fire:false};return;}
    if(k%period===0)issue(k);
    if(orders.length&&orders[0].tick<=k){
      command=orders.shift();
      if(command.cursor)press(w,command.cursor);
    }
    h.cmd={thrust:command.thrust,strafe:command.strafe,yaw:aimYaw(h,command.head),fire:!!command.shoot};
  };
}

