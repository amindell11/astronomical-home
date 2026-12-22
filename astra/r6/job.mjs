import {pathToFileURL} from 'node:url';
import {DT,makeShip,aimYaw,clamp,clearLine,dist,headingOf,lead,rng,wrap,foes} from '../../petri/core.mjs';
import {ring26} from '../../opus/r4/hands.mjs';
import {HANDS,brush} from '../../opus/r4/why.mjs';
import {late} from '../../opus/r3/pilots.mjs';
import {drive} from '../r3/aim.mjs';
import {capture} from '../r5/sector.mjs';
import {scene} from './point.mjs';
import {step} from './shot-step.mjs';
import {countDamage,costs,verify} from './damage.mjs';
import {open} from './writers.mjs';

const sides={0:'p',1:'b'};
export function visible(w,h,g){
  if(!clearLine(w,h,g))return false;
  const x=g.x-h.x,y=g.y-h.y,L=Math.hypot(x,y);
  if(L<=g.r)return true;
  for(const s of w.ships){
    if(s===h||s===g.body||!s.alive)continue;
    const u=clamp(((s.x-h.x)*x+(s.y-h.y)*y)/L,0,L-g.r);
    if(Math.hypot(s.x-h.x-u*x/L,s.y-h.y-u*y/L)<s.d.radius)return false;
  }
  return true;
}

// The same tracking error and heat discipline as ring26. A static target never needs a velocity estimate.
export function aimHatch(w,g,hands){
  const rand=rng(w.seed*5381+9);
  let lost=hands.see,on=0,wx=0;
  return h=>{
    const off=Math.abs(wrap(headingOf(g.x-h.x,g.y-h.y)-h.yaw));
    if((off>1.571||dist(h,g)>48)&&on>0){lost=hands.lose;on=0;}
    if(lost>0)lost-=DT;else on+=DT;
    wx+=-wx*DT/.5+Math.sqrt(2*DT/.5)*rand.gauss();
    const t=lead(h,g,h.gun.speed),err=hands.start+(hands.wander-hands.start)*Math.min(1,on/hands.tighten);
    const yaw=lost>0?headingOf(g.x-h.x,g.y-h.y):headingOf(t.x-h.x,t.y-h.y)+wx*Math.PI/180*err;
    h.cmd.yaw=aimYaw(h,yaw);
    h.cmd.fire=lost<=0&&h.gun.heatNow<84&&dist(h,g)<h.gun.range*.92&&Math.abs(wrap(yaw-h.yaw))<.09&&clearLine(w,h,g);
  };
}
function go(h,x,y,c){
  const dx=x-h.x,dy=y-h.y,d=Math.hypot(dx,dy)||1;
  const f=Math.min(c.speed/d,c.k);
  drive(h,f*dx,f*dy);
}
function controls(w,g,side,c,z){
  const hands=HANDS[c.hands],aim=aimHatch(w,g,hands),combat=ring26(w,{hands});
  const home={x:w.hero.x,y:w.hero.y};
  let attacking=['fight','pick'].includes(c.pilot),past=false,clearSince=null,charge=false;
  const raw={act(w,h){
    const free=visible(w,h,g);
    if(free){z.available+=DT;z.initial??=w.t;clearSince??=w.t;}
    else clearSince=null;
    if(g.hits.length>=g.need){
      go(h,side*c.exit,-52,c);
      h.cmd.yaw=aimYaw(h,headingOf(side*c.exit-h.x,-52-h.y));h.cmd.fire=false;
      return;
    }
    if(attacking){
      const alive=foes(w).length;
      if(alive&&!(c.pilot==='pick'&&alive<4&&free)){combat.act(w,h);return;}
      z.finishedFight=w.t;attacking=false;charge=true;
    }
    if(c.pilot==='around'&&h.y<=c.corner)past=true;
    if(c.pilot==='stare'&&free&&w.t>=c.minHold&&w.t-clearSince>=c.seeGap-1e-8){
      charge=true;z.firstWindow??=w.t;
    }
    if(c.pilot==='around'){
      go(h,past?g.x:side*c.edge,past?g.y-Math.abs(c.stop):c.corner-3,c);
    }else if(c.pilot==='stare'&&!charge||c.pilot==='still'||c.waitOnly)go(h,home.x,home.y,c);
    else go(h,g.x,g.y+c.stop,c);
    aim(h);
    if(c.pilot==='stare'){
      h.cmd.fire=h.cmd.fire&&charge&&(c.fireAfter||free);
    }
    if(c.pilot==='around'&&c.back&&h.y>c.turn){
      h.cmd.yaw=aimYaw(h,0);h.cmd.fire=false;
    }
    if(c.waitClear&&!free)h.cmd.fire=false;
  }};
  return brush(late(raw),5);
}

export function strongpoint(w){
  const q=makeShip(w,w.ships.length,2,'station','BulwarkRival','LightLasers',0,-4.5,0);
  q.d={...q.d,mass:1e12,radius:4.5,hull:240,shield:0,regenRate:0};
  q.fixture=q.ward=true;q.hull=240;q.shield=0;
  w.ships.push(q);
  return {x:0,y:-4.5,vx:0,vy:0,r:4.5,hits:[],need:10,body:q,friendly:0};
}

export function job(seed,options={},stride=0){
  const c={hands:'typical',pilot:'stare',range:24,lifetime:'flight',edge:12,exit:12,stop:5,
    k:1.45,speed:19,corner:2,turn:4,seeGap:.1,minHold:.5,cap:45,mirror:seed%2===0,...options};
  const {A,sky}=scene(seed,c),{w,B}=A,h=w.hero,side=c.mirror?1:-1;
  h.gun.dmg=24;
  const goal=c.pylon?strongpoint(w):{x:5.4*side,y:0,vx:0,vy:0,r:1.2,hits:[],need:3};
  if(c.pylon){
    A.hatches.length=0;
    h.yaw=headingOf(goal.x-h.x,goal.y-h.y);
  }
  if(c.noB)for(const s of B)s.alive=false;
  if(c.noWreck)w.prize.alive=false;
  const z={seed,side,out:0,outLate:0,alive:0,dead:0,exit:null,done:null,first:null,firstShot:null,
    initial:null,firstWindow:null,finishedFight:null,deadlineHits:0,hits:0,shots:0,near:1e4,fromFront:0,guardHits:0,
    guardKills:0,bLoss:0,damage:0,t:0,available:0,paid:0,shielded:0,clipped:0,...costs(['b','p'])};
  const pilot=controls(w,goal,side,c,z),frames=[];
  for(let i=0;i<Math.round(c.cap/DT)&&h.alive;i++){
    pilot.act(w,h);sky.act();
    if(c.mute)for(const s of B)s.cmd.fire=false;
    if(c.watch)c.watch(A,goal,sky);
    const n0=w.events.length,flight=w.shots,seq=w.shotId,hits=goal.hits.length;
    const clear=visible(w,h,goal);
    if(stride&&i%stride===0)frames.push({...capture(A),clear,hits});
    step(w,goal);sky.observe();
    if(goal.hits.length>hits&&h.y>=0)z.fromFront++;
    if(goal.hits.length>=goal.need&&z.done===null)z.done=w.t;
    for(const b of flight)if(b.id>=seq&&b.by===h){
      z.shots++;z.firstShot??=w.t;
      if(!clear)z.shielded++;
    }
    for(let j=n0;j<w.events.length;j++){
      const e=w.events[j];
      countDamage(w,j,z,sides);
      if(e.by===h.id&&w.ships[e.id]?.side===1){
        if(e.e==='hit')z.guardHits++;
        if(e.e==='kill')z.guardKills++;
      }
    }
    if(B.some(q=>q.alive&&dist(q,h)<q.d.radius+h.d.radius+.03))z.clipped=1;
    z.near=Math.min(z.near,dist(h,goal));
    if(w.tick<=1300){z.deadlineHits=goal.hits.length;z.paid=h.taken;}
    if(h.alive&&h.y<=-35&&goal.hits.length>=goal.need){
      z.outLate=1;z.out=+(w.tick<=1300);z.exit=w.t;break;
    }
  }
  z.t=w.t;z.hits=goal.hits.length;z.first=goal.hits[0]??null;z.damage=h.taken;
  z.alive=+h.alive;z.dead=+!h.alive;
  z.bLoss=c.noB?0:B.filter(q=>!q.alive).length;
  if(c.pylon&&(Math.abs(goal.body.hull-240+24*z.hits)>1e-6||dist(goal.body,goal)>1e-5))throw Error('Pylon state');
  verify(z,'b',z.bLoss);verify(z,'p',z.dead);
  if(h.gun.dmg!==24||z.hits+z.guardHits>z.shots)throw Error('Shot count');
  if(c.finish)c.finish(A,goal);
  return stride?{seed,c,row:z,frames,goal}:z;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name,b,n,raw,extra='{}']=process.argv.slice(2),base=+b,count=+n,c=JSON.parse(extra);
  const arms=Object.fromEntries(['typical','best10'].flatMap(hands=>Object.entries(JSON.parse(raw)).map(([k,v])=>[hands+'_'+k,{...v,hands}])));
  const file=open(name,base,count,arms,c);
  for(let i=0;i<count;i++){
    for(const [variant,o]of Object.entries(arms))file.append({variant,...job(base+i,{...c,...o})});
    console.log(base+i);
  }
  file.close();
}
