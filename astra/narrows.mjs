import { foes, step, dist, clamp, wrap, lead, headingOf, aimYaw, clearLine } from '../petri/core.mjs';
import { passWorld } from './field.mjs';
import { natural } from './fieldcuts.mjs';
import { pilot } from './pilot.mjs';
import { bridgeField, bottleneck } from './bridge.mjs';

export const defaults={mode:'fit',N:5,noise:0.1,terminal:1,scale:0.35,samples:20,stride:8,steps:9};
export function yard(cfg) {
  const widths=cfg.widths??[25,cfg.middleWidth??20,15],w=passWorld({...cfg,width:widths[0]});
  w.cuts=[w.posts];
  for(let i=1;i<widths.length;i++){
    const line=[-1,1].map(side=>({x:w.mid.x+side*(widths[i]/2+3.2),y:w.mid.y+i*14,r:3.2}));
    for(const o of line) {
      if(Math.floor((o.x-o.r)/14)!==Math.floor((o.x+o.r)/14)) throw Error('post crosses a cell');
      w.cells.set(Math.floor(o.x/14)+','+Math.floor(o.y/14),[o]);
    }
    w.cuts.push(line);
  }
  w.dropY=w.cuts.at(-1)[0].y+9;
  return w;
}

function span(cut,r) { return dist(...cut)-cut[0].r-cut[1].r-2*r; }

export function hold(ctx) {
  const {w,s,p,m,opts,mates,peers,heroD,dt}=ctx;
  const R=heroD.radius, tau=opts.scale, mode=opts.mode;
  const total=opts.briefedSpan??2*(s.d.radius+R)+peers.reduce((a,x)=>a+2*(x.d.radius+R),0);
  const pilotY=opts.lastSide?(m.last??w.briefing).y:p.y;
  const cuts=w.cuts.filter(pair=>(opts.blindSide||(pair.atY??pair[0].y)>pilotY) &&
    (mode==='relaxed'||mode==='looseMouth'||mode==='binary'||mode==='alone'||span(pair,R)<=total));
  m.options=cuts.map(c=>c[0].y);
  const scores=mates.map((group,k)=>{
    const crew=mode==='alone'?[]:group;
    const options=[...cuts];
    if(mode==='mouth'||mode==='looseMouth'){
      const prize=payload(w,(k+1)*dt),l=dist(prize,p)||1;
      const nx=(prize.y-p.y)/l,ny=(p.x-prize.x)/l;
      options.push([-1,1].map(j=>({x:prize.x+j*prize.pick*nx,y:prize.y+j*prize.pick*ny,r:-R})));
    }
    let upper=Infinity;
    const terms=[];
    for(const c of options){
      const depth=w.dropY-(c.atY??(c[0].y+c[1].y)/2);
      if(mode==='binary') {
        terms.push(q=>bottleneck(c,[...crew,{x:q.x,y:q.y,r:s.d.radius}],R)<=0?-depth:0);
        continue;
      }
      if(opts.prune && crew.length){
        const rMax=crew.reduce((r,a)=>Math.max(r,a.r),s.d.radius);
        const lower=-Math.min(c[0].r,c[1].r)-2*R-rMax-tau*Math.log(crew.length+1)-depth;
        if(lower>=upper)continue;
        const last=crew[crew.length-1];
        const old=bridgeField([...c,...crew.slice(0,-1)],last.r,R,tau,opts.graph)(last)-depth;
        upper=Math.min(upper,old);
      }
      const field=bridgeField([...c,...crew],s.d.radius,R,tau,opts.graph);
      terms.push(q=>field(q)-depth);
    }
    if(mode==='cargo') {
      const relic=payload(w,(k+1)*dt);
      const d=(x,r)=>dist(x,relic)+relic.pick-r-R;
      let best=Infinity;
      for(const a of crew)best=Math.min(best,d(a,a.r));
      terms.push(q=>Math.min(d(q,s.d.radius),best));
    }
    return q=>{
      let c=mode==='binary'||!terms.length?0:Infinity;
      for(const fn of terms)c=Math.min(c,fn(q));
      return c;
    };
  });
  return (q,k)=>scores[k](q);
}

export function payload(w,dt=0) {
  const age=Math.max(0,w.t-w.go+dt), t=clamp(age/w.expiry,0,1);
  return {x:w.mid.x+(w.drift??12)*(t-0.5),y:w.dropY,pick:1.8};
}

export function prepare(cfg) {
  const opts={...defaults,...cfg}, w=opts.natural?natural(opts):yard(opts);
  w.go=opts.prep??8;w.expiry=opts.expiry??40;
  if(opts.natural) {
    const R=w.hero.d.radius,capacity=foes(w).reduce((s,x)=>s+2*(x.d.radius+R),0);
    w.cuts=w.cuts.filter(c=>span(c,R)<=capacity);
  }
  const mode=opts.mode, dry=opts.dry??true;
  opts.mode=opts.preMode??'relaxed';opts.dry=true;
  const brain=pilot(hold,opts);
  const frames=[];
  for(let i=0;i<Math.round(w.go*50);i++) {
    if(opts.trace&&i%5===0)frames.push(snap(w));
    brain.act(w,foes(w));step(w);
  }
  opts.mode=mode;opts.dry=dry;
  return {w,brain,frames};
}

export function snap(w) {
  const crew=foes(w);
  return {t:w.t-w.go,holes:w.cuts.map(c=>bottleneck(c,crew,w.hero.d.radius)),
    s:w.ships.map(s=>s.alive?[s.x,s.y,s.yaw,s.cmd.fire?1:0,s.hull,s.shield,s.vx,s.vy]:null),
    prize:payload(w)};
}

export function shootAt(w,s) {
  const h=w.hero,p=lead(h,s,h.gun.speed), a=headingOf(p.x-h.x,p.y-h.y);
  h.cmd.yaw=aimYaw(h,a);
  h.cmd.fire=dist(h,s)<h.gun.range*.96&&Math.abs(wrap(a-h.yaw))<.025&&clearLine(w,h,s);
}

export function throttle(h,vx,vy) {
  const a=(vx-h.vx)*3+h.vx*h.d.linearDrag,b=(vy-h.vy)*3+h.vy*h.d.linearDrag;
  const s=Math.sin(h.yaw),c=Math.cos(h.yaw),f=(-s*a+c*b)*h.d.mass;
  h.cmd.thrust=clamp(f/(f<0?h.d.rev:h.d.fwd),-1,1);
  h.cmd.strafe=clamp((c*a+s*b)*h.d.mass/h.d.minStrafe,-1,1);
}

