import {DT,dist,nose,clamp,rocksNear} from '../../petri/core.mjs';
import {addImpulse} from '../r2/pulse.mjs';

export const spec={k:5000,damping:1800,max:14000,reel:3.5,min:9,stretch:10,seconds:6.5,drag:.5,speed:30,impulse:24000,launch:60,range:35,r:.35};

export function webThrow(b,h,cursor){
  let x=cursor.x-b.x,y=cursor.y-b.y;
  if(x*x+y*y<=1e-6){x=b.x-h.x;y=b.y-h.y;}
  const d=Math.hypot(x,y);
  if(d<=.001)return {x:0,y:0};
  const vx=x/d*spec.speed-b.vx,vy=y/d*spec.speed-b.vy;
  const scale=Math.min(1,spec.impulse/(b.d.mass*(Math.hypot(vx,vy)||1)));
  return {x:vx*scale,y:vy*scale};
}

export function drop(w,kind){
  const u=w.trawl,s=u.cable.b;
  if(s.ward)s.loose=true;
  u.release=w.t;u.reason=kind;u.lastLength=u.cable.len;u.cable=null;
  if(s===w.boat)w.lostCable=w.t;
  w.events.push({t:w.t,e:'snap',id:s.id,by:0});
}
export function press(w,cursor){
  const u=w.trawl,h=w.hero;
  if(u.cable){
    const b=u.cable.b,change=webThrow(b,h,cursor);
    b.vx+=change.x;b.vy+=change.y;b.stallUntil=w.t+.9;
    u.change=Math.hypot(change.x,change.y);u.launched=Math.hypot(b.vx,b.vy);
    drop(w,'throw');
    return;
  }
  if(u.flight||u.failed||u.release!==undefined)return;
  const n=nose(h),x=h.x+n.x*h.d.radius,y=h.y+n.y*h.d.radius;
  const dx=cursor.x-x,dy=cursor.y-y,L=Math.hypot(dx,dy)||1,nx=dx/L,ny=dy/L;
  const speed=spec.launch+nx*h.vx+ny*h.vy;
  u.flight={x,y,vx:nx*speed,vy:ny*speed,left:spec.range};
}
function hit(g,b){
  const r=(b.r??b.d.radius)+spec.r,x=g.x-b.x,y=g.y-b.y;
  const c=x*x+y*y-r*r;
  if(c<=0)return 0;
  const a=g.vx*g.vx+g.vy*g.vy,h=x*g.vx+y*g.vy,D=h*h-a*c;
  if(h>=0||D<0)return Infinity;
  return c/(-h+Math.sqrt(D));
}
export function hook(w,b){
  const u=w.trawl,h=w.hero;
  u.start=w.t;u.initial=dist(h,b);u.id=b.id;
  u.cable={b,len:u.initial,pull:0};
  if(b.ward)b.loose=false;
  w.events.push({t:w.t,e:'hook',id:b.id,by:0});
}
function cast(w){
  const h=w.hero,u=w.trawl,g=u.flight;
  let first=Infinity,body;
  for(const s of [...w.ships,...rocksNear(w,g,4)]){
    if(s===h||s.d&&!s.alive)continue;
    const t=hit(g,s);
    if(t<first){first=t;body=s;}
  }
  if(first<=DT){
    u.flight=null;
    if(body.d&&body!==w.cargo)hook(w,body);else u.failed=true;
  }else{
    g.x+=DT*g.vx;g.y+=DT*g.vy;
    if((g.left-=DT*Math.hypot(g.vx,g.vy))<=0){u.flight=null;u.failed=true;}
  }
}
export function pull(length,distance,sep){
  const gap=distance-length;
  return gap<=0?0:clamp(spec.k*gap+spec.damping*sep,0,spec.max);
}
export function apply(w,c){
  const h=w.hero,u=w.trawl;
  if(u.flight)cast(w);
  if(!u.cable)return;
  const r=u.cable,b=r.b;
  if(!b.alive||!h.alive){drop(w,'lost');return;}
  if(w.t-u.start+DT>=spec.seconds-1e-7){drop(w,'time');return;}
  if(r.len>spec.min)r.len=Math.max(spec.min,r.len-spec.reel*DT);
  const d=dist(b,h);
  if(d-r.len>spec.stretch){drop(w,'stretch');return;}
  const nx=(b.x-h.x)/d,ny=(b.y-h.y)/d;
  r.pull=pull(r.len,d,(b.vx-h.vx)*nx+(b.vy-h.vy)*ny);
  const J=r.pull*DT;
  addImpulse(h,nx*J*(1+h.d.linearDrag*DT),ny*J*(1+h.d.linearDrag*DT));
  addImpulse(b,-nx*J*(1+b.d.linearDrag*DT),-ny*J*(1+b.d.linearDrag*DT));
  b.cmd.thrust*=spec.drag;b.cmd.strafe*=spec.drag;
  if(c.half){h.cmd.thrust*=spec.drag;h.cmd.strafe*=spec.drag;}
}

