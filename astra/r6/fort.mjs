import {pathToFileURL} from 'node:url';
import {DT,step,clamp,dist} from '../../petri/core.mjs';
import {wall} from '../r5/wall.mjs';
import {plan,settle,capture} from '../r5/sector.mjs';
import {settings} from '../r4/shared.mjs';
import {add,blocked,rays} from '../r4/rays.mjs';
import {open} from './writers.mjs';
import {wire} from './crews.mjs';
import {cause,costs,countDamage,verify,physics} from './damage.mjs';

const sides={1:'b',3:'s'};
const range=o=>Math.hypot(o.x-clamp(o.x,-6,6),o.y);
function crossed(s,b){
  const dx=-b.vx*DT,dy=-b.vy*DT,x=b.x-s.x,y=b.y-s.y;
  const t=clamp(-(x*dx+y*dy)/(dx*dx+dy*dy),0,1);
  return Math.hypot(x+t*dx,y+t*dy)<s.d.radius;
}
function install(A,mode,c){
  const {w,B,S}=A;
  const previous=A.brains[1];
  A.hatches=A.deck;
  A.crews=[{name:'shoal',team:S,brain:{act(w,group){
    previous.act(w,group);
    w.prize.loose=!w.tethers.some(r=>r.b===w.prize);
  }}},{name:'bastion',team:B,brain:A.brains[0]}];
  return wire(A,mode,c);
}
function prior(A){
  const {w}=A;
  A.prior={t:w.t,n:w.events.length,flight:w.shots,seq:w.shotId,x:w.prize.x,y:w.prize.y,
    B:A.B.map(o=>[o.seen.length,o.seesFoe])};
}
function exposed(A,z,lines,dt){
  const {w,B,S,deck}=A;
  const live=B.filter(s=>s.alive);
  let sun=0,credit=0;
  for(const l of lines){
    let v=add(blocked(l,A.rock),blocked(l,w.prize),l);
    const before=Math.min(.9,v);
    for(const q of live)v=add(v,blocked(l,q),l);
    sun+=Math.min(.9,v);
    credit+=Math.min(.9,v)-before;
  }
  const shade=sun/deck.length,extra=credit/deck.length;
  z.cover+=shade*dt;z.added+=extra*dt;
  if(w.t<10-1e-8){z.startShade+=shade*dt;z.startAdded+=extra*dt;}
  if(w.t>=30-1e-8)z.endShade+=shade*dt;
  for(const q of live){
    z.lifetime+=dt;
    if(range(q)<=8)z.post+=dt;
    z.maxAway=Math.max(z.maxAway,range(q));
    if(q.mark?.body===w.prize)z.push+=dt;
    if(q.seesFoe)z.visible+=dt;
  }
  for(const q of S){
    if(!q.alive)continue;
    const obstacles=[w.prize,A.rock,...S.filter(t=>t.alive&&t!==q)];
    const {lines}=rays({hatches:deck,ships:[]},{...settings,sun:0},{x:q.x,y:q.y,yaw:q.yaw,age:0});
    for(const l of lines){
      let v=0;
      for(const o of obstacles)v=add(v,blocked(l,o),l);
      const before=v;
      for(const o of live)v=add(v,blocked(l,o),l);
      z.risk+=l.weight*dt/10;
      z.bare+=l.weight*(1-v)*dt/10;
      z.screened+=l.weight*(v-before)*dt/10;
    }
  }
}
function record(A,sky,s,t){
  const foe=sky?sky.target(s)?.id:A.seen[0]?.id;
  const assigned=foe===t.id;
  const contact=sky?sky.contacts(s).find(p=>p.id===t.id):null;
  return {tick:A.w.tick,x:s.x,y:s.y,vx:s.vx,vy:s.vy,focus:+assigned,recognizes:+(sky?!!contact&&contact.age<3:assigned&&s.known&&A.w.t-s.known.t<3||false),
    line:+(sky?!!s.gunSources?.includes(t.id):assigned&&s.threat>.002),
    seen:+(sky?!!contact?.visible:assigned&&s.seesFoe),aware:+(s.threat>.02),
    home:+(range(s)<=8),marks:+!!s.mark?.body};
}
export function defend(seed,mode='all',rules='old',opts={},stride=0){
  const {seconds=60,quiet=false,noS=false,witness,...brain}=opts;
  const A=wall(seed,{noS,quiet}),{w,B,S}=A;
  physics(w,rules);
  const sky=mode==='old'?null:install(A,mode,brain);
  const lines=rays({hatches:A.deck,ships:[]},settings,null).lines;
  const z={seed,bLoss:0,sLoss:0,bGone:null,firstLoss:null,bLoss10:0,bLoss20:0,bLoss40:0,
    atPost:0,firstPost:null,atPostGun:0,repeat:0,lastGuard:null,killOnSameSpot:0,
    bShots:0,sShots:0,focused:0,recognizes:0,inRay:0,direct:0,danger:0,near:0,assigned:0,
    active:0,tracks:0,multiple:0,rays:0,planMany:0,plans:0,
    lifetime:0,post:0,maxAway:0,push:0,visible:0,cover:0,added:0,startShade:0,startAdded:0,endShade:0,
    risk:0,screened:0,bare:0,claimed:0,firstTow:null,firstHit:null,hullPath:0,
    ...costs(['b','s']),short:0,withdraw:0,fromHit:0,exposureLoss:0};
  const frames=[],sent=new WeakMap(),deaths=[];
  for(let i=0;i<Math.round(seconds/DT);i++){
    if(sky){
      w.prize.loose=!w.tethers.some(r=>r.b===w.prize);
      sky.act();prior(A);
    }else plan(A);
    if(witness)witness.watch(A,sky);
    if(i%5===0)exposed(A,z,lines,5*DT);
    if(stride&&i%stride===0)frames.push(capture(A));
    const crew=B.filter(q=>q.alive),launch=new Map();
    for(const s of crew){
      z.active++;
      const n=sky?sky.contacts(s).filter(p=>p.visible).length:+!!s.seesFoe;
      z.tracks+=n;if(n>1)z.multiple++;
      if((i+s.id*2)%settings.step===0){
        if(s.usefulShare<1){
          z.short++;z.exposureLoss+=1-s.usefulShare;
          if(s.mark?.future>s.usefulShare)z.withdraw++;
          if(s.mark?.body)z.fromHit++;
        }
        const k=mode==='today'?0:sky?s.gunSources.length:+(s.threat>.002);
        z.plans++;z.rays+=k;z.planMany+=+(k>=2);
      }
    }
    for(const q of S)if(q.alive&&q.cmd.fire){
      const contacts=new Map();
      for(const s of crew)contacts.set(s.id,record(A,sky,s,q));
      launch.set(q.id,contacts);
    }
    step(w);settle(A);
    if(sky)sky.observe();
    const fired=A.prior.flight;
    for(const b of fired)if(b.id>=A.prior.seq&&b.by.side===3){
      const q=launch.get(b.by.id);
      if(!q)throw Error('No fire decision');
      sent.set(b,q);
    }
    if(z.firstTow===null&&w.tethers.some(r=>r.b===w.prize))z.firstTow=w.t;
    for(let j=A.prior.n;j<w.events.length;j++){
      const e=w.events[j],q=w.ships[e.id];
      countDamage(w,j,z,sides);
      if(e.e!=='hit'||q.side!==1)continue;
      z.firstHit??=w.t;
      if(w.events[j+1]?.e!=='kill')continue;
      z.firstLoss??=w.t;
      const onPost=range(q)<=8;
      if(onPost){z.atPost++;z.firstPost??=w.t;}
      const k=cause(w,e);
      const prior=deaths.filter(o=>o.side===1);
      if(prior.length){
        const p=prior.at(-1);
        if(dist(p,q)<3.2)z.repeat++;
        if(prior.some(p=>dist(p,q)<3.2))z.killOnSameSpot++;
      }
      const death={t:w.t,side:1,id:q.id,by:e.by,x:q.x,y:q.y,via:k};
      if(k==='Gun'){
        const path=fired.filter(b=>b.by.id===e.by&&b.left>0&&!w.shots.includes(b)&&crossed(q,b));
        if(path.length!==1)throw Error('Ambiguous projectile at '+seed+' '+w.t);
        const view=sent.get(path[0]).get(q.id);
        z.focused+=view.focus;z.recognizes+=view.recognizes;z.inRay+=view.line;
        z.direct+=view.seen;z.danger+=view.aware;z.near+=view.home;z.assigned+=view.marks;
        if(onPost)z.atPostGun++;
        if(witness)witness.impact(q,path[0],view,w.tick);
        death.view=view;
      }
      deaths.push(death);
      if(deaths.length===B.length-1)z.lastGuard=w.t;
      if(deaths.length===B.length)z.bGone=w.t;
    }
    if([500,1000,2000].includes(w.tick))z['bLoss'+w.tick/50]=deaths.length;
  }
  z.bLoss=B.filter(q=>!q.alive).length;z.sLoss=noS?0:S.filter(q=>!q.alive).length;
  z.bShots=A.stats.bShots;z.sShots=A.stats.sShots;
  z.claimed=+(A.current==='pile');z.hullPath=A.stats.travel;
  verify(z,'b',z.bLoss);verify(z,'s',z.sLoss);
  return stride?{seed,mode,rules,frames,deaths,deck:A.deck,rock:A.rock,row:z}:z;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name,b,n,raw,rules='old',config='{}']=process.argv.slice(2),base=+b,count=+n,arms=JSON.parse(raw),common=JSON.parse(config);
  const file=open(name,base,count,arms,{rules,common});
  for(let i=0;i<count;i++){
    const report=[];
    for(const [variant,{mode='all',...opt}] of Object.entries(arms)){
      const z=defend(base+i,mode,rules,{...common,...opt});
      file.append({variant,...z});report.push([z.bLoss,z.bGunDead,z.sLoss,z.recognizes,z.atPostGun].join('/'));
    }
    console.log(base+i,...report);
  }
  file.close();
}
