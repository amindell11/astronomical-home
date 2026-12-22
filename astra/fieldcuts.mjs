import { createWorld, rocksNear, rng, dist, headingOf, foes } from '../petri/core.mjs';

function solid(a,b,items,r) {
  const dx=b.x-a.x,dy=b.y-a.y, len=dx*dx+dy*dy;
  return items.some(q=>{
    if(q===a||q===b)return false;
    const f=((q.x-a.x)*dx+(q.y-a.y)*dy)/len;
    return 0<f&&f<1&&Math.hypot(q.x-a.x-f*dx,q.y-a.y-f*dy)<q.r+r;
  });
}

// Each candidate is an unobstructed segment between opposite sides of a known approach.
export function scan(rocks,homeY,r) {
  const cuts=[];
  for(const a of rocks)for(const b of rocks) {
    if(a.x>=0||b.x<=0)continue;
    const d=dist(a,b),width=d-a.r-b.r;
    const f=-a.x/(b.x-a.x),atY=a.y+f*(b.y-a.y);
    if(atY<=0||atY>=homeY||d*f<a.r+r||d*(1-f)<b.r+r)continue;
    if(solid(a,b,rocks,r))continue;
    const c=[a,b];c.atY=atY;c.width=width;
    cuts.push(c);
  }
  return cuts.sort((a,b)=>a.atY-b.atY);
}
export function natural({seed=1,N=5,density=.35,hero='Vanguard',aimLoose=1.8}) {
  const w=createWorld({seed,density,team:{faction:'bastion',minions:N-1},hero,aimLoose});
  const center={x:0,y:32};
  const rocks=rocksNear(w,center,48);
  w.dropY=60;
  for(let i=0;rocks.some(a=>Math.hypot(a.x,a.y-w.dropY)<a.r+3);i++) {
    if(i>19)throw Error('cargo placement');
    w.dropY=60+(i%2?1:-1)*(1+Math.floor(i/2));
  }
  w.chart=rocks;w.cuts=scan(rocks,w.dropY,w.hero.d.radius);
  w.mid={x:0,y:0};w.drift=0;
  const placed=[...rocks],random=rng(seed*107+62);
  for(const s of foes(w)) {
    let n=0;
    do {
      s.x=(random()-.5)*24;s.y=32+(random()-.5)*16;
      if(++n>800)throw Error('crew placement');
    }while(placed.some(a=>dist(a,s)<s.d.radius+(a.r??a.d.radius)+.8));
    s.yaw=headingOf(-s.x,-s.y);placed.push(s);
  }
  return w;
}

export function census(w) {
  const r=w.hero.d.radius, crew=foes(w);
  return [5,4,3,2,1].map(n=>{
    const cap=2*r+crew.slice(0,n).reduce((a,u)=>a+2*(u.d.radius+r),0);
    const i=w.cuts.findIndex(c=>c.width<=cap);
    const c=w.cuts[i];
    return {n,cap,i,width:c?.width,y:c?.atY??w.dropY};
  });
}

