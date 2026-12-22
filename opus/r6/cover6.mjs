// lead/door/cover.mjs (Astra's Bastion) with one line added.
import {aimYaw,clamp,dist,gunner,headingOf,perceive} from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import {drive} from '../../astra/r3/aim.mjs';
import {course} from '../../astra/dipole.mjs';
import {service,useful} from '../../astra/r6/life.mjs';
import {scatter} from '../../astra/r6/reach.mjs';
import {blockers} from '../../astra/r4/yard.mjs';
import {blocked,radius,rays,add} from '../../astra/r4/rays.mjs';

function chits(w,s,c){
  const B=blockers(w).filter(o=>!c.ignoreStone||o!==w.slab&&o.base!==w.slab);
  const positions=B.map(b=>{
    if(!b.d)return b;
    const q=b.mark;
    if(b===s||!q||b.side!==1||q.body)return {...b,x:b.x+.3*b.vx,y:b.y+.3*b.vy,origin:b};
    return {x:q.x,y:q.y,d:b.d,origin:b};
  });
  return {B,positions};
}
function forecast(w,s,c){
  if(!c.predict&&!c.radio)return w;
  const ships=w.ships.map(b=>{
    if(!b.alive||!b.loose)return b;
    const t=(1-Math.exp(-b.d.linearDrag*(c.predict??0)))/b.d.linearDrag;
    let x=b.x+t*b.vx,y=b.y+t*b.vy;
    if(c.radio){
      let best=0,g;
      for(const mate of w.ships)if(mate.alive&&mate!==s&&mate.side===1&&mate.mark?.body===b){
        const reach=b.d.radius+mate.d.radius,eta=Math.max(0,dist(b,mate)-reach)/9;
        const prob=Math.max(0,1-eta/c.radio);
        if(prob>best){best=prob;g=mate.mark;}
      }
      if(g){x+=best*(g.x-x);y+=best*(g.y-y);}
    }
    return {...b,x,y,base:b};
  });
  return {...w,ships};
}
export function incoming(w,s,c,p){
  if(!w.contacts)return rays(w,c,p);
  const out=rays(w,c,null),gun={...c,sun:0};
  s.gunSources=[];
  const seen=w.contacts(s);s.aimThreat=0;
  for(const track of c.focusOnly?seen.slice(0,1):seen){
    if(track.age>=3)continue;
    const v=rays(w,gun,track);
    if(v.lines.length)s.gunSources.push(track.id);
    if(track===seen[0])s.aimThreat=v.threat;
    out.threat=Math.max(out.threat,v.threat);
    if(c.reach)out.lines.push(...scatter(w,c,track,gun));
    else for(const line of v.lines){line.shooter=track.id;out.lines.push(line);}
  }
  // Round 6, the only change in this file: directions they remember being hurt from are lines to cover too.
  if(c.standing)c.standing(w,out.lines);
  return out;
}

export function improve(w,s,c,p){
  w=forecast(w,s,c);
  const {lines,threat}=incoming(w,s,c,p);
  s.threat=threat;
  if(c.brain==='off'||c.brain==='cold')return null;
  const {B,positions}=chits(w,s,c);
  const own=B.indexOf(s);
  const duration=c.lifetime?service(w,s,c,B,positions):null;
  const share=duration?duration(positions[own].x,positions[own].y):1;
  s.usefulShare=share;
  const current=new Float64Array(lines.length),other=new Float64Array(lines.length);
  const first=B.findIndex(b=>b.loose),cut=first<0?B.length:first;
  const prefix=new Float64Array(lines.length);
  let upper=0,reserve=0;
  for(let j=0;j<lines.length;j++){
    const l=lines[j];
    let a=0;
    for(let i=0;i<B.length;i++){
      if(i===cut)prefix[j]=a;
      if(B[i]!==l.body&&i!==own&&!(l.shooter!=null&&B[i].id===l.shooter))a=add(a,blocked(l,positions[i]),l);
    }
    other[j]=a;
    if(c.reserve)reserve=Math.max(reserve,l.weight*((l.source==='sun'?1-c.cooling:1)-a));
    current[j]=useful(a,blocked(l,positions[own]),l,share,c);
    upper+=l.weight*Math.max(0,(l.source==='sun'?1-(c.cooling??0):1)-current[j]);
  }
  upper+=reserve*(1-share);
  let best=null,rate=0;
  const cache=new Map();
  function shifted(o,x,y){
    let xs=cache.get(o);if(!xs){xs=new Map();cache.set(o,xs);}
    let ys=xs.get(x);if(!ys){ys=new Set();xs.set(x,ys);}
    if(ys.has(y))return true;
    ys.add(y);return false;
  }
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
    const discount=c.horizon?Math.exp(-elapsed/c.horizon):1/elapsed;
    if(upper*discount+1e-10<rate)return;
    for(let i=0;i<B.length;i++){
      const q=B[i],v=positions[i];
      if(q===moving||q===s)continue;
      const rr=radius(q)+r-.12;
      if((v.x-x)**2+(v.y-y)**2<rr*rr)return;
    }
    if(b&&shifted(b,x,y))return;
    const future=duration?duration(px,py,b,x,y,elapsed):1;
    let delta=reserve*(future-share),remaining=upper;
    for(let j=0;j<lines.length;j++){
      const l=lines[j];
      let value=other[j];
      if(b){
        const moved=l.body===b;
        value=moved?0:prefix[j];
        for(let i=moved?0:cut;i<B.length;i++){
          const o=B[i],q=positions[i];
          if(i===own||o===l.body||l.shooter!=null&&o.id===l.shooter)continue;
          value=add(value,blocked(l,o,o===b?x:q.x,o===b?y:q.y,radius(o),moved?dx:0,moved?dy:0),l);
        }
        value=useful(value,blocked(l,s,px,py,R,moved?dx:0,moved?dy:0),l,future,c);
      }else value=useful(value,blocked(l,s,x,y,R),l,future,c);
      const cap=l.source==='sun'?1-(c.cooling??0):1;
      delta+=l.weight*(Math.min(cap,value)-Math.min(cap,current[j]));
      remaining-=l.weight*Math.max(0,cap-value);
      if(remaining*discount+1e-10<rate)return;
    }
    const gain=c.horizon?delta*Math.exp(-elapsed/c.horizon):delta/elapsed;
    if(gain>rate){rate=gain;best={x,y,body:b?.base??b,rate,delta,future};}
  }
  for(let j=0;j<lines.length;j++){
    const l=lines[j];
    if(current[j]>.9999&&!lines[j].body?.loose)continue;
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
      if(!c.behind&&(t<=0||t>=l.L))continue;
      const x=o.x-l.x-t*l.nx,y=o.y-l.y-t*l.ny;
      if(o.loose&&t>0&&t<l.L)tryAt(o.x-x,o.y-y,o);
      if(z?.loose){
        const slack=Math.max(0,radius(o)-z.d.radius-l.blur-.3);
        const back=Math.max(0,radius(o)+z.d.radius+.6-t);
        const vx=o.x-z.x-(t+back)*l.nx,vy=o.y-z.y-(t+back)*l.ny;
        tryAt(z.x+vx,z.y+vy,z);
        if(slack>0){
          const side=Math.sign(vx*l.ny-vy*l.nx);
          tryAt(z.x+vx-side*slack*l.ny,z.y+vy+side*slack*l.nx,z);
        }
      }
    }
  }
  return best;
}

function approach(w,s,c,q){
  if(!q)return {x:0,y:0};
  const b=q.body;
  if(b&&b.alive){
    if(c.coast){
      const drag=b.d.linearDrag,e={x:q.x-b.vx/drag,y:q.y-b.vy/drag};
      const u=course(s,b,e,'bounded'),change=dist(e,b)*drag;
      const clearance=Math.max(0,dist(s,b)-s.d.radius-b.d.radius);
      const factor=(s.d.mass+b.d.mass)/(1.3*s.d.mass);
      const v=clamp(change*factor*c.coast+clearance*(c.close??1.25),0,c.speed);
      return {x:b.vx+u.vx*v,y:b.vy+u.vy*v};
    }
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
        const p=perceive(w,s);
        s.mark=improve(w,s,c,p);
      }
      const v=approach(w,s,c,s.mark);
      drive(s,v.x,v.y);
      // c.own: only the enemy this guard is aiming at can make it raise its gun.
      const reason=c.own?s.aimThreat??0:s.threat,can=reason>.02&&c.brain!=='cold';
      gunner(w,s,{hold:!can||reason<(c.fireRisk??.02)});
      if(!can||s.mark?.body){
        const x=v.x-s.vx,y=v.y-s.vy;
        s.cmd.yaw=aimYaw(s,Math.hypot(x,y)>.8?headingOf(x,y):0);
        s.cmd.fire=false;
      }
    }
  }};
}
