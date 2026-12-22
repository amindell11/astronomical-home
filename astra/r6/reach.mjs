import {DT,aimYaw,headingOf,integrate,rocksNear} from '../../petri/core.mjs';
import {rays} from '../r4/rays.mjs';

const span=1.7,count=Math.round(span/DT);
const headings=Array.from({length:64},(_,i)=>{
  const angle=i*Math.PI/32;
  return {x:-Math.sin(angle),y:Math.cos(angle),angle};
});
function bounce(q,o,r,coefficient){
  const dx=q.x-o.x,dy=q.y-o.y,rr=r+q.d.radius;
  if(dx*dx+dy*dy>=rr*rr)return;
  const d=Math.hypot(dx,dy),nx=d?dx/d:0,ny=d?dy/d:1;
  q.x=o.x+nx*rr;q.y=o.y+ny*rr;
  const vn=q.vx*nx+q.vy*ny;
  if(vn<0){q.vx-=coefficient*nx*vn;q.vy-=coefficient*ny*vn;}
}
export function envelope(w,p,P){
  const cells=new Map(),width=2*p.d.radius;
  const walls=rocksNear(w,p,p.d.maxSpeed*span+2*width);
  function deposit(x,y){
    const a=Math.round((x-P.x)/width),b=Math.round((y-P.y)/width);
    const score=(x-P.x-a*width)**2+(y-P.y-b*width)**2;
    const key=a*65536+b,old=cells.get(key);
    if(!old||score<old.score)cells.set(key,{x,y,score});
  }
  for(const u of headings)for(let plan=0;plan<4;plan++){
    const q={d:p.d,x:p.x,y:p.y,vx:p.vx,vy:p.vy,yaw:p.yaw,yawRate:p.yawRate};
    bounce(q,P,P.d.radius,1.3);
    for(const r of walls)bounce(q,r,r.r,1.4);
    for(let k=0;k<=count;k++){
      if(k%3===0||k===count)deposit(q.x,q.y);
      if(k===count)break;
      const sn=Math.sin(q.yaw),cs=Math.cos(q.yaw),f=-sn*u.x+cs*u.y,l=cs*u.x+sn*u.y;
      const heading=plan===2?headingOf(P.x-q.x,P.y-q.y):plan===3?p.yaw:u.angle;
      integrate(q,plan===1?Math.sign(f):f,plan===1?Math.sign(l):l,aimYaw(q,heading),q.d,DT);
      bounce(q,P,P.d.radius,1.3);
      for(const r of walls)bounce(q,r,r.r,1.4);
    }
  }
  return [...cells.values()];
}
export function angular(cells,P,parts=32){
  const sectors=Array.from({length:parts},()=>({x:0,y:0,n:0,err:Infinity}));
  for(const q of cells){
    const index=Math.round(Math.atan2(q.y-P.y,q.x-P.x)*parts/(2*Math.PI));
    const a=sectors[(index+parts)%parts];
    a.x+=q.x;a.y+=q.y;a.n++;q.bin=a;
  }
  for(const q of cells){
    const a=q.bin,e=(q.x-a.x/a.n)**2+(q.y-a.y/a.n)**2;
    if(e<a.err){a.err=e;a.point=q;}
    delete q.bin;
  }
  return sectors.filter(a=>a.n).map(a=>({x:a.point.x,y:a.point.y,mass:a.n/cells.length}));
}
export function scatter(w,c,p,oneSun){
  const P=w.ships.find(o=>o.alive&&o.ward);
  if(!P)return [];
  const cells=envelope(w,p,P),bins=angular(cells,P);
  const lines=[],sign=c.reach==='opposite'?-1:1;
  for(const v of bins){
    const x=P.x+sign*(v.x-P.x),y=P.y+sign*(v.y-P.y);
    const yaw=headingOf(P.x-x,P.y-y);
    const r=rays(w,oneSun,{x,y,yaw,age:p.age});
    for(const l of r.lines){
      l.weight*=v.mass;l.shooter=p.id;lines.push(l);
    }
  }
  return lines;
}
