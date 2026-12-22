import {DT,step,aimYaw,nose,dist,headingOf,dash,rng,lead,wrap,clamp} from '../../petri/core.mjs';
import {create,live,prepare,finish,blockers,seeing,defaults} from '../r4/yard.mjs';
import {drive} from '../r3/aim.mjs';
import {make} from './shield.mjs';
import {ferryMind} from './backs.mjs';
import {light} from '../r4/rays.mjs';
import {sample} from '../r4/run.mjs';
import {haul} from '../r4/haul.mjs';

const rad=Math.PI/180;
export function pilot(w,c){
  const h=w.hero,b=w.boat,R=rng(w.seed*4477+17);
  const lag=Math.round(c.delay/DT),period=Math.round(c.input/DT),orders=[];
  const scatter=rng(w.seed*733+781);
  const duration=(c.burn??1)+(2*scatter()-1)*(c.jitter??0);
  const when=(c.let??4)+(2*scatter()-1)*(c.late??0);
  let current={head:h.yaw,thrust:0,strafe:0,fire:false},queued=false;
  function order(k){
    const t=k*DT,m=c.bot;
    const free=b.loose;
    let aim=-Math.PI/2,fire=false,boost=false;
    const release=m==='drop'||m==='throw'||m==='coast';
    const tx=free?55:release?(c.at??7):c.x+(c.stop??0);
    let vx=clamp((tx-h.x)*(c.gain??1.1),-14,c.pace??18),vy=clamp((c.heroY-h.y)*1.1,-12,12);
    if(c.crab||m==='crab')aim=c.north?0:Math.PI;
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
      const ready=m==='coast'?(c.edge===undefined?t>=when:b.x>=c.edge):m==='drop'?(Math.abs(h.x-tx)<2&&Math.hypot(b.vx,b.vy)<(c.releaseSpeed??3)):b.x>=(c.releaseX??0);
      if(ready||t>=(c.forced??9)){boost=true;queued=true;}
    }
    if(free){aim=-Math.PI/2;fire=false;}
    drive(h,vx,vy);
    if((m==='coast'||m==='pulse')&&!free){
      const burn=t<duration-1e-6;
      h.cmd.thrust=burn&&!c.crab?1:0;
      h.cmd.strafe=burn&&c.crab?(c.north?1:-1):0;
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
        if(c.crab)dash(w,h,c.north?n.y:-n.y,c.north?-n.x:n.x);
        else dash(w,h,n.x,n.y);
      }
    }
    h.cmd.thrust=current.thrust;h.cmd.strafe=current.strafe;
    h.cmd.yaw=aimYaw(h,current.head);h.cmd.fire=current.fire;
  };
}
export function passage(seed,options={},save=0){
  const c={...defaults,release:true,podR:1.2,after:26,...options};
  if(c.vary){
    const spread=rng(seed*6571+127),j=c.vary;
    c.heroX+=(2*spread()-1)*j;
    const y=(2*spread()-1)*2*j;c.heroY+=y;c.podY+=y;
    c.podM*=1+(2*spread()-1)*.18*j;
    c.rock+=(2*spread()-1)*.6*j;
  }
  const w=create(seed,c),h=w.hero,p=w.boat,act=c.trawl?haul(w,c):pilot(w,c),mind=c.useOriginal||c.edgeSign?ferryMind(c):make(c);
  if(!c.trawl&&c.crab)h.yaw=c.north?0:Math.PI;
  if(c.podCap)p.d={...p.d,maxSpeed:c.podCap};
  const z={seed,press:0,assistDist:null,arrivalsAfter:0,release:-1,rx:null,ry:null,rv:null,coast:null,push:0,first:-1,rest:-1,dose:0,peak:0,temp:0,
    offMark:0,towHits:0,alive:0,park:0,late:0,cruise:0,contacts:0,help:0,onDock:null,atPier:null,earlyDamage:0,nearSide:0,endSide:0};
  const warm=Math.round(c.warm/DT),limit=Math.round(c.after/DT),frames=[];
  let elapsed=0,rest=0,launched=0;
  const arrivals=[];
  for(let k=-warm;k<limit&&h.alive&&p.alive;k++){
    const t=k*DT;
    act(k);
    if(save&&k%save===0)frames.push(sample(w,t,c));
    if(p.loose&&z.release<0&&(!c.trawl||w.trawl.release!==undefined)){
      z.arrivalsAfter=w.log.arrivals;
      z.release=t;z.rx=p.x;z.ry=p.y;z.rv=p.vx;z.coast=p.x+p.vx/p.d.linearDrag;
      if(c.noAssist)c.law='self';
    }
    if(k===400&&c.ignoreBarrel)c.gunWeight=0;
    if(k===400&&c.silence)c.mute=true;
    const pre=prepare(w,c,(w,team)=>mind.act(w,team));
    if(c.truce)h.cmd.fire=false;
    step(w);finish(w,pre,c);
    if(w.log.arrivals>launched){
      arrivals.push(t);launched=w.log.arrivals;
    }
    if((c.combat||c.audit)&&k===4900)z.kills90=w.log.kills;
    if(k<0)continue;
    const B=blockers(w),d=light(w,p,[...B,h]);
    const shadow=light(w,p,[w.piers[1]]);
    const safe=shadow<.1&&p.y<w.piers[1].y;
    const speed=Math.hypot(p.vx,p.vy);
    if(safe&&z.first<0){z.first=t;z.earlyDamage=h.taken;}
    rest=safe&&speed<3?rest+DT:0;
    if(rest>=1&&z.rest<0){z.rest=t;z.onDock=h.taken;z.atPier=p.taken;}
    if(safe)z.park+=DT;
    if(k>=limit-150&&safe)z.late+=DT;
    if(p.loose&&z.release>=0){
      if(w.captain.alive&&w.captain.mark?.body===p)z.press+=DT;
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
  z.arrivalsAfter=w.log.arrivals-z.arrivalsAfter;
  if(c.combat||c.audit){z.kills90??=w.log.kills;z.firstWave=arrivals[0]??-1;z.beforeDock=arrivals.filter(t=>z.rest<0||t<z.rest).length;}
  if(z.release>=0)z.assistDist=p.x-z.coast;
  z.alive=+(p.alive&&h.alive);z.died=+!h.alive;z.lost=+!p.alive;
  z.finish=+(z.rest>=0);z.cold=+(z.rest>=0&&z.peak<(c.limit??.4));
  z.stay=+(z.alive&&z.late>2.8);z.in=+(z.first>=0);
  z.nearSide=+(light(w,p,[w.piers[0]])<.1);
  z.endSide=+(light(w,p,[w.piers[1]])<.1);
  z.x=p.x;z.y=p.y;z.time=elapsed;z.damage=h.taken;z.podDamage=p.taken;
  if(c.trawl){
    const u=w.trawl;
    Object.assign(z,{hooked:+(u.id===p.id),miss:+!!u.failed,timeout:+(u.reason==='time'),fired:+(u.reason==='throw'),
      snap:+(u.reason==='stretch'),dv:u.change,launchSpeed:u.launched,line:u.initial,reeled:u.lastLength,started:u.start,hookId:u.id});
  }
  if(c.audit){
    const q={gunBlue:0,gunGuard:0,solarLoss:0,bump:0,bodyBlue:0,bodyGuard:0,deathBy:null,lateBy:null,
      lateBlue:0,lateGuard:0,lateSun:0,lateBodies:0,endedDock:null};
    for(const e of w.events)if(e.e==='hit'&&e.id===p.id){
      const gun=e.by>=0&&e.dmg===w.ships[e.by].gun.dmg;
      const who=e.by<0?(e.dmg===1?3:4):gun?(e.by===0?1:2):e.by===0?5:6;
      q[['','gunBlue','gunGuard','solarLoss','bump','bodyBlue','bodyGuard'][who]]+=e.dmg;
      if(z.rest>=0&&e.t>z.rest+c.warm){
        q[['','lateBlue','lateGuard','lateSun','lateBodies','lateBodies','lateBodies'][who]]+=e.dmg;
        q.lateBy=who;
      }
      q.deathBy=who;
    }
    if(!z.lost)q.deathBy=null;
    if(Math.abs(q.gunBlue+q.gunGuard+q.solarLoss+q.bump+q.bodyBlue+q.bodyGuard-p.taken)>1e-5)throw Error('Damage mismatch');
    Object.assign(z,q);
  }
  const row={...z,...w.log};
  return save?{seed,c,row,frames,losses:w.losses}:row;
}

