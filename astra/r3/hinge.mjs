import {DT,clamp,hurt} from '../../petri/core.mjs';
import {profile,build,clip,sweep,surface} from './shape.mjs';
import {before,transfer} from '../r2/pulse.mjs';

const tau=2*Math.PI;
export function plates(d,a=d.a,spin=d.v){
  const p=[];
  for(let j=0;j<d.n;j++){
    const t=a+tau*j/d.n,x=d.R*Math.cos(t),y=d.R*Math.sin(t);
    if(d.shape){
      const cs=Math.cos(t),sn=Math.sin(t),X=d.shape.mean*cs,Y=d.shape.mean*sn;
      p.push({x:X,y:Y,vx:-spin*Y,vy:spin*X,r:d.r,j,...build(d.shape,cs,sn)});
    }else p.push({x,y,vx:-spin*y,vy:spin*x,r:d.r,j});
  }
  return p;
}

export function hinge({n,R,r,m,drag,angle,shape,band}){
  const d={n,R,r,a:angle,v:0,I:n*m*(R*R+r*r/2),drag};
  if(shape){
    d.shape=profile(shape);
    d.I=n*m*d.shape.inertia;
    if(band)d.limit=d.shape.shade(band);
  }
  d.p=plates(d);
  return d;
}

export function crosses(x,y,X,Y,p){
  if(p.edges)return clip(p,x,y,X,Y)<=1;
  const dx=X-x,dy=Y-y;
  const u=clamp(((p.x-x)*dx+(p.y-y)*dy)/(dx*dx+dy*dy||1e-12),0,1);
  return (x+u*dx-p.x)**2+(y+u*dy-p.y)**2 < p.r*p.r;
}

export function advance(d){
  d.v/=1+d.drag*DT;
  d.a+=d.v*DT;
  d.p=plates(d);
}

export function contact(d,s,p){
  let nx,ny,b,depth;
  if(p.edges){
    const q=surface(s,p);
    if(!q)return 0;
    ({nx,ny,depth}=q);b=s.x*ny-s.y*nx;
  }else{
    const x=s.x-p.x,y=s.y-p.y,r=p.r+s.d.radius;
    if(x*x+y*y>=r*r)return 0;
    const L=Math.hypot(x,y)||1e-9;
    nx=x/L;ny=y/L;b=p.x*ny-p.y*nx;depth=r-L;
  }
  s.x+=nx*depth;s.y+=ny*depth;
  const approach=b*d.v-nx*s.vx-ny*s.vy;
  if(approach<=0)return 0;
  const J=1.3*approach/(1/s.d.mass+b*b/d.I);
  s.vx+=J*nx/s.d.mass;s.vy+=J*ny/s.d.mass;
  d.v-=J*b/d.I;
  return approach;
}

export function launch(w){
  return {...before(w),p:w.drum.p};
}

// Same-tick ties go to Petri's ships and rocks. Sweep every surviving shot, including newly fired shots.
export function intercept(b,old,d){
  const x=b.x-b.vx*DT,y=b.y-b.vy*DT;
  const L=(d.shape?.far??(d.R+d.r))+Math.max(Math.abs(b.vx),Math.abs(b.vy))*DT;
  if(Math.abs(x)>L||Math.abs(y)>L)return -1;
  let best=Infinity,j=-1;
  for(const p of old){
    if(p.edges){
      const t=sweep(p,d.p[p.j],x,y,b.x,b.y);
      if(t<=1&&t<best){best=t;j=p.j;}
      continue;
    }
    const q=d.p[p.j],dx=b.vx*DT+p.x-q.x,dy=b.vy*DT+p.y-q.y;
    const rx=x-p.x,ry=y-p.y,c=rx*rx+ry*ry-p.r*p.r;
    let t=0;
    if(c>0){
      const a=dx*dx+dy*dy,h=rx*dx+ry*dy,D=h*h-a*c;
      if(h>=0||D<0)continue;
      t=c/(-h+Math.sqrt(D));
    }
    if(t<=1&&t<best){best=t;j=p.j;}
  }
  return j;
}

export function bolt(d,b,J){
  const bArm=(b.x*b.vy-b.y*b.vx)/Math.hypot(b.vx,b.vy);
  const dw=J*bArm/d.I;
  d.v+=dw;
  return dw;
}

export function settle(w,pre,cfg){
  const d=w.drum,t=w.log;
  transfer(w,pre,cfg);
  advance(d);
  for(const b of pre.flight)if(b.id>=pre.seq){
    b.job=b.by.job??'hunt';
    if(b.job==='nudge')t.fired++;
    if(b.job==='plate')t.attempts++;
  }
  w.shots=w.shots.filter(b=>{
    const j=intercept(b,pre.p,d);
    if(j<0)return true;
    const J=cfg.kick*(cfg.fixed??b.dmg);
    const dw=bolt(d,b,b.job==='nudge'&&cfg.cancel?0:J);
    if(b.job==='nudge'){t.hit++;t.push+=dw/d.drag;}
    else if(b.job==='plate'){t.returned++;t.restore+=dw/d.drag;}
    else if(b.by===w.hero){t.wild++;t.stray+=dw/d.drag;}
    else {t.deflect++;t.deflected+=dw/d.drag;}
    if(w.effects)w.events.push({e:'rim',t:w.t,by:b.by.id,x:b.x,y:b.y,j,dw});
    return false;
  });
  for(const s of w.ships)if(s.alive&&s!==w.cargo&&s.x*s.x+s.y*s.y<((d.shape?.far??(d.R+d.r))+s.d.radius)**2){
    if(s===w.freight&&cfg.ghostLoad)continue;
    for(const p of d.p){
      const before=d.v,approach=contact(d,s,p);
      if(approach<=0)continue;
      if(s===w.freight)s.rim++;
      t.bumps++;t.bump+=(d.v-before)/d.drag;
      if(s===w.hero){t.heroBumps++;t.heroBump+=(d.v-before)/d.drag;}
      if(approach>4)hurt(w,s,Math.min(30,.05*approach**2),null);
    }
  }
}

export function wipe(d,cfg){
  if(cfg.reset==='cohort'||cfg.reset==='empty'){d.a=cfg.angle;d.v=0;}

  d.p=plates(d);
}

