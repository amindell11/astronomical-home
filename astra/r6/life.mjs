import {GUNS,clamp,headingOf,wrap,clearLine} from '../../petri/core.mjs';
import {radius,add} from '../r4/rays.mjs';

function barrel(p){
  const g=GUNS[p.gun.name],nx=-Math.sin(p.yaw),ny=Math.cos(p.yaw);
  const dx=g.speed?nx*g.speed+p.vx:nx,dy=g.speed?ny*g.speed+p.vy:ny;
  const v=Math.hypot(dx,dy);
  const period=g.ammo?((g.ammo-1)*g.rate+Math.max(g.reload,g.rate))/g.ammo:
    g.charge?g.charge+g.rate:g.rate;
  return {p,id:p.id,x:p.x+p.d.radius*nx,y:p.y+p.d.radius*ny,nx:dx/v,ny:dy/v,
    reach:g.speed?g.range*v/g.speed:g.range,dps:g.dmg/period};
}
function entry(a,x,y,r){
  const dx=x-a.x,dy=y-a.y,along=dx*a.nx+dy*a.ny,off=dx*a.ny-dy*a.nx;
  if(along<0||Math.abs(off)>=r)return Infinity;
  return Math.max(0,along-Math.sqrt(r*r-off*off));
}
export function service(w,s,c,B,positions){
  const visible=w.contacts(s).filter(p=>p.visible).map(p=>c.reversePrice?{...p,yaw:p.yaw+Math.PI}:p);
  if(c.lifetime==='opus')return (x,y)=>look(w,s,visible,x,y);
  const guns=visible.map(barrel);
  const hp=s.hull+s.shield;
  const held=c.lifetime===true;
  function rate(x,y,moved,bx,by){
    let loss=0;
    for(const a of guns){
      const p=a.p;
      let path=a,weight=1;
      if(!held){
        const dx=x-p.x,dy=y-p.y,L=Math.hypot(dx,dy);
        if(L>=p.gun.range||L<1e-8)continue;
        const err=wrap(headingOf(dx,dy)-p.yaw);
        weight=Math.max(0,1-p.age/3)*clamp((60-L)/15,0,1)*Math.exp(-.5*(err/c.focus)**2);
        if(weight<.002)continue;
        path={x:p.x,y:p.y,nx:dx/L,ny:dy/L};
      }
      const d=entry(path,x,y,s.d.radius);
      if(!Number.isFinite(d)||held&&d>a.reach)continue;
      let clear=true;
      for(let i=0;i<B.length;i++){
        const o=B[i],q=positions[i];
        if(o===s||o.id===a.id)continue;
        if(entry(path,o===moved?bx:q.x,o===moved?by:q.y,radius(o))<d){clear=false;break;}
      }
      if(clear)loss+=a.dps*weight;
    }
    return loss;
  }
  return (x,y,moved=null,bx=0,by=0,elapsed=0)=>{
    const loss=rate(x,y,moved,bx,by);
    if(held||c.lifetime==='cone')return loss>0?-Math.expm1(-hp/(loss*c.horizon)):1;
    const share=hp/(hp+c.horizon*loss);
    if(!elapsed||c.lifetime==='chance')return share;
    let hazard=0;
    for(const t of [1/6,.5,5/6]){
      const mx=moved?moved.x+t*(bx-moved.x):0,my=moved?moved.y+t*(by-moved.y):0;
      hazard+=rate(s.x+t*(x-s.x),s.y+t*(y-s.y),moved,mx,my);
    }
    return share*Math.exp(-hazard*elapsed/(3*hp));
  };
}

// Opus's two-second look. Independent guns add their expected damage.
export function look(w,s,tracks,x,y){
  let damage=0;
  for(const p of tracks){
    const dx=x-p.x,dy=y-p.y,r=Math.hypot(dx,dy);
    if(r>=p.gun.range||!clearLine(w,p,{x,y}))continue;
    const offset=wrap(headingOf(dx,dy)-p.yaw)/.5;
    damage+=Math.exp(-.5*offset*offset)/(1+(r/30)**2)*p.gun.dmg*2/p.gun.rate;
  }
  return Math.exp(-damage/(s.hull+s.shield));
}

export function useful(base,extra,line,share,c){
  const full=add(base,extra,line);
  if(share===1)return full;
  const cap=line.source==='sun'?1-c.cooling:1;
  const covered=Math.min(base,cap);
  return covered+share*(Math.min(full,cap)-covered);
}
