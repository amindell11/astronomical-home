import { clamp, integrate, aimYaw } from '../petri/core.mjs';

const sq=x=>x*x;
export function infer(prev, h, d) {
  const dt=prev ? h.t-prev.t : 0;
  const x=prev??h;
  const k=dt ? 1/(1+d.linearDrag*dt) : 1;
  const ax=dt?(h.vx-x.vx*k)/dt:h.vx*d.linearDrag;
  const ay=dt?(h.vy-x.vy*k)/dt:h.vy*d.linearDrag;
  const si=Math.sin(x.yaw),co=Math.cos(x.yaw);
  const f=(-si*ax+co*ay)*d.mass;
  const l=(co*ax+si*ay)*d.mass;
  const side=d.maxStrafe+(d.minStrafe-d.maxStrafe)*Math.min(1,Math.hypot(x.vx,x.vy)/d.maxSpeed);
  return [clamp(f/(f>0?d.fwd:d.rev),-1,1),clamp(l/side,-1,1),h.yawRate];
}
function blocked(a,b,rocks) {
  const x=b.x-a.x,y=b.y-a.y,L=x*x+y*y||1e-12;
  for(let j=0;j<rocks.length;j++) {
    const r=rocks[j],u=r.x-a.x,v=r.y-a.y,t=clamp((x*u+y*v)/L,0,1);
    if(sq(u-t*x)+sq(v-t*y)<r.r*r.r) return true;
  }
  return false;
}
function onRock(p,d,rocks){
  for(let i=0;i<rocks.length;i++){
    const r=rocks[i];
    if(sq(p.x-r.x)+sq(p.y-r.y)<=sq(d.radius+r.r)) return true;
  }
  return false;
}

function tree({p,m,steps,dt,heroD:d,rocks,opts}) {
  const held=infer(m.prev,m.last??p,d);
  const w=held[2];
  const controls=[held,[0,0,0],[1,0,0],[-1,0,0],[1,1,w],[1,-1,w],
    [0,1,w],[0,-1,w],[1,0,1.7],[1,0,-1.7],[-1,1,0],[-1,-1,0]];
  if(opts.single) controls.length=1;
  const all=[];
  for(const [f,l,omega] of controls){
    const x={...p};let good=true;
    const path=[];
    for(let k=0;k<steps;k++){
      for(let j=0;j<2;j++) {
        const u=aimYaw(x,x.yaw,omega,d);
        integrate(x,f,l,u,d,dt/2);
        if(good&&onRock(x,d,rocks))good=false;
      }
      path.push({x:x.x,y:x.y,vx:x.vx,vy:x.vy,r:d.radius,good});
    }
    all.push(path);
  }
  m.tree=all;
  return all;
}

function cover(a,b,range2,drift2) {
  const r2=sq(a.x-b.x)+sq(a.y-b.y)+(drift2?sq((a.vx??0)-b.vx)*drift2+sq((a.vy??0)-b.vy)*drift2:0);
  return 1/(1+sq(r2/range2));
}
function avoidance(q,p,r){
  const d=sq(q.x-p.x)+sq(q.y-p.y);
  return d<sq(p.r+r+0.3) ? 150 : 0;
}
export function net(ctx){
  const {m,mates,opts,s,steps}=ctx;
  const all=tree(ctx),range2=sq(+(opts.range??9)),drift2=sq(+(opts.drift??0));
  const focus=+(opts.focus??1);
  const batches=mates.map((peers,k)=>{
    const tail=[];
    if((steps-k-1)%3!==0)return tail;
    for(let b=0;b<all.length;b++){
      const p=all[b][k];
      if(!p.good&&!opts.throughRock) continue;
      let left=b===0?focus:1;
      if(!opts.independent) for(const o of peers) left*=1-cover(o,p,range2,drift2);
      tail.push({p,left});
    }
    return tail;
  });
  m.net=batches;
  return(q,k)=>{
    const seq=batches[k];
    let value=0;
    for(let i=0;i<seq.length;i++){
      const a=seq[i];value+=a.left*cover(q,a.p,range2,drift2);
    }
    return -value+avoidance(q,all[0][k],s.d.radius);
  };
}

function visibility(x,y,b,q,rocks,range2) {
  const r2=x*x+y*y;
  return (r2>=4900 || blocked(b,q,rocks))?0:1/((1+r2/range2)*Math.max(1e-10,r2));
}
export function views(ctx){
  const {mates,m,opts,s,rocks}=ctx;
  const path=tree({...ctx,opts:{...opts,single:true}})[0];
  const range2=sq(+(opts.range??18)), prior=+(opts.prior??0.04);
  const J=mates.map((peers,k)=>{
    const p=path[k];let a=prior,b=0,c=prior;
    if(!opts.independent)for(const u of peers){
      const x=u.x-p.x,y=u.y-p.y, w=visibility(x,y,p,u,rocks,range2);
      a+=w*y*y;b-=w*x*y;c+=w*x*x;
    }
    return {a,b,c,det:a*c-b*b};
  });
  m.info=J;
  return(q,k)=>{
    const p=path[k],{a,b,c,det}=J[k],x=q.x-p.x,y=q.y-p.y;
    const w=visibility(x,y,p,q,rocks,range2);
    const gain=w*(a*x*x+2*b*x*y+c*y*y);
    return -Math.log1p(gain/det)+avoidance(q,p,s.d.radius);
  };
}


function stop(q,v,R,factor,horizon){
  const dx=q.x-v.x,dy=q.y-v.y,x=v.vx-q.vx,y=v.vy-q.vy;
  const approach=dx*x+dy*y;
  if(approach<=0)return 0;
  const speed2=x*x+y*y;
  const t=Math.min(horizon,approach/speed2);
  const b2=sq(dx-t*x)+sq(dy-t*y);
  return factor*Math.sqrt(speed2)*R*R/(R*R+b2);
}
export function impulse(ctx){
  const {mates,peers,s,steps,opts,heroD,m}=ctx;
  const all=tree(ctx),horizon=+(opts.horizon??.65);
  const factor=s=>1.3*s.d.mass/(s.d.mass+heroD.mass);
  const radius=s=>s.d.radius+heroD.radius;
  const f=factor(s),r=radius(s);
  const claims=mates.map((group,k)=>{
    const rows=[];
    if((steps-k-1)%3!==0)return rows;
    for(const path of all){
      const b=path[k];if(!b.good)continue;
      let best=0;
      if(!opts.independent)for(let i=0;i<group.length;i++){
        const u=group[i],mate=peers[i];
        best=Math.max(best,stop(u,b,radius(mate),factor(mate),horizon));
      }
      rows.push({b,best});
    }
    return rows;
  });
  m.claims=claims;
  return (q,k)=>{
    const a=claims[k];let gain=0;
    for(let i=0;i<a.length;i++) {
      const c=a[i],j=stop(q,c.b,r,f,horizon);
      gain+=Math.max(0,j-c.best);
    }
    return -gain/Math.max(1,a.length);
  };
}

