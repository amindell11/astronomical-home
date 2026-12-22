import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {DT,dist,clearLine,headingOf} from '../../petri/core.mjs';
import {inCone,flyFlares} from '../../opus/brains/veil4.mjs';
import {step} from '../../astra/r6/shot-step.mjs';
import {capture} from '../../astra/r5/sector.mjs';
import {cause,costs,verify} from '../../astra/r6/damage.mjs';
import {open} from '../../astra/r6/writers.mjs';
import {arrange} from './layout.mjs';
import {controls} from './pilots.mjs';
import {launch} from './runin.mjs';
import {independentFlight,record,births,incoming} from './stimuli.mjs';

const wrap=a=>(a-2*Math.PI*Math.round(a/(2*Math.PI)))*180/Math.PI;
function scoreHit(a,z,k){
  const {w,ids,g}=a,e=w.events[k];
  if(e.e!=='hit')return;
  const q=w.ships[e.id],s=w.ships[e.by],who=ids.get(q),by=ids.get(s);
  const fatal=w.events[k+1]?.e==='kill';
  if(q===g.body){
    if(by==='p')z.ownDamage+=e.dmg;
    else if(s?.side===3)z.external+=e.dmg;
    else throw Error('Unexpected pylon damage');
    return;
  }
  if(!who)return;
  const kind=cause(w,e),code=who+kind;
  z[code+'Hits']++;z[code+'Harm']+=e.dmg;
  if(fatal){z[code+'Dead']++;if(who==='p')z.killer=by??'terrain';}
  if(who==='p'){
    if(by==='b'){z.frontDamage+=e.dmg;z.firstFront??=w.t;}
    if(by==='e'){z.backDamage+=e.dmg;z.firstExtra??=w.t;}
    if(!g.body.alive)z.outDamage+=e.dmg;
    else if(q.y<g.y)z.rearDamage+=e.dmg;else z.inDamage+=e.dmg;
    z.firstIn??=w.t;
  }
  if(!by||kind!=='Gun')return;
  if(by==='p'){
    z.guardHits++;
    if(fatal)z.guardKills++;
  }else if(who!=='p'){
    if(q.side===s.side){
      z.friendly+=e.dmg;if(fatal)z.fratricide++;
    }else{
      if(!z.war){z.firstWar=w.t;z.initiator=by;}
      z.war=1;z.crossHarm+=e.dmg;
      z[by==='b'?'be':'eb']++;
      if(fatal)z.crossKills++;
    }
  }
}

export function run(seed,options={},stride=0){
  const c={wait:0,hands:'typical',pilot:'around',cap:26,k:1.45,exit:12,edge:15,corner:2,speed:19,stop:5,
    push:.9,dx:11,dy:21,rest:8,escape:10,slow:6,...options};
  const a=arrange(seed,c),{w,h,g,B,E,side,sideline,sky,ids,pilot,observer,log}=a;
  const z={seed,side,sideline,out:0,personal:0,alive:0,dead:0,killer:null,firstWar:null,initiator:null,
    war:0,be:0,eb:0,crossHarm:0,crossKills:0,friendly:0,fratricide:0,
    pylon:0,done:null,exit:null,atRear:null,damage:0,inDamage:0,rearDamage:0,outDamage:0,frontDamage:0,backDamage:0,
    firstIn:null,shots:0,firstShot:null,instant:0,touchShots:0,hits:0,first:null,guardHits:0,guardKills:0,
    ownDamage:0,external:0,shielded:0,late:0,thrust:0,coast:0,behind:0,engaged:0,exitBurn:0,cut:0,fastest:0,
    blost:0,elost:0,warBefore:0,by5:0,by10:0,alive5:0,alive10:0,alive15:0,
    firstActualSight:null,firstActualRange:null,actualSeen:0,actualArmed:0,actualArmedRear:0,actualSeenRear:0,
    first240:null,first480:null,healthAtRear:null,firstExtra:null,firstFront:null,waitX:null,clearance:null,reachedStart:null,passedAtPlane:0,
    b40:null,v40:null,hp40:null,preDamage:0,approachDamage:0,active:0,nearV:1e5,nearVAtRear:null,veilSeenBefore:0,veilRangeBefore:0,
    a10:null,a20:null,hurt10:null,crossed:null,guardT:0,guardBehind:0,guardGap:0,noseOnYou:0,noseBack:0,onVeil:0,bShots:0,eShots:0,missiles:0,t:0,minimum:1e5,...costs(['p','b','e'])};
  const frames=[],control=launch(a,c,z,controls(a,c));
  for(let k=0;k<Math.round((c.wait+c.cap)/DT)&&(h.alive||c.empty);k++){
    if(!c.empty)control.act(pilot,h);
    sky.act();
    if(c.mute)for(const s of E)s.cmd.fire=false;
    if(h.alive&&h.y<g.y&&g.body.alive)for(const s of B)if(s.alive){
      z.guardT+=DT;if(s.y<g.y)z.guardBehind+=DT;z.guardGap+=DT*dist(s,h);const off=Math.abs(wrap(headingOf(h.x-s.x,h.y-s.y)-s.yaw));
      if(off<30&&dist(s,h)<s.gun.range)z.noseOnYou+=DT;
      if(Math.abs(wrap(headingOf(0,-1)-s.yaw))<90)z.noseBack+=DT;
      const t=sky.target(s);if(t&&t.id!==h.id)z.onVeil+=DT;
    }
    if(stride&&k%stride===0)frames.push({...capture(a),amount:g.body.hull,eyes:observer?.net.eyes??0,alert:observer?.doubt(w)??0,
      flares:w.flares.filter(f=>f.alive).map(f=>[f.x,f.y]),war:z.war,thrust:h.cmd.thrust,strafe:h.cmd.strafe});
    const e0=w.events.length,existing=w.shots,id=w.shotId,old=g.hits.length;
    if(w.tick===2000){z.b40=B.filter(q=>q.alive).length;z.v40=E.filter(q=>q.alive).length;z.hp40=Math.max(0,g.body.hull);}
    if(w.tick<Math.round(c.wait*50))z.preDamage=h.taken;
    if(c.far&&z.reachedStart===null)z.approachDamage=h.taken;
    if(w.tick===Math.round(c.wait*50)){z.veilSeenBefore=log.seen;z.veilRangeBefore=log.inReach;}
    const nearest=E.reduce((v,s)=>s.alive?Math.min(v,dist(h,s)):v,1e5);
    z.nearV=Math.min(z.nearV,nearest);
    if(observer&&h.alive){
      const watch=E.filter(s=>s.alive&&dist(s,h)<70&&inCone(s,h)&&clearLine(w,s,h));
      if(watch.length){z.firstActualSight??=w.t;z.actualSeen+=DT;if(h.y<g.y)z.actualSeenRear+=DT;}
      if(watch.some(s=>dist(s,h)<s.gun.range*.95)){
        z.firstActualRange??=w.t;z.actualArmed+=DT;if(h.y<g.y)z.actualArmedRear+=DT;
      }
    }
    const power=Math.hypot(h.cmd.thrust,h.cmd.strafe)>.12;
    if(power)z.thrust+=DT;else z.coast+=DT;
    if(h.y<g.y){
      z.behind+=DT;if(!power)z.cut+=DT;
      if(z.atRear===null){z.atRear=w.t;z.nearVAtRear=nearest;z.healthAtRear=g.body.hull;}
    }
    if(power&&!g.body.alive)z.exitBurn+=DT;
    if(h.y<g.y&&g.body.alive)z.engaged+=DT;
    z.fastest=Math.max(z.fastest,Math.hypot(h.vx,h.vy));
    z.minimum=Math.min(z.minimum,dist(h,g));
    const independent=independentFlight(h);
    step(w,g);sky.observe();flyFlares(w);
    record(w,h,independent,a.trace);births(a,existing,id);
    for(const b of existing)if(b.id>=id){
      if(b.by===h){
        z.shots++;z.firstShot??=w.t;
        if(!w.shots.includes(b)){z.instant++;if(g.hits.length!==old)z.touchShots++;}
      }else z[ids.get(b.by)+'Shots']++;
    }
    for(let j=e0;j<w.events.length;j++){
      const e=w.events[j];
      if(e.e==='beam')z[ids.get(w.ships[e.id])+'Shots']++;
      incoming(a,existing,e);scoreHit(a,z,j);
    }
    if(z.ownDamage+z.external>=240)z.first240??=w.t;
    if(z.ownDamage+z.external>=480)z.first480??=w.t;
    if(!g.body.alive){z.done??=w.t;z.pylon=1;}
    if(z.war&&w.t<=(z.done??1e5))z.warBefore=1;
    if(w.tick%250===0&&w.tick<=750){
      z['alive'+w.tick/50]=+h.alive;
      if(w.tick<=500)z['by'+w.tick/50]=z.war;
    }
    if(c.leave){
      if(z.done!=null&&w.t-z.done>=20-1e-7){z.a20=+h.alive;break;}
      if(z.done!=null&&z.a10===null&&w.t-z.done>=10-1e-7){z.a10=+h.alive;z.hurt10=h.taken;}
      if(h.alive&&h.y<=-35&&!g.body.alive)z.crossed??=w.t;
    }else if(h.alive&&h.y<=-35&&!g.body.alive){
      z.exit=w.t;z.out=+(w.tick<=Math.round((c.wait+26)/DT));z.late=1;
      z.passedAtPlane=+(w.t-(z.reachedStart??0)<=26+1e-7);break;
    }
  }
  z.t=w.t;z.active=Math.max(0,w.t-c.wait);z.alive=+h.alive;z.dead=+(!h.alive&&!c.empty);z.damage=h.taken;
  z.hits=g.hits.length;z.first=g.hits[0]??null;z.personal=+(z.out&&z.hits>=g.need);
  z.shielded=g.friendly-log.extraStopped;z.missiles=w.flares.length;
  z.blost=B.filter(s=>!s.alive).length;z.elost=E.filter(s=>!s.alive).length;
  verify(z,'b',z.blost);verify(z,'e',z.elost);verify(z,'p',z.dead);
  if(z.ownDamage!==z.hits*24||z.external+z.ownDamage!==(c.hp??240)-g.body.hull)throw Error('Pylon audit');
  if(w.friends!=='game'||w.heals!=='all'||w.bump!=='game'||w.wrecks!=='soft')throw Error('World switches');
  if(z.hits+z.guardHits>z.shots||log.heard>z.shots)throw Error('Emission count');
  const row={...z,...log,...a.trace.fields};
  return stride?{row,frames,seed,centre:a.centre,rock:a.A.rock}:row;
}

