import {pathToFileURL} from 'node:url';
import {SHIPS,DT,dist,headingOf,integrate,makeShip} from '../../petri/core.mjs';
import {press,apply} from '../r4/trawl.mjs';
import {scene} from './point.mjs';
import {capture} from '../r5/sector.mjs';
import {physics,costs,countDamage,verify} from './damage.mjs';
import {open} from './writers.mjs';

const sides={0:'p',1:'b'};
function inert(w,x,y,angle,r,mass){
  const q=makeShip(w,w.ships.length,2,'salvage','BulwarkRival','LightLasers',x,y,angle);
  q.fixture=true;q.loose=false;
  q.hull=1e6;q.shield=0;q.d={...q.d,hull:1e6,shield:0,regenRate:0,radius:r,mass};
  w.ships.push(q);return q;
}
function setup(seed,c){
  const side=seed%2===0?1:-1,x=5.4*side;
  const view={...c,hold:(c.quit?c.release-.3:c.until)/2,fixed:true,mirror:(c.other?-side:side)>0};
  const {A,act,sky}=scene(seed,view),{w,B}=A;
  physics(w,c.kind);
  if(c.noB)for(const s of B)s.alive=false;
  const startX=x+side*(c.outside??0);
  const kind=SHIPS[c.hull??'BulwarkRival'];
  const b=inert(w,startX,c.start,0,kind.radius,kind.mass);
  b.d={...kind,hull:1e6,shield:0,regenRate:0};
  const sender=inert(w,startX+side*12,c.start,headingOf(-side,0),1.2,800);
  const target={x,y:0};
  return {A,act,sky,target,b,sender,side};
}
function trawl(w,sender,b,target,k,c){
  const hero=w.hero;
  try{
    w.hero=sender;
    if(k===Math.round((c.release-.7)/DT))press(w,b);
    if(k===Math.round(c.release/DT))press(w,target);
    if(w.trawl.flight||w.trawl.cable)apply(w,c);
    if(w.trawl.id===b.id&&w.trawl.reason==='throw')b.loose=!c.fixedHull;
  }finally{w.hero=hero;}
}
export function relay(seed,options={},stride=0){
  const c={range:24,release:3.2,until:7,start:28,kind:'game',lifetime:'flight',...options};
  const {A,act,sky,target,b,sender,side}=setup(seed,c),{w,B}=A,h=w.hero;
  const z={seed,side,pass:0,clean:0,living:0,onLine:0,free:0,freeAt:null,firstTouch:null,touchBy:null,
    timed:0,threw:0,hurt:0,dead:0,release:null,initial:null,atDeck:null,offset:null,past:null,
    lastY:0,maxError:0,collision:0,guards:0,flow:0,unseen:0,opened:0,firstOpen:null,shots:0,
    bLoss:0,byDelivery:0,projectiles:0,...costs(['p','b'])};
  const frames=[];let free=null,clean=true,held=0;
  for(let k=0;k<Math.round(12/DT);k++){
    if(h.alive)act(k);
    trawl(w,sender,b,target,k,c);
    if(!free&&w.trawl.reason==='throw'&&w.trawl.id===b.id){
      free={x:b.x,y:b.y,vx:b.vx,vy:b.vy,yaw:b.yaw,yawRate:b.yawRate};
      z.initial=Math.hypot(b.vx,b.vy);z.release=w.t;z.threw=1;
    }
    sky.act();
    const crew=B.filter(o=>o.alive);
    if(h.alive&&!crew.some(s=>sky.contacts(s).some(p=>p.id===h.id&&p.visible)))z.unseen+=DT;
    const near=crew.filter(o=>o.y>0&&o.y<26&&Math.abs(o.x-target.x)<o.d.radius+b.d.radius);
    if(!near.length){
      held+=DT;z.flow+=DT;
      if(held>=.5-1e-7){z.opened=1;z.firstOpen??=w.t+DT-.5;}
    }else held=0;
    if(stride&&k%stride===0)frames.push({...capture(A),clean,free:free?[free.x,free.y]:null});
    const e0=w.events.length,seq=w.shotId,flight=w.shots,prev={x:b.x,y:b.y};
    sky.step();
    if(free){
      const fy=free.y,fx=free.x;
      integrate(free,0,0,0,b.d,DT);
      if(fy>=0&&free.y<0){
        const expected=fx+(free.x-fx)*fy/(fy-free.y);
        z.free=+(Math.abs(expected-target.x)<=h.d.radius);z.freeAt=w.t;
      }
      const err=dist(b,free);
      if(z.past===null){
        z.maxError=Math.max(z.maxError,err);
        if(clean&&err>1e-6){
          const others=w.ships.filter(o=>o.alive&&o!==b);
          const close=others.sort((a,q)=>(dist(a,b)-a.d.radius)-(dist(q,b)-q.d.radius))[0];
          z.touchBy=close&&dist(close,b)<b.d.radius+close.d.radius+.08?close.id:-1;
          z.firstTouch=w.t;z.collision=1;z.guards=+B.includes(close);clean=false;
        }
        if(prev.y>=0&&b.y<0&&z.atDeck===null){
          z.offset=prev.x+(b.x-prev.x)*prev.y/(prev.y-b.y)-target.x;
          z.atDeck=w.t;z.onLine=+(Math.abs(z.offset)<=h.d.radius);
        }
        if(b.y<=-b.d.radius){
          z.past=w.t;z.clean=+(clean&&z.onLine);z.living=+h.alive;
          z.pass=+(z.clean&&z.living);
          z.timed=+(z.onLine&&z.living);
        }
      }
    }
    for(const bullet of flight)if(bullet.id>=seq&&bullet.by===h)z.shots++;
    for(let j=e0;j<w.events.length;j++){
      const e=w.events[j];countDamage(w,j,z,sides);
      if(e.e==='kill'&&e.by===b.id&&w.ships[e.id].side===1)z.byDelivery++;
      if(e.e==='hit'&&e.id===b.id&&w.ships[e.by]?.side===1&&e.dmg===w.ships[e.by].gun.dmg)z.projectiles++;
    }
  }
  z.lastY=b.y;z.hurt=h.taken;z.dead=+!h.alive;z.bLoss=c.noB?0:B.filter(s=>!s.alive).length;
  verify(z,'b',z.bLoss);verify(z,'p',z.dead);
  if(z.shots||!z.threw||!z.free)throw Error('Launch failed '+seed+' '+JSON.stringify(z));
  return stride?{seed,c,row:z,frames,target,b:b.id,sender:sender.id}:z;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name,b,n,raw,extra='{}']=process.argv.slice(2),base=+b,count=+n,options=JSON.parse(extra),arms=JSON.parse(raw);
  const file=open(name,base,count,arms,options);
  for(let i=0;i<count;i++){
    for(const [variant,c] of Object.entries(arms))file.append({variant,...relay(base+i,{...options,...c})});
    console.log(base+i);
  }
  file.close();
}
