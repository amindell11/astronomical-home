import {SIGHT,DT,dist,wrap,clamp,lead,clearLine,headingOf,aimYaw,gunner,rocksNear} from '../../petri/core.mjs';
import {plates,crosses} from './hinge.mjs';
import {trimSample} from '../sight.mjs';

const deg=Math.PI/180;
export function drive(s,vx,vy){
  const x=(vx-s.vx)*3+s.vx*s.d.linearDrag,y=(vy-s.vy)*3+s.vy*s.d.linearDrag;
  const sn=Math.sin(s.yaw),cs=Math.cos(s.yaw),f=(cs*y-sn*x)*s.d.mass;
  s.cmd.thrust=clamp(f/(f<0?s.d.rev:s.d.fwd),-1,1);
  s.cmd.strafe=clamp((cs*x+sn*y)*s.d.mass/s.d.minStrafe,-1,1);
}

export function visible(w,s,q){
  return dist(s,q)<SIGHT&&clearLine(w,s,q)&&
    !w.drum.p.some(p=>q!==p&&crosses(s.x,s.y,q.x,q.y,p))&&
    !crosses(s.x,s.y,q.x,q.y,w.pin);
}

export function watch(w,s){
  trimSample(w,s);
  const last=s.seen.at(-1);
  if(last&&Math.abs(w.t-last.t-DT)<1e-6&&!visible(w,s,last)){
    s.seen.pop();s.seesFoe=false;
  }
  if((w.tick+s.id)%5===0&&s.law!=='free'){
    const d=w.drum;
    const view=s.law==='one'?visible(w,s,d.p[w.face]):d.p.find(p=>visible(w,s,p));
    if(view)s.sightings.push({t:w.t,a:d.a,v:d.v});
  }
}

export function utility(law,d,phi,a,v,band=0){
  if(law==='quiet'){
    const error=Math.max(0,Math.abs(v)-phi);
    return -error*error;
  }
  if(law==='spin')return -((v-phi)**2);
  if(law==='power')return -((Math.abs(v)-phi)**2);
  const k=law==='any'?d.n:1;
  const delta=k*(a+v/d.drag-phi);
  if(!band)return Math.cos(delta)/(k*k);
  const miss=Math.max(0,Math.abs(wrap(delta))/k-(d.limit??Math.asin((d.r-band)/d.R)));
  return -(miss*miss);
}

function improve(w,s,cfg){
  if(s.law==='free')return;
  while(s.sightings.length&&s.sightings[0].t+s.aim.delay<=w.t+1e-6)s.knownPlate=s.sightings.shift();
  const z=s.knownPlate;
  if(!z||w.t-z.t>1.5)return;
  const d=w.drum,k=d.drag,v=z.v*Math.exp(-k*(w.t-z.t)),a=z.a+(z.v-v)/k;
  const value=utility(s.law,d,s.phi,a,v,cfg.band);
  if(cfg.band&&value===0)return;
  const list=plates(d,a,v);
  const J=cfg.kick*(cfg.fixed??s.gun.dmg);
  let gain=0,choice;
  for(const p of list){
    const D=dist(s,p);
    if(D>s.gun.range*.95||!clearLine(w,s,p))continue;
    if(list.some(q=>q!==p&&crosses(s.x,s.y,p.x,p.y,q))||crosses(s.x,s.y,p.x,p.y,w.pin))continue;
    const arm=(s.x*p.y-s.y*p.x)/D;
    const delta=utility(s.law,d,s.phi,a,v+J*arm/d.I,cfg.band)-value;
    if(delta<=gain)continue;
    gain=delta;choice=p;
  }
  return choice;
}

function path(w,s,cfg){
  const r=Math.hypot(s.x,s.y)||1e-6,nx=s.x/r,ny=s.y/r;
  const u=clamp((cfg.stand-r)*.8,-15,12);
  let vx=u*nx,vy=u*ny;
  for(const k of rocksNear(w,s,7)){
    const x=s.x-k.x,y=s.y-k.y,L=Math.hypot(x,y)||1e-6;
    if(vx*x+vy*y>=0)continue;
    const q=clamp((7+s.d.radius+k.r-L)/5,0,1)*Math.abs(u);
    const side=Math.sign(vy*x-vx*y)||1;
    vx+=q*(x-side*y)/L;vy+=q*(y+side*x)/L;
  }
  drive(s,vx,vy);
}

export function steer(w,s,cfg){
  gunner(w,s);
  s.job='hunt';
  const target=improve(w,s,cfg);
  s.focus=target;
  if(target){
    const t=lead(s,target,s.gun.speed);
    const head=headingOf(t.x-s.x,t.y-s.y)+s.aim.wx*s.aim.wander*s.aim.loose*deg;
    s.cmd.yaw=aimYaw(s,head);
    s.cmd.fire=Math.abs(wrap(s.yaw-head))<Math.atan(target.r*.7/dist(s,target));
    s.job='plate';
  }
  path(w,s,cfg);
}

