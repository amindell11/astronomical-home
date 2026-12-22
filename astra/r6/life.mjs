import {GUNS} from '../../petri/core.mjs';
import {radius,add} from '../r4/rays.mjs';

function barrel(p){
  const g=GUNS[p.gun.name],nx=-Math.sin(p.yaw),ny=Math.cos(p.yaw);
  const dx=g.speed?nx*g.speed+p.vx:nx,dy=g.speed?ny*g.speed+p.vy:ny;
  const v=Math.hypot(dx,dy);
  const period=g.ammo?((g.ammo-1)*g.rate+Math.max(g.reload,g.rate))/g.ammo:
    g.charge?g.charge+g.rate:g.rate;
  return {id:p.id,x:p.x+p.d.radius*nx,y:p.y+p.d.radius*ny,nx:dx/v,ny:dy/v,
    reach:g.speed?g.range*v/g.speed:g.range,dps:g.dmg/period};
}
function entry(a,x,y,r){
  const dx=x-a.x,dy=y-a.y,along=dx*a.nx+dy*a.ny,off=dx*a.ny-dy*a.nx;
  if(along<0||Math.abs(off)>=r)return Infinity;
  return Math.max(0,along-Math.sqrt(r*r-off*off));
}
export function service(w,s,c,B,positions){
  const guns=w.contacts(s).filter(p=>p.visible).map(barrel);
  const hp=s.hull+s.shield;
  return (x,y,moved=null,bx=0,by=0)=>{
    let loss=0;
    for(const a of guns){
      const d=entry(a,x,y,s.d.radius);
      if(d>a.reach)continue;
      let clear=true;
      for(let i=0;i<B.length;i++){
        const o=B[i],q=positions[i];
        if(o===s||o.id===a.id)continue;
        if(entry(a,o===moved?bx:q.x,o===moved?by:q.y,radius(o))<d){clear=false;break;}
      }
      if(clear)loss+=a.dps;
    }
    return loss>0?-Math.expm1(-hp/(loss*c.horizon)):1;
  };
}

export function useful(base,extra,line,share,c){
  const full=add(base,extra,line);
  if(share===1)return full;
  const cap=line.source==='sun'?1-c.cooling:1;
  const covered=Math.min(base,cap);
  return covered+share*(Math.min(full,cap)-covered);
}
