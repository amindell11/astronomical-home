import {createWorld,dist,step,foes,clearLine,DT,headingOf,rng,rocksNear} from '../../petri/core.mjs';
import {scatter,installGoal} from '../dipole.mjs';
import {resolve,install} from '../collar.mjs';
import {attach,minds} from './agents.mjs';
import {repel} from './field.mjs';
import {retire} from './wreck.mjs';
import {before,transfer} from './pulse.mjs';

export const factions=['bastion','shoal','veil'];
export const defaults={crew:'bastion',N:4,model:'BulwarkMinion',gun:'LightLasers',density:.35,aimLoose:1.8,
  armor:50000,kick:80,mu:.25,depth:3,shape:'disk',push:9,life:6.5,snap:3.5,ropeLength:9,latch:5.3,
  stretch:2,pullGain:3,pull:17,pullLead:1.5,stand:20,glide:15,shotLead:1.5};
export const common={outer:17,field:16,radial:true,maxForce:80000,snap:1.5,life:120};
export function roster(cfg){
  return [['rival','BulwarkRival','LightLasers'],...Array(cfg.N).fill(['minion',cfg.model,cfg.gun])];
}
const stat=()=>({shots:0,hullShots:0,gunX:0,gunY:0,ropeX:0,ropeY:0,fieldX:0,fieldY:0,strays:0,ties:0,contacts:0,active:0,work:0});
export function setup(w,cfg){
  const mixed=cfg.crew==='both';
  const h=w.hero;
  scatter(w,{bot:'test',x:cfg.x??(mixed?0:28),y:cfg.y??(mixed?-29:-25)});
  const c=w.cargo;
  w.recovery=installGoal(w,-50);
  if(w.home.x!==50||w.recovery.x!==-50)throw Error('Receiver layout changed');
  w.goals={bastion:w.home,shoal:mixed?w.recovery:w.home,veil:w.home};
  if(mixed)w.recovery={x:0,y:50,r:5};
  if(mixed&&cfg.clusters) {
    const random=rng(w.seed*5981+503),placed=[h,c];
    for(const s of foes(w))if(s!==c){
      const side=s.crew==='bastion'?-1:1;
      let tries=0;
      do{
        const a=(random()-.5)*(tries>30?2:1.25),r=17+6*random();
        s.x=side*r*Math.cos(a);s.y=r*Math.sin(a);s.yaw=headingOf(-s.x,-s.y);
        if(++tries>200)throw Error('Mixed setup overlap');
      }while(placed.some(o=>dist(o,s)<o.d.radius+s.d.radius+.5)||rocksNear(w,s,s.d.radius+.5).length);
      placed.push(s);
    }
  }
  if(cfg.outer&&!cfg.clusters){
    const rand=rng(w.seed*7919+91),rows=foes(w).filter(s=>s!==c),occupants=[h,c];
    const offset=rand()*Math.PI*2;
    for(let i=0;i<rows.length;i++){
      const s=rows[i];let tries=0;
      do{
        const a=offset+2*Math.PI*i/rows.length+(rand()-.5)*(tries<12?.62:3);
        const r=cfg.outer+rand()*6;
        s.x=r*Math.cos(a);s.y=r*Math.sin(a);s.yaw=headingOf(-s.x,-s.y);
        if(++tries>150)throw Error('No clear launch');
      }while(occupants.some(q=>dist(s,q)<s.d.radius+q.d.radius+.5)||rocksNear(w,s,s.d.radius+.5).length);
      occupants.push(s);
    }
  }
  if(cfg.plate)c.d={...c.d,radius:cfg.plate,inertia:c.d.mass*cfg.plate**2/2};
  w.hullsStopShots=true;
  if(cfg.armor>0) {
    c.hull=cfg.armor;c.shield=0;
    c.d={...c.d,hull:cfg.armor,shield:0,regenRate:0};
  }
  w.metrics=Object.fromEntries([...factions,'blue'].map(f=>[f,stat()]));
  w.factions=mixed?['bastion','shoal']:[cfg.crew];
  if(cfg.shape)install(w,cfg);
  for(const s of foes(w))if(s!==c){
    if(cfg.crewArmor){
      s.hull=cfg.crewArmor;s.d={...s.d,hull:cfg.crewArmor};
    }
    s.crew=mixed?((s.id%2===0)!==!!cfg.swap?'bastion':'shoal'):cfg.crew;
    if(s.crew==='shoal'&&cfg.preTie!==false&&clearLine(w,s,c))attach(w,s,cfg);
  }
  w.wrecks=[];
  w.summary={gunDeaths:0,foreignKills:0,gunCross:0,returnFire:0,wreckContacts:0,latched:0,inherit:0,loaded:0,cross:0,crossHits:0,heroShots:0,rockHits:0,snaps:0,breaks:0,expired:0,contactDamage:0,firstCross:null,peakTension:0,earlyBreaks:0,lastBreak:null};
  w.intent=minds(cfg);
}

export function create(cfg){
  const w=createWorld({seed:cfg.seed,team:roster(cfg),density:cfg.density,aimLoose:cfg.aimLoose,heroGun:cfg.heroGun??'Lasers'});
  setup(w,cfg);
  return w;
}
export function plan(w,cfg){
  const crew=foes(w).filter(s=>s!==w.cargo);
  w.intent.act(w,crew);
  if(cfg.field&&!cfg.noField)repel(w,w.wrecks.length?[...crew,...w.wrecks]:crew,cfg);
  return {...before(w),ropes:w.tethers.slice(),vx:w.cargo.vx,vy:w.cargo.vy};
}
export function settle(w,snap,cfg){
  const c=w.cargo;
  transfer(w,snap,cfg);
  const touches=cfg.shape?resolve(w,cfg):new Set(w.ships.filter(s=>s!==c&&s.alive&&dist(s,c)<s.d.radius+c.d.radius+.005).map(s=>s.id));
  for(const id of touches){
    const a=w.ships[id];
    if(a.origin)w.summary.wreckContacts++;
    else w.metrics[a.crew??'blue'].contacts++;
  }
  for(const a of snap.ropes) {
    const z=w.metrics[a.a.crew??a.a.origin??'blue'];
    if(w.tethers.includes(a)){
      z.ropeX-=a.a.pullX*a.a.d.mass*DT;z.ropeY-=a.a.pullY*a.a.d.mass*DT;
      if(a.pull>0)z.active++;
      w.summary.peakTension=Math.max(w.summary.peakTension,a.pull);
    }else{
      w.summary.snaps++;
      if(a.left<=0)w.summary.expired++;
      else if(a.a.alive&&a.b.alive){
        w.summary.breaks++;w.summary.lastBreak=w.t;
        if(w.t<2)w.summary.earlyBreaks++;
      }
    }
  }
  for(let i=snap.events;i<w.events.length;i++){
    const e=w.events[i];
    if(e.e==='kill'&&w.ships[e.id]?.crew&&w.ships[e.by]?.crew&&w.ships[e.id].crew!==w.ships[e.by].crew)w.summary.foreignKills++;
    if(e.e!=='hit')continue;
    const s=w.ships[e.id],b=w.ships[e.by];
    if(e.by===-1){w.summary.rockHits++;continue;}
    if(e.by===0&&s!==c)w.summary.heroShots++;
    if(s===c&&e.dmg!==b.gun.dmg)w.summary.contactDamage+=e.dmg;
    if(b.crew&&s.crew&&b.crew!==s.crew){
      w.summary.cross+=e.dmg;w.summary.crossHits++;
      w.summary.firstCross??=e.t;
    }
  }
  if(cfg.death&&cfg.death!=='vanish')retire(w,cfg,snap);
  if(!c.alive)return 'wreck';
  if(!w.hero.alive)return 'death';
  if(w.factions.length===1&&dist(w.recovery,c)<=w.recovery.r)return 'blue';
  for(const f of w.factions)if(dist(w.goals[f],c)<=w.goals[f].r)return f;
  return null;
}
export function frame(w) {
  return {t:w.t,s:w.ships.map(s=>s.alive?[s.x,s.y,s.yaw,+s.cmd.fire,s.hull,s.shield,s.vx,s.vy]:null),
    beams:w.emitters?.map(a=>[a.s.id,a.force]),ropes:w.tethers.map(r=>[r.a.id,r.b.id,r.pull]),shots:w.shots.map(b=>[b.x,b.y,b.by.id])};
}

