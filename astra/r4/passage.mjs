import {DT,step,aimYaw,nose,dist,headingOf,dash,rng,lead,wrap,clamp} from '../../petri/core.mjs';
import {create,live,prepare,finish,blockers,seeing,defaults} from './yard.mjs';
import {drive} from '../r3/aim.mjs';
import {make} from './shield.mjs';
import {light} from './rays.mjs';
import {sample} from './run.mjs';

const rad=Math.PI/180;
export function pilot(w,c){
  const h=w.hero,b=w.boat,R=rng(w.seed*4477+17);
  const lag=Math.round(c.delay/DT),period=Math.round(c.input/DT),orders=[];
  let current={head:h.yaw,thrust:0,strafe:0,fire:false},queued=false;
  function order(k){
    const t=k*DT,m=c.bot;
    const free=b.loose;
    let aim=-Math.PI/2,fire=false,boost=false;
    const release=m==='drop'||m==='throw'||m==='coast';
    const tx=free?55:release?(c.at??7):c.x+(c.stop??0);
    let vx=clamp((tx-h.x)*(c.gain??1.1),-14,c.pace??18),vy=clamp((c.heroY-h.y)*1.1,-12,12);
    if(c.crab||m==='crab')aim=Math.PI;
    if(m==='nose')aim=headingOf(-h.x,-h.y);
    if(m==='shoot'||m==='clear'){
      const q=live(w).filter(o=>seeing(w,h,o)).sort((a,b)=>dist(a,h)-dist(b,h))[0];
      if(q){
        const u=lead(h,q,h.gun.speed);
        aim=headingOf(u.x-h.x,u.y-h.y);
        fire=Math.abs(wrap(h.yaw-aim))<.26&&dist(q,h)<55;
      }
      if(m==='clear'&&t<(c.shootFor??15))vx=vy=0;
    }
    if(!queued&&release){
      const ready=m==='coast'?t>=(c.let??4):m==='drop'?(Math.abs(h.x-tx)<2&&Math.hypot(b.vx,b.vy)<(c.releaseSpeed??3)):b.x>=(c.releaseX??0);
      if(ready||t>=(c.forced??9)){boost=true;queued=true;}
    }
    if(free){aim=-Math.PI/2;fire=false;}
    drive(h,vx,vy);
    if((m==='coast'||m==='pulse')&&!free){
      const burn=t<(c.burn??1)-1e-6;
      h.cmd.thrust=burn&&!c.crab?1:0;
      h.cmd.strafe=burn&&c.crab?-1:0;
    }
    const key=v=>c.keys===false?v:Math.round(v);
    orders.push({at:k+lag,head:aim+c.error*rad*R.gauss(),thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe),fire,boost});
  }
  return k=>{
    h.cloaked=k<0;
    if(k<0){h.cmd.yaw=0;h.cmd.thrust=0;h.cmd.strafe=0;h.cmd.fire=false;return;}
    if(k%period===0)order(k);
    if(orders.length&&orders[0].at<=k){
      current=orders.shift();
      if(current.boost){
        const n=nose(h);
        if(c.crab)dash(w,h,-n.y,n.x);
        else dash(w,h,n.x,n.y);
      }
    }
    h.cmd.thrust=current.thrust;h.cmd.strafe=current.strafe;
    h.cmd.yaw=aimYaw(h,current.head);h.cmd.fire=current.fire;
  };
}
export function passage(seed,options={},save=0){
  const c={...defaults,release:true,podR:1.2,after:26,...options};
  const w=create(seed,c),h=w.hero,p=w.boat,act=pilot(w,c),mind=make(c);
  if(c.crab||c.bot==='crab')h.yaw=Math.PI;
  const z={seed,release:-1,rx:null,ry:null,rv:null,coast:null,push:0,first:-1,rest:-1,dose:0,peak:0,temp:0,
    offMark:0,towHits:0,alive:0,park:0,late:0,cruise:0,contacts:0,help:0,limp:0,corpse:0,earlyDamage:0,pre:0};
  const warm=Math.round(c.warm/DT),limit=Math.round(c.after/DT),frames=[];
  let elapsed=0,rest=0;
  for(let k=-warm;k<limit&&h.alive&&p.alive;k++){
    const t=k*DT;
    act(k);
    if(save&&k%save===0)frames.push(sample(w,t,c));
    if(p.loose&&z.release<0){
      z.release=t;z.rx=p.x;z.ry=p.y;z.rv=p.vx;z.coast=p.x+p.vx/p.d.linearDrag;
      if(c.noAssist)c.law='self';
    }
    const pre=prepare(w,c,(w,team)=>mind.act(w,team));
    step(w);finish(w,pre,c);
    if(k<0)continue;
    const B=blockers(w),d=light(w,p,[...B,h]);
    const shadow=light(w,p,[w.piers[1]]);
    const safe=shadow<.1&&p.y<w.piers[1].y;
    const speed=Math.hypot(p.vx,p.vy);
    if(safe&&z.first<0){z.first=t;z.earlyDamage=h.taken;}
    rest=safe&&speed<3?rest+DT:0;
    if(rest>=1&&z.rest<0)z.rest=t;
    if(safe)z.park+=DT;
    if(k>=limit-150&&safe)z.late+=DT;
    if(p.loose){
      for(const s of live(w)){
        if(s.mark?.body===p)z.push+=DT;
        if(dist(p,s)<p.d.radius+s.d.radius+.04)z.contacts+=DT;
      }
    }
    if(z.rest<0){
      z.dose+=d*DT;
      z.temp=Math.max(0,z.temp+(d-(c.cool??1.2)*(1-d))*DT);
      z.peak=Math.max(z.peak,z.temp);
      z.help+=(light(w,p,[...B.filter(q=>q.side!==1),h])-d)*DT;
    }
    w.heat=z.temp;
    elapsed=t+DT;
    if(c.early&&z.rest>=0)break;
  }
  z.alive=+(p.alive&&h.alive);z.died=+!h.alive;z.lost=+!p.alive;
  z.finish=+(z.rest>=0);z.cold=+(z.rest>=0&&z.peak<(c.limit??.4));
  z.stay=+(z.alive&&z.late>2.8);z.in=+(z.first>=0);
  z.x=p.x;z.y=p.y;z.time=elapsed;z.damage=h.taken;z.podDamage=p.taken;
  const row={...z,...w.log};
  return save?{seed,c,row,frames,losses:w.losses}:row;
}

