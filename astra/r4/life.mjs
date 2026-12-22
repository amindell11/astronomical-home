import {DT,dist,clamp,wrap,step,aimYaw,headingOf,lead,hurt,rng,rocksNear} from '../../petri/core.mjs';
import {defaults,create,live,prepare,finish,blockers,seeing} from './yard.mjs';
import {drive} from '../r3/aim.mjs';
import {make} from './shield.mjs';
import {light,radius} from './rays.mjs';
import {sample} from './run.mjs';

const rad=Math.PI/180;
const mean=a=>a.reduce((s,x)=>s+x,0)/(a.length||1);

export function project(w,from,cut=false){
  const B=blockers(w),score=new Map();
  let crew=0,solid=0;
  for(const p of w.hatches){
    let first=Infinity,hit;
    const x=p.x-from.x,y=p.y-from.y,L=Math.hypot(x,y)||1;
    for(const b of B){
      if(cut&&b.side!==1)continue;
      const dx=b.x-from.x,dy=b.y-from.y,t=(dx*x+dy*y)/L;
      const gap=Math.abs(dx*y-dy*x)/L;
      if(gap>=radius(b)||t<0||t>L)continue;
      const q=t-Math.sqrt(radius(b)**2-gap*gap);
      if(q<first){hit=b;first=q;}
    }
    if(!hit)continue;
    if(hit.side===1){crew++;score.set(hit.id,(score.get(hit.id)??0)+1);}else solid++;
  }
  return {crew:crew/w.hatches.length,solid:solid/w.hatches.length,score};
}

function bot(w,c,z){
  const h=w.hero,R=rng(w.seed*31+41),period=Math.round(c.input/DT),lag=Math.round(c.delay/DT);
  const orders=[];
  let current={head:h.yaw,fire:false,thrust:0,strafe:0};
  return k=>{
    const t=k*DT;
    if(k%period===0){
      const now=t>=0&&t<c.show;
      let head=headingOf(h.x,h.y),fire=false;
      let x=c.heroX,y=c.heroY;
      let steer=null;
      if(c.walk){
        x=now?c.heroX*.4:c.heroX;y=now?-15:c.heroY;
      }
      if(c.exit&&t>=c.show){x=c.heroX*1.7;y=-86;}
      if(now&&!c.gazeAway){
        head=headingOf(-h.x,-h.y);
        if(c.fire){
          const targets=live(w).filter(q=>seeing(w,h,q)).sort((a,b)=>dist(h,a)-dist(h,b));
          const s=c.fire==='captain'&&targets.includes(w.captain)?w.captain:targets[0];
          if(s){
            const q=lead(h,s,h.gun.speed);
            head=headingOf(q.x-h.x,q.y-h.y);
            fire=dist(h,s)<56&&Math.abs(wrap(head-h.yaw))<.25;
            if(c.fly){
              const d=dist(h,s)||1,nx=(s.x-h.x)/d,ny=(s.y-h.y)/d;
              const want=c.fly==='kite'?49:c.fly==='circle'?15:8;
              const advance=clamp(1.4*(d-want),-17,19),side=c.fly==='circle'?13:0;
              steer={x:nx*advance+ny*side,y:ny*advance-nx*side};
            }
          }
        }
      }
      const f=Math.min(1.2,(c.pace??14)/(Math.hypot(x-h.x,y-h.y)||1));
      if(steer)drive(h,steer.x,steer.y);
      else drive(h,(x-h.x)*f,(y-h.y)*f);
      const key=v=>c.keys===false?v:Math.round(v);
      orders.push({due:k+lag,head:head+c.error*rad*R.gauss(),fire,thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe)});
    }
    if(orders.length&&orders[0].due<=k)current=orders.shift();
    h.cmd.yaw=aimYaw(h,current.head);
    h.cmd.thrust=current.thrust;h.cmd.strafe=current.strafe;h.cmd.fire=current.fire;
  };
}
function meter(){
  return {n:0,direct:0,falseSide:0,all:0,shade:0,heading:0,forward:0,meanY:0,meanX:0,count:0,travel:0};
}
function tally(m,w){
  const h=w.hero,B=blockers(w),C=live(w),m1=project(w,h),m2=project(w,{x:-h.x,y:h.y});
  m.n++;m.direct+=m1.crew;m.falseSide+=m2.crew;m.all+=m1.crew+m1.solid;
  m.shade+=mean(w.hatches.map(z=>1-light(w,{...z,d:{radius:.42}},B)));
  m.heading+=mean(C.map(o=>+(Math.abs(wrap(o.yaw-headingOf(h.x-o.x,h.y-o.y)))<30*rad)));
  m.forward+=mean(C.map(o=>+((o.x*h.x+o.y*h.y)>0)));
  m.meanX+=mean(C.map(o=>o.x));m.meanY+=mean(C.map(o=>o.y));
  m.count+=C.length;m.travel+=mean(C.map(o=>Math.hypot(o.vx,o.vy)));
}
function clean(z,prefix,m){
  for(const [k,v] of Object.entries(m))if(k!=='n')z[prefix+'_'+k]=v/(m.n||1);
}
export function life(seed,options={},save=0){
  const c={...defaults,tow:false,show:13,after:29,warm:10,heroX:-22,heroY:-13,...options};
  if(c.mirror)c.heroX*=-1;
  const w=create(seed,c),h=w.hero,b=make(c);
  const before=meter(),during=meter(),after=meter(),act=bot(w,c);
  h.yaw=headingOf(h.x,h.y);
  const z={seed,shotBefore:0,incoming:0,shotAfter:0,hits:0,firstShot:-1,firstHit:-1,
    atDown:0,shelter:0,rescued:0,moves:0,capTime:-1,capLight:0,capLate:0,lateCount:0,capAway:0,
    actInjury:0,meanAngle:0,dead:0,dark:0,liveRescue:0,capLost:0,
    pressure:0,gunLoss:0,afterLoss:0,radCount:0,firstTurn:null,firstWarning:null,
    trueShots:0,damageIn:0,killsIn:0,surviving:0,baseArrival:0};
  const frames=[],warm=Math.round(c.warm/DT),limit=Math.round(c.after/DT);
  for(let k=-warm;k<limit&&h.alive;k++){
    const t=k*DT;
    act(k);
    if(save&&k%save===0)frames.push(sample(w,t,c));
    const pre=prepare(w,c,(w,team)=>b.act(w,team));
    if(c.drop!==undefined&&Math.abs(t-c.drop)<.005&&w.captain.side===1)hurt(w,w.captain,1e4,h);
    step(w);finish(w,pre,c);
    for(const shot of pre.flight)if(shot.id>=pre.seq&&shot.by!==h){
      if(t<0)z.shotBefore++;else if(t>=c.show)z.shotAfter++;else z.incoming++;
      if(z.firstShot===-1)z.firstShot=t;
    }
    for(let i=pre.events;i<w.events.length;i++){
      const e=w.events[i];
      if(e.e==='hit'&&e.id===0&&e.by>0){z.hits++;if(z.firstHit===-1)z.firstHit=t;}
    }
    const q=w.captain;
    if(q.ward&&q.alive){
      if(z.capTime<0){z.capTime=t;z.atDown=light(w,q,w.piers);}
      const l=light(w,q,w.piers);
      if(l<.05)z.shelter+=DT;
      if(t>c.after-3){
        z.capLate+=l;z.capLight+=light(w,q,blockers(w));z.lateCount++;
      }
      z.moves=dist(q,{x:q.fallenX,y:q.fallenY});
      if(l<.05&&Math.hypot(q.vx,q.vy)<2)z.capAway+=DT;
    }
    if(k===0){z.onEntry=h.taken;z.baseArrival=w.log.arrivals;}
    if(k>=0&&t<c.show){
      z.damageIn=h.taken-z.onEntry;z.killsIn=w.log.kills;
      if(w.captain.ward&&w.captain.alive)z.actInjury+=DT;
    }
    if(k%5)continue;
    if(t>=0&&t<c.show){
      const C=live(w),V=project(w,h);
      if(z.firstTurn===null&&V.crew>=.5)z.firstTurn=t;
      const pointing=mean(C.map(s=>+(Math.abs(wrap(s.yaw-headingOf(h.x-s.x,h.y-s.y)))<30*rad)));
      if(z.firstWarning===null&&pointing>=.5)z.firstWarning=t;
      z.pressure+=V.crew;
      z.gunLoss+=1-V.crew-V.solid;
      z.dark+=mean(w.hatches.map(p=>1-light(w,{...p,d:{radius:.42}},blockers(w))));
      z.radCount++;
    }
    if(t>=-3&&t<0)tally(before,w);
    if(t>=c.show-6&&t<c.show)tally(during,w);
    if(t>=c.after-4)tally(after,w);
  }
  if(z.lateCount>0){z.capLate/=z.lateCount;z.capLight/=z.lateCount;}
  z.rescued=+(z.lateCount>100&&z.capLate<.05&&w.captain.alive);
  z.damage=h.taken;z.time=w.t-c.warm;z.dead=+!h.alive;
  z.surviving=live(w).length;
  z.crewBlock=z.pressure/(z.radCount||1);z.shade=z.dark/(z.radCount||1);
  z.capLost=+(w.captain.ward&&!w.captain.alive);
  z.liveRescue=+!!(w.captain.ward&&w.captain.alive&&light(w,w.captain,w.piers)<.1);
  z.trueShots=w.metrics.blue.shots;
  clean(z,'prior',before);clean(z,'during',during);clean(z,'post',after);
  const row={...z,...w.log};
  return save?{seed,c,row,frames,losses:w.losses}:row;
}

