import {DT,dash,step,wrap,rng,headingOf,aimYaw,clamp,dist,nose} from '../../petri/core.mjs';
import {carrier,mouth} from './port.mjs';
import {defaults,world,beforeStep,afterStep} from './world.mjs';
import {drive,visible} from './aim.mjs';
import {frame} from './test.mjs';

export const ordinary={...defaults,...carrier,approach:31,spread:6,jitter:180,bearingError:12,drift:8,outer:19,trigger:21,
  tolerance:22,watch:15,tries:3,seek:true,after:60};
const rad=Math.PI/180;
function controls(w,c,z){
  const h=w.hero,random=rng(w.seed*431+373);
  const orders=[],period=Math.round(c.interval/DT),lag=Math.round(c.delay/DT);
  let active={head:h.yaw,thrust:0,strafe:0},last=-60,known=0;
  function issue(){
    const t=w.t,d=w.drum,L=Math.hypot(h.x,h.y)||1,ex=h.x/L,ey=h.y/L;
    const bearing=Math.atan2(h.y,h.x),face=headingOf(-h.x,-h.y);
    const see=d.p.some(p=>visible(w,h,p));
    if(see){
      const u=mouth(w);known=Math.atan2(u.y,u.x);
      if(z.half<0&&c.sign*known>=Math.PI/4)z.half=t;
    }
    if(z.stop<0&&(z.half>=0||t>=c.watch-1e-6||(c.retire&&z.tries>0&&t>=z.try0+c.retire-1e-6)))z.stop=t;
    let head=face,boost=false;
    if(z.stop<0){
      const err=wrap(4*(bearing-known))/4;
      const a=bearing-(c.seek?err:0);
      const x=c.outer*Math.cos(a)-h.x,y=c.outer*Math.sin(a)-h.y;
      const f=Math.min(1.3,15/(Math.hypot(x,y)||1));
      drive(h,x*f,y*f);
      const aligned=!c.seek||Math.abs(err)<c.tolerance*rad;
      if(see&&L<c.trigger&&aligned&&Math.abs(wrap(h.yaw-face))<.45&&
        h.dash<=0&&t-last>(c.noBoost?5:1)&&z.tries<c.tries){
        last=t;boost=true;
      }
      if(t-last<c.leave-1e-6){h.cmd.thrust=1;h.cmd.strafe=c.sign;}
    }else{
      head=headingOf(h.x,h.y);
      const u=clamp((60-L)*1.3,-12,18);
      drive(h,u*ex-5*ey,u*ey+5*ex);
    }
    const key=x=>c.keys?Math.round(x):x;
    orders.push({tick:w.tick+lag,head:head+random.gauss()*c.aim*rad,boost,
      thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe)});
  }
  return ()=>{
    if(w.tick%period===0)issue();
    if(orders.length&&orders[0].tick<=w.tick){
      active=orders.shift();
      if(active.boost){
        const v=nose(h),n=z.tries++;
        const d=dist(h,w.pin),u=mouth(w);
        z['try'+n]=w.t;z['range'+n]=d;
        z['angle'+n]=wrap(4*(Math.atan2(h.y,h.x)-Math.atan2(u.y,u.x)))/(4*rad);
        z['error'+n]=wrap(h.yaw-headingOf(-h.x,-h.y))/rad;
        if(!c.noBoost)dash(w,h,v.x+v.y*c.sign,v.y-v.x*c.sign);
      }
    }
    h.cmd.thrust=active.thrust;h.cmd.strafe=active.strafe;
    h.cmd.yaw=aimYaw(h,active.head);h.cmd.fire=false;h.job='approach';
  };
}
export function repeat(seed,options={},save=0){
  const c={...ordinary,...options},w=world(seed,c),h=w.hero,r=rng(seed*7321+791);
  const speed=c.drift*Math.sqrt(r()),bearing=2*Math.PI*r();
  h.vx=Math.cos(bearing)*speed;h.vy=Math.sin(bearing)*speed;
  if(c.anyHeading)h.yaw=2*Math.PI*r();
  const z={seed,sign:c.sign,initial:dist(h,w.pin),offset:wrap(4*Math.atan2(h.y,h.x))/(4*rad),
    initialSpeed:speed,stop:-1,half:-1,tries:0,firstHit:-1,firstTurn:0,peak:0,at15:null};
  for(let i=0;i<3;i++)for(const k of ['try','range','angle','error'])z[k+i]=null;
  const act=controls(w,c,z),frames=[];
  if(save){w.effects=true;frames.push(frame(w));}
  let last=0,cut=Infinity;
  while(h.alive&&w.tick<cut){
    act();
    if(z.stop>=0&&cut===Infinity)cut=Math.round((z.stop+c.delay+c.after)/DT);
    const pre=beforeStep(w,c);step(w);afterStep(w,pre,c);
    if(w.log.heroBumps>last){
      if(!last){z.firstHit=w.t;z.firstTurn=c.sign*w.log.heroBump;}
      last=w.log.heroBumps;
    }
    const u=mouth(w),pos=c.sign*Math.atan2(u.y,u.x);
    if(w.t<=c.watch+.001){z.peak=Math.max(z.peak,pos);z.at15=pos;}
    if(save&&w.tick%save===0)frames.push(frame(w));
  }
  const u=mouth(w);
  Object.assign(z,{t:w.t,alive:+h.alive,damage:h.taken,success:+(h.alive&&c.sign*u.y>Math.SQRT1_2),
    reached:+(z.half>=0),wrong:+(h.alive&&c.sign*u.y< -Math.SQRT1_2),position:u.y*c.sign,
    y:u.y*c.R,turn:w.drum.a-c.angle,heroBumps:w.log.heroBumps,heroBump:c.sign*w.log.heroBump,
    corrected:w.log.returned,cohorts:w.log.deadSquads,startAngle:c.angle});
  if(save)return {seed,c,row:z,frames,events:w.events.filter(e=>e.e==='rim'||e.e==='kill'||e.e==='sortie')};
  return z;
}

