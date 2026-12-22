import {clearLine as clearRange,rng,makeShip,headingOf,dist,rocksNear,FACTIONS,hurt} from '../../petri/core.mjs';
import {scene} from '../../astra/r6/point.mjs';
import {strongpoint} from '../../astra/r6/job.mjs';
import {multiBastion} from './crews.mjs';
import {createSky} from '../../petri/sky.mjs';
import {inCone} from '../../opus/brains/veil.mjs';
import {witness,noticed} from './stimuli.mjs';
import veil from '../../opus/brains/veil4.mjs';

export const rule={last:true,calm:12,mates:true};
export const settings={range:24,rockSight:true,friends:'game',lifetime:false};
const turn=(q,side)=>side===0?q:{x:-side*q.y,y:side*q.x};

// Test all three placements together so the opening formation is identical after rotation.
function extra(a,kind,d,side){
  const {w,g}=a,R=rng(w.seed*3973+727),centre={x:0,y:-d},sites=[];
  for(let i=0;i<4;i++){
    let accepted=false;
    for(let k=0;k<200&&!accepted;k++){
      const angle=k?R()*Math.PI*2:i*1.7+R(),r=12+R()*8;
      const offset={x:r*Math.cos(angle),y:r*Math.sin(angle)};
      if(sites.some(o=>dist(o,offset)<3.8))continue;
      for(const dir of [0,1,-1]){
        const q=turn({x:offset.x,y:offset.y-d},dir);
        q.y+=g.y;
        if(rocksNear(w,q,1.9).length||w.ships.some(s=>s.alive&&dist(s,q)<s.d.radius+1.9))break;
        if(dir===-1){sites.push(offset);accepted=true;}
      }
    }
    if(!accepted)throw Error('Unable to place matched crews');
  }
  const z=turn(centre,side);
  z.y+=g.y;
  const team=sites.map((raw,i)=>{
    const u=turn(raw,side),rank=i===0?'rival':'minion';
    const s=makeShip(w,w.ships.length,kind==='bastion'?1:3,rank,...FACTIONS[kind][rank],z.x+u.x,z.y+u.y,headingOf(-u.x,-u.y));
    w.ships.push(s);return s;
  });
  return {team,centre:z};
}
function survey(log,brain,trace,g){
  let next=0;
  return {act(w,team){
    const seen=w.shots.filter(q=>q.by===w.hero&&q.id>=next);
    if(w.shots.length)next=Math.max(next,...w.shots.map(q=>q.id+1));
    const before=brain.doubt(w),prev=brain.net.you?.k;
    brain.act(w,team);
    noticed(w,team,trace,prev,brain.net.you?.k);
    const z=trace.fields;
    if(w.hero.alive&&w.hero.y<g.y&&brain.net.eyes){z.seenRear+=.02;if(brain.doubt(w)<rule.calm)z.quietRear+=.02;}
    const net=brain.net;
    if(seen.length&&net.you&&w.t-net.you.k.t<1){
      log.heard+=seen.length;log.firstHeard??=w.t;
      if(w.hero.y<g.y)z.heardRear+=seen.length;
      if(before<rule.calm&&brain.doubt(w)>=rule.calm)log.shotAlert++;
    }
    if(net.eyes){log.seen+=.02;log.firstEyes??=w.t;}
    if(brain.doubt(w)>=rule.calm){log.loud+=.02;log.firstLoud??=w.t;}
    if(w.hero.alive&&team.some(s=>s.seesFoe&&dist(s,w.hero)<.95*s.gun.range&&clearRange(w,s,w.hero))){
      log.inReach+=.02;log.firstRange??=w.t;
      if(w.hero.y<g.y)z.rangeRear+=.02;
      if(z.firstBurn!=null)z.firstRangeAfterBurn??=w.t;
      if(brain.doubt(w)>=rule.calm)log.inDanger+=.02;
    }
    for(const s of team){
      const target=brain.minds.get(s.id)?.on?.kind;
      if(target==='you')log.attend+=.02;
      if(target==='wreck')log.other+=.02;
      if(s.cmd.fire&&target==='you'){log.request+=.02;log.firstRequest??=w.t;}
    }
  }};
}
export function arrange(seed,c={}){
  const {A}=scene(seed,{...settings,mirror:seed%2===0});
  const {w,B}=A,h=w.hero,g=strongpoint(w);
  if(c.hp!=null){g.body.d={...g.body.d,hull:c.hp};g.body.hull=c.hp;g.need=c.hp/24;}
  const trace=witness();
  A.hatches.length=0;
  h.yaw=headingOf(g.x-h.x,g.y-h.y);h.gun.dmg=24;
  w.flares=[];
  if(c.empty){h.alive=false;h.cloaked=true;}
  const layout=c.layout??'rear',distance=c.distance??55,side=c.side??(seed%2===0?1:-1);
  const sideline=layout==='side'?(c.flank??(rng(seed*6371+77)()<.5?-1:1)):0;
  const log={switched:null,bites:0,backB:null,backV:null,backHp:null,extraStopped:0,sameTickHit:0,firstEyes:null,firstLoud:null,firstRange:null,firstRequest:null,inReach:0,inDanger:0,heard:0,firstHeard:null,shotAlert:0,seen:0,loud:0,attend:0,other:0,request:0};
  const base={w,B,g};
  const {team:E,centre}=layout==='base'?{team:[],centre:null}:extra(base,layout==='double'?'bastion':'veil',distance,sideline);
  const front=layout!=='veil';
  if(!front)for(const s of B){s.alive=false;s.fixture=true;}
  const crews=front?[A.crews[0]]:[];
  let observer=null;
  if(layout==='double')crews.push({name:'bastion',team:E});
  else if(E.length){
    observer=veil('veil',{...rule,centre});
    crews.push({name:'veil',team:E,brain:survey(log,observer,trace,g)});
  }
  // c.truce: Bastion never notice side 3. Everything else is Astra's wire() for these crews.
  const defs=crews.map(o=>o.name==='veil'?{...o,player:true,sight:(_w,s,q)=>inCone(s,q)}:
    {...o,brain:multiBastion({hatches:[],focusOnly:false,singleTest:true,rockSight:true,lifetime:false,own:!!c.own}),
      sight:c.truce?(_w,_s,q)=>q.side!==3:undefined});
  const sky=createSky(w,defs);
  const ids=new Map([[h,'p'],...B.map(s=>[s,'b']),...E.map(s=>[s,'e'])]);
  // The pylon ignores only its own defenders. Opposing projectiles use normal damage.
  g.onImpact=(world,b)=>{
    if(b.by!==h&&b.by.side!==1){log.extraStopped++;hurt(world,g.body,b.dmg,b.by);}
    if(b.by===h&&Math.abs(b.left+0.02-h.gun.range/h.gun.speed)<1e-7)log.sameTickHit++;
  };
  for(const s of B)s.guard=true;
  const pilot=Object.create(w);
  pilot.ships=w.ships.map(q=>q.side===3?Object.assign(Object.create(q),{side:1}):q);
  return {A,w,h,g,B:front?B:[],E,side,sideline,centre,layout,sky,ids,pilot,observer,log,trace,directions:new WeakMap()};
}
