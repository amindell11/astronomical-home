import {createWorld,makeShip,rng,dist,foes,headingOf,rocksNear,tether,DT,hurt,clearLine} from '../../petri/core.mjs';
import {reinforce} from '../../petri/more.mjs';
import {before,transfer} from '../r2/pulse.mjs';
import {crosses} from '../r3/hinge.mjs';
import {trimSample} from '../sight.mjs';
import {light} from './rays.mjs';
import {apply} from './trawl.mjs';

export const defaults={brain:'shade',N:5,density:.47,aimLoose:1.8,gun:.35,kick:60,hold:2,gap:2,add:2,ring:55,
  x:15,y:9,rock:5,deck:6,hatches:10,deckY:0,slab:0,heat:1.4,tow:true,coat:0,
  step:7,sun:1,gunWeight:3,spread:.065,blur:.56,focus:1,cloud:.04,heroX:-15,heroY:-6,podY:-10,
  speed:12,drag:.3,after:32,warm:10,delay:.3,error:5,input:.10,bot:'straight',lethal:false,law:'all'};
export const roster=c=>({faction:'bastion',minions:c.N-1,rivals:1});
export function create(seed,c){
  const w=createWorld({seed,team:roster(c),range:55,density:c.density,aimLoose:c.aimLoose});
  init(w,c);return w;
}

function passive(w,rank,x,y,r,m,hp,side=2){
  const s=makeShip(w,w.ships.length,side,rank,'Vanguard','Lasers',x,y,0);
  s.d={...s.d,mass:m,radius:r,inertia:.5*m*r*r,hull:hp,shield:0,regenRate:0};s.hull=hp;s.shield=0;
  s.fixture=true;w.ships.push(s);return s;
}
function map(w,c){
  rocksNear(w,{x:0,y:0},86);
  for(const [k,v] of w.cells)w.cells.set(k,v.filter(o=>Math.abs(o.x)>31+o.r||Math.abs(o.y)>25+o.r));
  w.piers=[-1,1].map(i=>({x:i*c.x,y:c.y,r:c.rock}));
  for(const o of w.piers){
    const k=Math.floor(o.x/14)+','+Math.floor(o.y/14);
    if(!w.cells.has(k))w.cells.set(k,[]);
    w.cells.get(k).push(o);
  }
}

function suit(s){s.known=null;s.mark=null;s.threat=0;s.intent=null;}
export function init(w,c){
  const random=rng(w.seed*3571+73),h=w.hero;
  w.hullsStopShots=true;w.config=c;
  map(w,c);
  w.hatches=Array.from({length:c.hatches},(_,i)=>({x:(2*(i+.5)/c.hatches-1)*c.deck,y:c.deckY,r:0,weight:1}));
  const start=foes(w);
  const spacing=(c.startSpan??15)/c.N;
  for(const [i,s] of start.entries()){
    s.x=(i-(c.N-1)*.5)*spacing+(random()-.5)*.55;
    s.y=4+(random()-.5)*3.3+(c.startDepth??0);
    if(c.scatter){
      let tries=0;
      do{
        s.x=(2*random()-1)*c.scatter;s.y=1+17*random();
        if(++tries>120)throw Error('No clear approach');
      }while(rocksNear(w,s,s.d.radius+.8).length||start.slice(0,i).some(q=>dist(q,s)<s.d.radius+q.d.radius+.5)||
        Math.hypot(s.x,s.y+.75)<3.5||c.slab&&Math.hypot(s.x-(c.slabX??-7),s.y-(c.slabY??11))<s.d.radius+c.slab+.5||
        c.reserve&&Math.abs(s.y-13)<5&&Math.abs(s.x)<11.5);
    }
    s.yaw=headingOf(random()-.5,1);suit(s);
  }
  w.facing=start[0];w.captain=start[0];w.cargo=passive(w,'deck',0,-.75,1.12,1e12,1e8,1);
  h.x=c.heroX;h.y=c.heroY;h.yaw=headingOf(1,0);
  h.gun.dmg*=c.gun;
  if(!c.lethal){h.d={...h.d,hull:1e6};h.hull=1e6;}
  if(c.tow){
    const p=passive(w,'lifeboat',c.podX??c.heroX,c.podY,c.podR??1,c.podM??215,c.boatHull??150);
    p.ward=true;w.boat=p;
    if(c.trawl){w.trawl={};p.loose=true;}
    else w.cable=tether(w,h,p,{len:4.1,min:4.1,reel:0,snap:1e6,seconds:1e6,stiffness:4600,damping:1470,maxForce:15500});
  }
  if(c.slab){
    w.slab=passive(w,'ballast',c.slabX??-7,c.slabY??11,c.slab,c.slabMass??800,1e5);
    w.slab.loose=true;
  }
  w.metrics={blue:{shots:0,hullShots:0,gunX:0,gunY:0}};
  w.log={falls:0,wards:0,kills:0,arrivals:0,hitCaptain:0,received:0,shots:0,shotsOnTow:0,bruises:0,rockPush:0,rescuePush:0};
  w.briefing={t:-1e4,x:0,y:0,vx:0,vy:0,yaw:0,yawRate:0};
  w.more=reinforce(w,'bastion',{keep:c.hold,gap:c.gap,size:c.add,ring:c.ring,max:c.max??Infinity});
  w.startAt=w.tick;w.losses=[];w.bodies=[];
}

export function live(w){return w.ships.filter(s=>s.alive&&s.side===1&&!s.fixture);}
export function blockers(w){
  return [...w.piers,...w.ships.filter(s=>s.alive&&s!==w.cargo&&s!==w.hero)];
}

export function seeing(w,a,b){
  if(dist(a,b)>70||!clearLine(w,a,b))return false;
  for(const o of w.ships){
    if(!o.alive||o===a||o===b||o===w.hero||o.side!==2)continue;
    if(crosses(a.x,a.y,b.x,b.y,{x:o.x,y:o.y,r:o.d.radius}))return false;
  }
  return true;
}
export function prepare(w,c,act){
  const n=w.ships.length;
  w.more();
  if(w.ships.length>n){w.log.arrivals++;for(const s of w.ships.slice(n))suit(s);}
  const crew=live(w);
  act(w,crew);
  if(c.mute)for(const s of crew)s.cmd.fire=false;
  if(c.trawl){
    apply(w,c);
    for(const s of crew)if(s.stallUntil>w.t){s.cmd.thrust=0;s.cmd.strafe=0;}
  }
  if(!c.trawl&&c.release&&w.boat&&w.hero.surge>0&&w.tethers.includes(w.cable)){
    w.tethers=w.tethers.filter(r=>r!==w.cable);
    w.events.push({t:w.t,e:'snap',id:w.boat.id,by:w.hero.id});
  }
  return before(w);
}
export function fall(w,s,c){
  if(s.side!==1||s===w.cargo)return;
  const rescue=s.rank==='rival';
  w.log.falls++;if(rescue)w.log.wards++;
  w.losses.push({tick:w.tick,id:s.id,x:s.x,y:s.y,rescue});
  s.side=2;s.fixture=true;s.loose=true;s.seen.length=0;
  s.ward=rescue;s.rank=rescue?'disabled':'wreck';
  if(!rescue&&c.remove)return;
  const hp=rescue?160:60;
  s.alive=true;s.hull=hp;s.shield=0;s.d={...s.d,shield:0,regenRate:0,hull:hp};
  s.cmd={thrust:0,strafe:0,yaw:0,fire:false};s.sinceHit=0;
  s.failedAt=w.t;s.fallenX=s.x;s.fallenY=s.y;
}
export function finish(w,pre,c){
  if(c.inertRock){
    const hub=w.cargo;
    w.cargo=w.slab;
    transfer(w,pre,{...c,inert:true});
    w.cargo=hub;
  }else transfer(w,pre,c);
  if(!c.trawl&&w.boat&&!w.boat.loose&&!w.tethers.includes(w.cable)){
    w.boat.loose=true;w.lostCable=w.t;
  }
  for(let i=pre.events;i<w.events.length;i++){
    const e=w.events[i],s=w.ships[e.id];
    if(e.e==='kill'&&s.side===1&&!s.fixture){
      if(e.by===0)w.log.kills++;
      fall(w,s,c);
    }
    if(e.e==='hit'&&s===w.boat&&e.by>0)w.log.shotsOnTow+=e.dmg;
  }
  if(c.flare){
    const B=blockers(w);
    for(const q of w.ships)if(q.alive&&q.ward){
      q.sun=light(w,q,[...B,w.hero]);
      q.heat=(q.heat??0)+q.sun*DT;
      const damage=(q.scorch??0)+Math.max(0,q.sun-(c.cooling??0))*c.flare*DT;
      q.scorch=damage;
      if(damage>=1){hurt(w,q,1,null);q.scorch--;}
    }
  }
  w.cargo.seen.length=0;
  for(const s of live(w)){
    trimSample(w,s);
    const last=s.seen.at(-1);
    if(last&&Math.abs(w.t-last.t-DT)<1e-6&&(!seeing(w,s,last)||w.hero.cloaked)){
      s.seen.pop();s.seesFoe=false;
    }
  }
}

