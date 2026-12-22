import {aimYaw,clamp,dist,gunner,headingOf,perceive} from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import {drive} from '../r3/aim.mjs';
import {course} from '../dipole.mjs';
import {blockers} from './yard.mjs';
import {blocked,radius,rays} from './rays.mjs';

function chits(w,s,c){
  const B=blockers(w);
  const positions=B.map(b=>{
    if(!b.d)return b;
    const q=b.mark;
    if(b===s||!q||b.side!==1||q.body)return {...b,x:b.x+.3*b.vx,y:b.y+.3*b.vy,origin:b};
    return {x:q.x,y:q.y,d:b.d,origin:b};
  });
  return {B,positions};
}
export function improve(w,s,c,p){
  const {lines,threat}=rays(w,c,p);
  s.threat=threat;
  if(c.brain==='off'||c.brain==='cold')return null;
  const {B,positions}=chits(w,s,c);
  const own=B.indexOf(s);
  const current=new Float64Array(lines.length),other=new Float64Array(lines.length);
  for(let j=0;j<lines.length;j++){
    const l=lines[j];
    let a=0;
    for(let i=0;i<B.length;i++)if(B[i]!==l.body&&i!==own)a=Math.max(a,blocked(l,positions[i]));
    other[j]=a;
    current[j]=Math.max(a,blocked(l,positions[own]));
  }
  let best=null,rate=0;
  function tryAt(x,y,b=null){
    const moving=b||s,r=moving.d.radius,R=s.d.radius;
    const dx=x-moving.x,dy=y-moving.y,D=Math.hypot(dx,dy);
    if(D<.08)return;
    let px=x,py=y,elapsed=.35+D/10;
    if(b){
      const reach=R+r;
      px=x-dx/D*reach;py=y-dy/D*reach;
      elapsed+=Math.max(0,dist(s,b)-reach)/8+D/20;
    }
    for(let i=0;i<B.length;i++){
      const q=B[i],v=positions[i];
      if(q===moving||q===s)continue;
      const rr=radius(q)+r-.12;
      if((v.x-x)**2+(v.y-y)**2<rr*rr)return;
    }
    let delta=0;
    for(let j=0;j<lines.length;j++){
      const l=lines[j];
      let value=other[j];
      if(b){
        value=0;
        const moved=l.body===b;
        for(let i=0;i<B.length;i++){
          const o=B[i],q=positions[i];
          if(i===own||o===l.body)continue;
          value=Math.max(value,blocked(l,o,o===b?x:q.x,o===b?y:q.y,radius(o),moved?dx:0,moved?dy:0));
        }
        value=Math.max(value,blocked(l,s,px,py,R,moved?dx:0,moved?dy:0));
      }else value=Math.max(value,blocked(l,s,x,y,R));
      delta+=l.weight*(value-current[j]);
    }
    const gain=delta/elapsed;
    if(gain>rate){rate=gain;best={x,y,body:b,rate,delta};}
  }
  for(let j=0;j<lines.length;j++){
    const l=lines[j];
    if(current[j]>.9999)continue;
    const z=l.body,rr=z?z.d.radius:0;
    const min=rr+s.d.radius+.45;
    const u=clamp((s.x-l.x)*l.nx+(s.y-l.y)*l.ny,min,l.L-.3);
    const a=l.x+u*l.nx,b=l.y+u*l.ny;
    for(const h of [-.65,0,.65])tryAt(a+h*l.ny,b-h*l.nx);
    tryAt(l.x+min*l.nx,l.y+min*l.ny);
    if(c.law==='self')continue;
    for(const o of B){
      if(o===s||o===z||o.side===1)continue;
      const t=(o.x-l.x)*l.nx+(o.y-l.y)*l.ny;
      if(t<=0||t>=l.L)continue;
      const x=o.x-l.x-t*l.nx,y=o.y-l.y-t*l.ny;
      if(o.loose)tryAt(o.x-x,o.y-y,o);
      if(z?.loose)tryAt(z.x+x,z.y+y,z);
    }
  }
  return best;
}

function approach(w,s,c,q){
  if(!q)return {x:0,y:0};
  const b=q.body;
  if(b&&b.alive){
    const u=course(s,b,q,'bounded');
    const speed=clamp(dist(b,q)*2,1.5,c.speed);
    return {x:b.vx+u.vx*speed,y:b.vy+u.vy*speed};
  }
  const d=dist(s,q),a=Math.min(1.35,c.speed/(d||1));
  return {x:(q.x-s.x)*a,y:(q.y-s.y)*a};
}

export function make(c){
  if(c.brain==='today')return today('bastion');
  return {name:'Bastion',act(w,team){
    for(const s of team){
      if((w.tick+s.id*2)%c.step===0){
        s.mark=improve(w,s,c,perceive(w,s));
      }
      const v=approach(w,s,c,s.mark);
      drive(s,v.x,v.y);
      const can=s.threat>.02&&c.brain!=='cold';
      gunner(w,s,{hold:!can});
      if(!can||s.mark?.body){
        const x=v.x-s.vx,y=v.y-s.vy;
        s.cmd.yaw=aimYaw(s,Math.hypot(x,y)>.8?headingOf(x,y):0);
        s.cmd.fire=false;
      }
    }
  }};
}

