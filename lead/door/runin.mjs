import {aimYaw,headingOf,dist,rocksNear,clamp} from '../../petri/core.mjs';
import {late} from '../../opus/r3/pilots.mjs';
import {brush} from '../../opus/r4/why.mjs';
import {drive} from '../../astra/r3/aim.mjs';

function pathMargin(w,a,b){
  const L=dist(a,b),x=(b.x-a.x)/L,y=(b.y-a.y)/L;
  let gap=100;
  for(const r of rocksNear(w,{x:(a.x+b.x)/2,y:(a.y+b.y)/2},L/2+8)){
    const t=clamp((r.x-a.x)*x+(r.y-a.y)*y,0,L);
    gap=Math.min(gap,Math.hypot(a.x+x*t-r.x,a.y+y*t-r.y)-r.r);
  }
  return gap;
}
export function launch(a,c,z,bot){
  const {h,w}=a;
  if(!c.far)return bot;
  const entry={x:h.x,y:h.y};
  let launchPoint=null,best=-Infinity;
  for(let i=0;i<=24;i++){
    const q={x:entry.x+Math.ceil(i/2)*4*(i%2?1:-1),y:105};
    if(rocksNear(w,q,h.d.radius+.6).length)continue;
    const margin=pathMargin(w,q,entry);
    if(margin>best){launchPoint=q;best=margin;}
    if(margin>=5)break;
  }
  if(!launchPoint)throw Error('No far start');
  z.clearance=best;z.waitX=launchPoint.x;
  h.x=launchPoint.x;h.y=launchPoint.y;h.yaw=headingOf(entry.x-h.x,entry.y-h.y);
  const approach=brush(late({act(w,h){
    const x=entry.x-h.x,y=entry.y-h.y-10,d=Math.hypot(x,y)||1;
    drive(h,x*19/d,y*19/d);h.cmd.yaw=aimYaw(h,headingOf(x,y));h.cmd.fire=false;
  }}),5);
  return {act(w,h){
    if(w.tick<Math.round(c.wait*50)){h.cmd={thrust:0,strafe:0,yaw:0,fire:false};return;}
    if(z.reachedStart===null&&h.y>entry.y)return approach.act(w,h);
    z.reachedStart??=w.t;
    bot.act(w,h);
  }};
}
