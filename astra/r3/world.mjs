import {DT,makeShip,createWorld,foes,headingOf,rocksNear,rng,dist} from '../../petri/core.mjs';
import {reinforce} from '../../petri/more.mjs';
import {hinge,launch,settle,wipe} from './hinge.mjs';
import {steer,watch} from './aim.mjs';

export const defaults={n:4,R:11.4,r:4.25,m:170,drag:.7,angle:0,density:.5,aimLoose:1.8,
  kick:80,gun:.35,stand:23,law:'any',phi:0,reset:'keep',faction:'bastion',ring:55,N:3,
  leave:5,after:60,sign:1,delay:.3,aim:5,keys:true,interval:.1,off:35,roam:'duel'};

export function roster(c){
  return {faction:c.faction,minions:c.N-1,rivals:1};
}
function seat(w,s,cfg){
  s.sightings=[];s.known=null;
  s.law=cfg.law;s.phi=cfg.phi;
}
function recruit(w,rows,cfg){
  for(const s of rows)seat(w,s,cfg);
  w.cohorts.push(rows);
}
export function setup(w,cfg){
  const h=w.hero;
  w.drum=hinge(cfg);
  w.hullsStopShots=true;
  h.y=cfg.startY??-23;h.x=cfg.startX??0;
  const initial=foes(w);
  const cy=h.y;
  for(let j=1;rocksNear(w,h,h.d.radius+.1).length;j++){
    if(j>90)throw Error('Blocked pilot');
    h.y=cy-.4*j;
  }
  if(Math.hypot(h.x,h.y)<cfg.R+cfg.r+h.d.radius)throw Error('Start in wheel');
  h.gun.dmg*=cfg.gun;
  if(!cfg.lethal){h.d={...h.d,hull:1e6};h.hull=1e6;}
  const hub=makeShip(w,w.ships.length,1,'minion','BulwarkMinion','LightLasers',0,0,0);
  hub.d={...hub.d,hull:1e8,mass:1e12,radius:1.55};
  hub.hull=hub.d.hull;
  w.cargo=hub;w.pin={x:0,y:0,r:hub.d.radius};w.ships.push(hub);
  w.cohorts=[];
  recruit(w,initial,cfg);
  w.more=reinforce(w,cfg.faction,{ring:cfg.ring,keep:cfg.keep??2,gap:cfg.gap??2,size:cfg.size??2,max:cfg.max??Infinity});
  w.metrics={blue:{shots:0,hullShots:0,gunX:0,gunY:0}};
  w.log={fired:0,hit:0,push:0,returned:0,attempts:0,restore:0,wild:0,stray:0,deflect:0,deflected:0,
    bumps:0,bump:0,heroBumps:0,heroBump:0,deadSquads:0,clears:0,resets:0,added:0};
  w.died=[];w.face=0;
}

export function world(seed,c){
  const w=createWorld({seed,density:c.density,aimLoose:c.aimLoose,range:c.ring,team:roster(c)});
  setup(w,c);
  return w;
}

export function beforeStep(w,c){
  const n=w.ships.length;
  w.more();
  if(w.ships.length>n){
    recruit(w,w.ships.slice(n),c);
    w.log.added++;
  }
  for(const s of w.ships)if(s.side===1&&s!==w.cargo&&s.alive)steer(w,s,c);
  return launch(w);
}

export function afterStep(w,pre,c){
  settle(w,pre,c);
  let lost=0;
  for(const group of w.cohorts)if(!group.done&&!group.some(s=>s.alive)){
    group.done=true;lost++;w.died.push(w.tick);
  }
  if(lost){
    w.log.deadSquads+=lost;
    const empty=w.cohorts.every(g=>g.done);
    if(empty)w.log.clears++;
    if(c.reset==='cohort'||(c.reset==='empty'&&empty)||c.reset==='name'){
      if(c.reset==='name'){
        w.face=w.drum.p.reduce((p,q)=>p.x>q.x?p:q).j;
      }else wipe(w.drum,c);
      w.log.resets++;
    }
  }
  w.cargo.seen.length=0;
  for(const s of w.ships)if(s.side===1&&s.alive&&s!==w.cargo)watch(w,s);
}

