import {aimYaw,clamp,dist,gunner,headingOf,perceive} from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import {drive} from '../r3/aim.mjs';
import {course} from '../dipole.mjs';
import {blockers} from '../r4/yard.mjs';
import {blocked as ordinary,radius,rays as baseRays,add} from '../r4/rays.mjs';

function blocked(l,b,x=b.x,y=b.y,r=radius(b),dx=0,dy=0){
  if(!l.fan)return ordinary(l,b,x,y,r,dx,dy);
  const vx=x-l.x-dx,vy=y-l.y-dy,u=vx*l.nx+vy*l.ny;
  if(u<=0||u>=l.L)return 0;
  const distance=l.fan==='old'?u:l.L-u;
  const g=l.blur+l.slope*distance,d=Math.abs(vx*l.ny-vy*l.nx);
  if(l.fan==='tail'){
    const x=r+d,y=r-d,sq=g*g;
    return .5*(x/Math.sqrt(x*x+sq)+y/Math.sqrt(y*y+sq))*clamp(u/(r+.25),0,1);
  }
  return Math.max(0,Math.min(d+r,g)-Math.max(d-r,-g))/(2*g)*clamp(u/(r+.25),0,1);
}

function rim(w,p,c){
  const n=c.windows??1,points=[];
  for(const target of w.hatches){
    const R=target.extent;
    if(!R){points.push(target);continue;}
    const x=p?p.x-target.x:0,y=p?p.y-target.y:1,L=Math.hypot(x,y)||1,nx=x/L,ny=y/L;
    for(let i=0;i<n;i++){
      const a=R*(2*(i+.5)/n-1),b=Math.sqrt(R*R-a*a);
      points.push({x:target.x+b*nx+a*ny,y:target.y+b*ny-a*nx,r:0});
    }
  }
  return {...w,hatches:points};
}

function projected(w,c,p){
  if(!w.hatches.some(o=>o.extent))return baseRays(w,c,p);
  const sun=baseRays(rim(w,null,c),c,null);
  const gun=baseRays(rim(w,p,c),{...c,sun:0},p);
  if(c.evenArea)for(const l of [...sun.lines,...gun.lines])if(!l.body)l.weight/=c.windows??1;
  return {lines:[...sun.lines,...gun.lines],threat:gun.threat};
}

function rays(w,c,p){
  if(c.blind==='velocity')p={...p,yaw:headingOf(p.vx,p.vy)};
  if(c.blind==='all')c={...c,focus:1e9};
  const result=projected(w,c,p);
  if(!c.fan&&!c.future)return result;
  const n=c.future?4:1;
  for(const l of result.lines)if(l.source==='gun'){l.fan=c.fan;l.weight/=n;}
  for(let i=1;i<n;i++){
    const dt=i*c.future/(n-1);
    const q={...p,x:p.x+dt*p.vx,y:p.y+dt*p.vy};
    const next=projected(w,c,q);
    for(const l of next.lines)if(l.source==='gun'){l.fan=c.fan;l.weight/=n;result.lines.push(l);}
  }
  return result;
}

function predictMate(b,q,t){
  const x=q.x-b.x,y=q.y-b.y,D=Math.hypot(x,y)||1e-8;
  const motion=(x*b.vx+y*b.vy)/D;
  const distance=clamp(motion*t+.5*b.d.fwd*t*t/b.d.mass,0,b.d.maxSpeed*t);
  const a=Math.min(distance/D,1);
  return {x:b.x+x*a,y:b.y+y*a,d:b.d,origin:b};
}
function chits(w,s,c){
  const B=blockers(w).filter(o=>!c.ignoreStone||o!==w.slab&&o.base!==w.slab);
  const positions=B.map(b=>{
    if(!b.d)return b;
    const q=b.mark;
    if(b===s||!q||b.side!==1||q.body)return {...b,x:b.x+.3*b.vx,y:b.y+.3*b.vy,origin:b};
    if(c.reach)return predictMate(b,q,c.reach);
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
export function improve(w,s,c,p){
  w=forecast(w,s,c);
  const {lines,threat}=rays(w,c,p);
  if(c.joint)for(const l of lines)if(l.source==='gun')l.skin=true;
  s.threat=threat;
  if(c.brain==='off'||c.brain==='cold')return null;
  const {B,positions}=chits(w,s,c);
  const own=B.indexOf(s);
  const current=new Float64Array(lines.length),other=new Float64Array(lines.length);
  for(let j=0;j<lines.length;j++){
    const l=lines[j];
    let a=0;
    for(let i=0;i<B.length;i++)if(B[i]!==l.body&&i!==own)a=add(a,blocked(l,positions[i]),l);
    other[j]=a;
    current[j]=add(a,blocked(l,positions[own]),l);
  }
  let best=null,rate=0,ceiling=0;
  for(let j=0;j<lines.length;j++){
    const l=lines[j],cap=l.source==='sun'?1-(c.cooling??0):1;
    ceiling+=l.weight*Math.max(0,cap-current[j]);
  }
  if(ceiling===0)return null;
  const except=new Map();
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
    if(ceiling*discount+1e-10<rate)return;
    for(let i=0;i<B.length;i++){
      const q=B[i],v=positions[i];
      if(q===moving||q===s)continue;
      const rr=radius(q)+r-.12;
      if((v.x-x)**2+(v.y-y)**2<rr*rr)return;
    }
    let prior;
    if(b){
      if(!except.has(b)){
        const values=new Float64Array(lines.length);
        for(let j=0;j<lines.length;j++){
          const l=lines[j];
          for(let i=0;i<B.length;i++)if(i!==own&&B[i]!==b&&B[i]!==l.body)
            values[j]=add(values[j],blocked(l,positions[i]),l);
        }
        except.set(b,values);
      }
      prior=except.get(b);
    }
    let delta=0,upper=ceiling;
    const arrival=c.motion&&!b?predictMate(s,{x,y},c.motion):null;
    for(let j=0;j<lines.length;j++){
      const l=lines[j];
      let value=other[j];
      if(b){
        const moved=l.body===b;
        if(moved){
          value=0;
          for(let i=0;i<B.length;i++){
            const o=B[i],q=positions[i];
            if(i===own||o===l.body)continue;
            value=add(value,blocked(l,o,q.x,q.y,radius(o),dx,dy),l);
          }
        }else value=add(prior[j],blocked(l,b,x,y,r),l);
        value=add(value,blocked(l,s,px,py,R,moved?dx:0,moved?dy:0),l);
      }else{
        const gain=blocked(l,s,x,y,R);
        value=add(value,arrival?(gain+2*blocked(l,s,arrival.x,arrival.y,R))/3:gain,l);
      }
      const cap=l.source==='sun'?1-(c.cooling??0):1;
      delta+=l.weight*(Math.min(cap,value)-Math.min(cap,current[j]));
      upper-=l.weight*Math.max(0,cap-value);
      if(upper*discount+1e-10<rate)return;
    }
    const gain=c.horizon?delta*Math.exp(-elapsed/c.horizon):delta/elapsed;
    if(gain>rate){rate=gain;best={x,y,body:b?.base??b,rate,delta};}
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
    if(l.source==='gun'&&c.along){
      const last=l.L-s.d.radius-1.2;
      const place=u=>{if(u>min&&u<=last)tryAt(l.x+u*l.nx,l.y+u*l.ny);};
      place(.25*l.L);place(.5*l.L);place(.75*l.L);
      place(l.L-(s.d.radius-l.blur)/l.slope);place(last);
    }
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
        s.mark=improve(w,s,c,perceive(w,s));
      }
      const v=approach(w,s,c,s.mark);
      drive(s,v.x,v.y);
      const can=s.threat>.02&&c.brain!=='cold';
      gunner(w,s,{hold:!can||s.threat<(c.fireRisk??.02)});
      if(!can||s.mark?.body){
        const x=v.x-s.vx,y=v.y-s.vy;
        s.cmd.yaw=aimYaw(s,Math.hypot(x,y)>.8?headingOf(x,y):0);
        s.cmd.fire=false;
      }
    }
  }};
}

