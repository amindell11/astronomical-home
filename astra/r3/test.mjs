import {DT,step,dist,wrap} from '../../petri/core.mjs';
import {defaults,world,beforeStep,afterStep} from './world.mjs';
import {pilot} from './pilot.mjs';

function moment(w){
  const d=w.drum,p=d.p[w.face];
  return {x:p.x,y:p.y,a:d.a,v:d.v,coast:d.a+d.v/d.drag,seat:w.face};
}
export function frame(w){
  const r=x=>+x.toFixed(3);
  return {t:r(w.t),a:r(w.drum.a),v:r(w.drum.v),i:w.face,s:w.ships.filter(s=>s.alive&&s!==w.cargo).map(s=>[s.id,r(s.x),r(s.y),r(s.yaw),s.job,+(s.cmd.fire),s.rank]),
    b:w.shots.map(b=>[r(b.x),r(b.y),b.by.id,b.job]),resets:w.log.resets};
}
export function test(seed,options={},save=0){
  const c={...defaults,...options};
  const w=world(seed,c),act=pilot(w,c),d=w.drum,h=w.hero;
  const cut=Math.round((c.leave+(c.wash??1.3))/DT),end=cut+Math.round(c.after/DT);
  const frames=[];
  let early={},out=0,late=0,toward=0,away=0,home=0,mean=0,visits=0,depart=0,aligned=0;
  let last,first=0,oldHits=0,pressure=0,turned=0;
  if(save){w.effects=true;frames.push(frame(w));}
  while(w.tick<end&&h.alive){
    act();
    const pre=beforeStep(w,c);
    step(w);
    afterStep(w,pre,c);
    if(save&&w.tick%save===0)frames.push(frame(w));
    if(w.tick===cut){
      early=moment(w);early.impulse=w.log.push;early.dead=w.log.deadSquads;early.fix=w.log.returned;
      oldHits=w.log.returned;
    }
    if(w.tick>cut){
      late++;const p=d.p[w.face],s=c.sign||1;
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
      if(Math.abs(d.v)>.02)turned++;
      mean+=s*p.y;
    }
  }
  const final=moment(w),deaths=w.events.filter(e=>e.e==='kill'&&e.id!==h.id);
  const row={seed,sign:c.sign,t:w.t,earlyY:early.y,earlyA:early.a,earlyV:early.v,earlyCoast:early.coast,earlyRestore:early.fix,
    ...final,...w.log,kills:deaths.filter(e=>e.by===0).length,dead:deaths.length,died:+!h.alive,
    damage:h.taken,post:w.log.deadSquads-(early.dead??0),out:out*DT,first:(first-cut)*DT,toward:toward*DT,away:away*DT,
    home:home*DT,mean:mean/(late||1),visits,depart,aligned:aligned*DT,pressure,turned:turned*DT};
  if(save)return {seed,c,row,frames,events:w.events.filter(e=>e.e==='rim'||e.e==='kill'||e.e==='land'),died:w.died};
  return row;
}

