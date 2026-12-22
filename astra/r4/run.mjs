import {DT,aimYaw,clamp,dash,dist,headingOf,lead,nose,rng,step,wrap,hurt} from '../../petri/core.mjs';
import {create,defaults,live,blockers,prepare,finish,seeing} from './yard.mjs';
import {flux,light} from './rays.mjs';
import {drive} from '../r3/aim.mjs';
import {make} from './shield.mjs';

const rad=Math.PI/180;
export function sample(w,t,c){
  return {t:+t.toFixed(3),s:w.ships.filter(s=>s.alive).map(s=>[s.id,s.x,s.y,s.yaw,s.rank,+s.cmd.fire,s.mark?.x,s.mark?.y,s.mark?.body?.id,s.threat,s.vx,s.vy,s.d.radius,s.side,s.sun,s.hull,s.shield]),
    heat:w.heat,rope:w.trawl?.cable?.b.id??w.tethers[0]?.b.id,shot:w.shots.map(q=>[q.x,q.y,q.by.side]),hook:w.trawl?.flight?{...w.trawl.flight}:null};
}
export function player(w,c){
  const h=w.hero,R=rng(w.seed*719+37);
  const input=Math.round(c.input/DT),lag=Math.round(c.delay/DT),orders=[];
  let active={thrust:0,strafe:0,head:h.yaw,fire:false},dashed=false;
  function plan(k){
    const t=k*DT;
    let head=-Math.PI/2,fire=false,boost=false;
    const speed=c.pace??18;
    let vx=clamp((c.x+4-h.x)*1.4,-8,speed),vy=clamp((c.heroY-h.y)*1.4,-12,12);
    if(c.bot==='wait'||t<(c.wait??0)){vx=vy=0;}
    if(c.bot==='reverse')head=Math.PI/2;
    if(c.bot==='point'||c.point)head=headingOf(-h.x,-h.y);
    if(c.away)head=headingOf(h.x,h.y);
    if(c.bot==='point'){vx=vy=0;}
    if(c.bot==='down')head=Math.PI;
    if(c.bot==='boost'&&t>=.2)boost=true;
    if(c.bot==='shoot'||c.bot==='captain'){
      const ships=live(w).filter(o=>seeing(w,h,o)).sort((a,b)=>dist(a,h)-dist(b,h));
      const target=c.bot==='captain'&&w.captain.side===1&&seeing(w,h,w.captain)?w.captain:ships[0];
      if(target){
        const aim=lead(h,target,h.gun.speed);
        head=headingOf(aim.x-h.x,aim.y-h.y);
        fire=dist(h,target)<56&&Math.abs(wrap(h.yaw-head))<.25;
      }
      if(t<(c.fight??12))vx=vy=0;
    }
    if(c.bot==='leave'){
      vx=-18;vy=0;
    }
    drive(h,vx,vy);
    const key=x=>c.keys===false?x:Math.round(x);
    orders.push({at:k+lag,head:head+c.error*rad*R.gauss(),fire,thrust:key(h.cmd.thrust),strafe:key(h.cmd.strafe),boost});
  }
  return k=>{
    h.cloaked=k<0||c.absent;
    if(k<0){h.cmd.thrust=0;h.cmd.strafe=0;h.cmd.fire=false;h.cmd.yaw=0;return;}
    if(k%input===0)plan(k);
    if(orders.length&&orders[0].at<=k)active=orders.shift();
    h.cmd.thrust=active.thrust;h.cmd.strafe=active.strafe;h.cmd.fire=active.fire;
    h.cmd.yaw=aimYaw(h,active.head);
    if(active.boost&&!dashed){const v=nose(h);dash(w,h,v.x*active.thrust+v.y*active.strafe,v.y*active.thrust-v.x*active.strafe);dashed=true;}
  };
}

export function test(seed,options={},save=0){
  const c={...defaults,...options},w=create(seed,c),b=make(c),act=player(w,c),h=w.hero;
  const warm=Math.round(c.warm/DT),limit=Math.round(c.after/DT);
  w.heat=0;
  let beforeLight=0,beforeCount=0,afterLight=0,afterCount=0,guard=0,possible=0,crewGuard=0;
  let captainSun=0,capFor=0,podFor=0,firstDeath=-1,moved=0,damage=0,goal=-1,nearest=Infinity;
  let rockCap=0,lateCap=0,lateN=0,capBefore=0,capRisk=0,firstHit=-1,remaining=-1,escort=0;
  let still=0,solid=0,own=0,ever=0,lightOnly=0;
  let peak=0,temp=0,lit=0,longest=0,exits=0,bodyHits=0,heroCharge=0;
  const frames=[];
  for(let k=-warm;k<limit&&h.alive;k++){
    const t=k*DT;
    act(k);
    if(save&&k%save===0)frames.push(sample(w,t,c));
    const pre=prepare(w,c,(w,team)=>b.act(w,team));
    if(c.drop!==undefined&&Math.abs(t-c.drop)<.005)hurt(w,w.captain,1e4,h);
    step(w);finish(w,pre,c);
    const B=blockers(w);
    if(k%5===0){
      const src=k>=0?{...h,age:0}:null;
      const f=flux(w,c,B,src);
      if(k<0&&t>=-3){beforeLight+=f.sun;beforeCount++;still+=live(w).reduce((a,q)=>a+Math.hypot(q.vx,q.vy),0)/Math.max(1,live(w).length);}
      if(k>=0){
        afterLight+=f.sun;afterCount++;guard+=f.gun;possible+=f.n;crewGuard+=f.behind;
        if(f.hard>0)solid++;
        for(const q of live(w))if(q.mark?.body===w.captain&&w.captain.ward)ever++;
      }
    }
    if(k<0)continue;
    if(w.captain.ward&&w.captain.alive){
      capFor+=DT;captainSun+=light(w,w.captain,B)*DT;
      moved=dist(w.captain,{x:w.captain.fallenX,y:w.captain.fallenY});
      const sun=light(w,w.captain,w.piers);
      if(firstDeath<0){firstDeath=t;capBefore=sun;}
      if(t>=c.after-3){lateCap+=sun;lateN++;capRisk+=light(w,w.captain,B);}
      if(sun<.05)rockCap+=DT;
    }
    if(firstHit<0&&h.taken>0)firstHit=t;
    if(w.boat&&goal<0&&w.boat.alive){
      const p=w.boat;
      const free=light(w,p,B),full=light(w,p,[...B,h]);
      own+=(free-full)*DT;
      escort+=(light(w,p,B.filter(q=>q.side!==1))-free)*DT;
      w.heat+=full*DT;podFor+=DT;lightOnly+=free*DT;
      temp=Math.max(0,temp+DT*(full-(c.cool??1.2)*(1-full)));
      peak=Math.max(peak,temp);lit=full>.5?lit+DT:0;longest=Math.max(longest,lit);
      if(dist(p,h)<p.d.radius+h.d.radius+.01)bodyHits++;
      nearest=Math.min(nearest,Math.abs(p.x-c.x));
      if(p.x>c.x-3&&p.x<c.x+3&&p.y>-16&&p.y<0){goal=t+DT;damage=h.taken;}
    }
    if(goal>=0&&c.cut)break;
  }
  const row={seed,before:beforeLight/(beforeCount||1),speed:still/(beforeCount||1),after:afterLight/(afterCount||1),
    peak,longest,bodyHits,guard:guard/(possible||1),crewGuard:crewGuard/(possible||1),hard:solid/(afterCount||1),charge:w.heat,own,goal,
    landed:+(goal>0),pass:+(goal>0&&w.heat<=c.heat),arriveHit:damage,damage:h.taken,died:+!h.alive,time:w.t-c.warm,
    firstDeath,capFor,captainSun,moved,ever,capBefore,rockCap,capRisk:capRisk/(lateN||1),capEnd:lateCap/(lateN||1),
    firstHit,escort,capX:w.captain.x,capY:w.captain.y,...w.log};
  if(!save)return row;
  return {seed,c,row,frames,events:w.events.filter(e=>e.e==='kill'||e.e==='land'),losses:w.losses};
}

