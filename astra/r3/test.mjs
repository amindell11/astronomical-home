import {DT,step,dist,wrap,rng} from '../../petri/core.mjs';
import {defaults,world,beforeStep,afterStep} from './world.mjs';
import {pilot} from './pilot.mjs';
import {mouth,reportPort} from './port.mjs';
import {releaseCargo,payload} from './cargo.mjs';

function mark(w){
  const d=w.drum;
  if(!w.isCarrier)return d.p[w.face];
  const u=mouth(w);
  return {x:u.x*d.R,y:u.y*d.R};
}
function moment(w){
  const d=w.drum,p=mark(w);
  return {x:p.x,y:p.y,a:d.a,v:d.v,coast:d.a+d.v/d.drag,seat:w.face};
}
export function frame(w){
  const r=x=>+x.toFixed(3);
  return {t:r(w.t),a:r(w.drum.a),v:r(w.drum.v),i:w.face,s:w.ships.filter(s=>s.alive&&s!==w.cargo).map(s=>[s.id,r(s.x),r(s.y),r(s.yaw),s.job,+(s.cmd.fire),s.rank]),
    b:w.shots.map(b=>[r(b.x),r(b.y),b.by.id,b.job]),resets:w.log.resets};
}
export function test(seed,options={},save=0){
  const c={...defaults,...options};
  const intent=c.sign;
  if(c.scatter)c.cargoAt+=Math.round(800*rng(seed*257+97)())*DT;
  if(c.read)c.port=rng(seed*1253+922)()<.5?0:2;
  const w=world(seed,c),d=w.drum,h=w.hero;
  if(c.read&&mouth(w).x<0)c.sign*=-1;
  const act=pilot(w,c);
  w.isCarrier=c.hangar;
  w.berthMode=!!c.berth;
  const cut=Math.round((c.leave+(c.wash??1.3))/DT),end=cut+Math.round(c.after/DT);
  const frames=[];
  const load=c.cargoAt?{y1:null,y2:null,y3:null,cargoX:null,cargoY:null,startX:null,damageToIt:null,atA:null,atV:null}:{};
  const startR=dist(h,w.pin),startA=Math.atan2(h.y,h.x),startYaw=h.yaw;
  const stamps={release:null,freeRelease:null,shoveA:null,shoveV:null,shoveCoast:null,
    postBumps:0,postBolts:0,flip:0,ten:null,thirty:null,sixty:null,startR,startA,startYaw};
  let initialBumps=0,initialRimHits=0,turns=0;
  let early={},out=0,late=0,toward=0,away=0,home=0,mean=0,visits=0,depart=0,aligned=0;
  let last,first=0,oldHits=0,pressure=0,turned=0;
  let cw=0,ccw=0,reverse=0,oldSign=0,swept=0,fast=0,slow=0;
  if(save){w.effects=true;frames.push(frame(w));}
  while(w.tick<end&&h.alive){
    if(c.cargoAt&&w.tick===Math.round(c.cargoAt/DT)){
      releaseCargo(w,c);load.atA=d.a;load.atV=d.v;
    }
    act();
    const pre=beforeStep(w,c);
    step(w);
    afterStep(w,pre,c);
    if(c.cargoAt)payload(w,load);
    if(save&&w.tick%save===0)frames.push(frame(w));
    if(w.tick===Math.round((c.leave+c.delay)/DT)){
      stamps.release=d.a;stamps.freeRelease=d.a+d.v/d.drag;
    }
    if(w.log.heroBumps>initialBumps){
      if(!initialBumps){stamps.shoveA=d.a;stamps.shoveV=d.v;stamps.shoveCoast=d.a+d.v/d.drag;}
      if(w.tick>cut)stamps.postBumps++;
      initialBumps=w.log.heroBumps;
    }
    if(w.tick===cut){
      initialRimHits=w.log.wild;
      early=moment(w);early.impulse=w.log.push;early.dead=w.log.deadSquads;early.fix=w.log.returned;
      oldHits=w.log.returned;
    }
    if(w.tick>cut){
      late++;const p=mark(w),s=intent||1;
      if(late===500)stamps.ten=p.y;
      if(late===1500)stamps.thirty=p.y;
      if(late===3000)stamps.sixty=p.y;
      if(w.log.wild>initialRimHits){initialRimHits=w.log.wild;stamps.postBolts++;}
      const next=Math.round(d.a*d.n/(2*Math.PI));
      if(late>1&&turns!==next)stamps.flip++;
      turns=next;
      if(dist(w.pin,h)>d.R+d.r+7){out++;if(!first)first=w.tick;}
      const region=p.y*s>d.R*.866?1:p.y*s<-d.R*.866?-1:0;
      if(region>0)toward++;else if(region<0)away++;
      if(p.x>d.R*.866)home++;
      if(region&&last!==region)visits++;
      if(last&&region!==last)depart++;
      if(Math.abs(wrap(d.a*d.n))<Math.PI/3)aligned++;
      if(w.log.returned!==oldHits)pressure++;
      oldHits=w.log.returned;
      last=region;
      if(Math.abs(d.v)>.02){
        turned++;if(d.v>0)ccw++;else cw++;
        if(oldSign&&Math.sign(d.v)!==oldSign)reverse++;
        oldSign=Math.sign(d.v);
      }
      swept+=Math.abs(d.v)*DT;
      if(Math.abs(d.v)>.3)fast++;
      if(Math.abs(d.v)<.08)slow++;
      mean+=s*p.y;
    }
  }
  const final=moment(w),deaths=w.events.filter(e=>e.e==='kill'&&e.id!==h.id);
  const row={seed,sign:intent,...(c.read?{action:c.sign,door:c.port}:{}),t:w.t,earlyY:early.y,earlyA:early.a,earlyV:early.v,earlyCoast:early.coast,earlyRestore:early.fix,
    ...final,...w.log,...stamps,...load,...(c.hangar?reportPort(w):{}),
    ...(c.spinLog?{cw:cw*DT,ccw:ccw*DT,reverse,swept,fast:fast*DT,slow:slow*DT,
      powerKills:deaths.filter(e=>e.by===0&&(w.ships[e.id].badge??w.ships[e.id].law)==='power').length,
      quietKills:deaths.filter(e=>e.by===0&&(w.ships[e.id].badge??w.ships[e.id].law)==='quiet').length}:{}),kills:deaths.filter(e=>e.by===0).length,dead:deaths.length,died:+!h.alive,
    damage:h.taken,post:w.log.deadSquads-(early.dead??0),out:out*DT,first:(first-cut)*DT,toward:toward*DT,away:away*DT,
    home:home*DT,mean:mean/(late||1),visits,depart,aligned:aligned*DT,pressure,turned:turned*DT};
  if(save)return {seed,c,row,frames,events:w.events.filter(e=>e.e==='rim'||e.e==='sortie'||e.e==='kill'||e.e==='land'),died:w.died};
  return row;
}

