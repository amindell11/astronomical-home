import { DT, clearLine, perceive, headingOf, gunner, rng, rocksNear, makePlanner, SHIPS } from '../petri/core.mjs';
import { trimSample } from './sight.mjs';
import { bridgeField } from './bridge.mjs';

function relay(mate, mind, steps, dt, tick) {
  const path = mind?.sent?.path;
  const age = path ? (tick-mind.sentAt)*DT/dt : 0;
  const f = age-Math.floor(age);
  return Array.from({length:steps}, (_, k)=>{
    const i=k+Math.floor(age);
    if(!path) return {x:mate.x+mate.vx*(k+1)*dt,y:mate.y+mate.vy*(k+1)*dt,vx:mate.vx,vy:mate.vy,r:mate.d.radius};
    const p=path[Math.min(steps-1,i)], q=path[i+1], t=(age+k-steps+1)*dt;
    return {x:p.x+(q?f*(q.x-p.x):p.vx*t),y:p.y+(q?f*(q.y-p.y):p.vy*t),vx:p.vx,vy:p.vy,r:mate.d.radius};
  });
}

function buffer(q, ownR, things) {
  let cost=0;
  for(let i=0;i<things.length;i++) {
    const a=things[i], r=a.r+ownR, dx=a.x-q.x,dy=a.y-q.y,d=dx*dx+dy*dy;
    if(d>(r+0.8)*(r+0.8)) continue;
    const gap=Math.sqrt(d)-r;
    cost+=gap<0.1 ? 300+10*(0.1-gap) : (0.8-gap)**2;
  }
  return cost;
}
export const bridge = ({w,s,mates,heroD,opts})=>{
  const score=mates.map(list=>bridgeField([...w.posts,...list],s.d.radius,heroD.radius,
    +(opts.scale??1.25),opts.mode));
  return (q,k)=>score[k](q);
};

export const promotion = ({w,s,peers,mates})=>{
  const rival=peers.findIndex(o=>o.rank==='rival');
  const point={x:(w.posts[0].x+w.posts[1].x)/2,y:(w.posts[0].y+w.posts[1].y)/2};
  return (q,k)=>{
    const target=s.rank==='rival'||rival<0?point:mates[k][rival];
    return Math.hypot(q.x-target.x,q.y-target.y);
  };
};

export const chase = ({p})=>(q,k,t)=>Math.hypot(p.x+t*p.vx-q.x,p.y+t*p.vy-q.y);

// Each ship receives the most recent transmitted trajectory after its flight update.
export function pilot(objective, opts={}) {
  const steps=+(opts.steps??9),dt=+(opts.dt??0.17),samples=+(opts.samples??20),stride=+(opts.stride??8);
  const minds=new Map();
  const heroD=SHIPS[opts.hero??'Vanguard'];
  return {name:objective.name,minds,act(w,team){
    for (const s of team) {
      let m=minds.get(s.id);
      if(!m) {
        m={plan:makePlanner({steps,dt,samples,noise:+(opts.noise??0.6),terminal:+(opts.terminal??4)}),out:{thrust:0,strafe:0},
           rand:rng(w.seed*271+371357*s.id),last:null,prev:null};
        minds.set(s.id,m);
      }
      if(opts.strict)trimSample(w,s);
      const p=perceive(w,s);
      if(s.known && s.known!==m.last){ m.prev=m.last; m.last=s.known; }
      if((w.tick+s.id*3)%stride===0) {
        const rocks=rocksNear(w,s,46);
        const peers=team.filter(o=>o!==s&&Math.hypot(o.x-s.x,o.y-s.y)<70&&(!opts.silent||clearLine(w,s,o)));
        const tracks=peers.map(o=>relay(o,opts.silent||opts.noPlans?null:minds.get(o.id),steps,dt,w.tick));
        const mates=Array.from({length:steps},(_,k)=>tracks.map(path=>path[k]));
        const value=objective({w,s,p,m,steps,dt,mates,peers,rocks,heroD,opts});
        const face=(q,t)=>{
          let dx=p.x+p.vx*t-q.x,dy=p.y+p.vy*t-q.y;
          const flight=s.gun.speed?Math.sqrt(dx*dx+dy*dy)/s.gun.speed:0;
          return headingOf(dx+(p.vx-q.vx)*flight,dy+(p.vy-q.vy)*flight);
        };
        const ghost={x:s.x,y:s.y,vx:s.vx,vy:s.vy,yaw:s.yaw,yawRate:s.yawRate,d:s.d,rand:m.rand};
        m.out=m.plan.solve(w,ghost,(q,k,t)=> value(q,k,t)+buffer(q,s.d.radius,rocks)+buffer(q,s.d.radius,mates[k]),face);
        m.updated=w.tick;
        if(!m.out.path.every(pt=>Number.isFinite(pt.x+pt.y))) throw Error('Non-finite rollout');
      }
      s.cmd.thrust=m.out.thrust;s.cmd.strafe=m.out.strafe;
      gunner(w,s,{hold:!!opts.dry});
    }
    for(const s of team) {
      const m=minds.get(s.id);
      if(m.updated===w.tick) { m.sent=m.out; m.sentAt=w.tick; }
    }
  }};
}

