import { createWorld, rng, headingOf, dist, foes } from '../petri/core.mjs';
import { bottleneck } from './bridge.mjs';
export function passWorld({seed=1,N=5,width=25,aimLoose=1.8,faction='bastion',hero='Vanguard',start='scatter'}={}) {
  const w=createWorld({seed,team:{faction,minions:N-1},density:0,aimLoose,hero});
  // Keep both discs wholly in their Petri cells so broadphase queries see the rims.
  const R=3.2, D=width+2*R, x0=Math.round(D/14)%2?0:7, y0=35, rand=rng(seed*107+62);
  w.posts=[-1,1].map(side=>({x:x0+side*D/2,y:y0,r:R}));
  w.density=Number.MIN_VALUE;w.mid={x:x0,y:y0};w.width=width;
  w.hero.x=w.briefing.x=x0;
  for(const o of w.posts) {
    if(Math.floor((o.x-o.r)/14)!==Math.floor((o.x+o.r)/14)) throw Error('post crosses a cell');
    w.cells.set(Math.floor(o.x/14)+','+Math.floor(o.y/14),[o]);
  }
  const placed=[...w.posts];
  for(const s of foes(w)) {
    if (start==='line') {
      s.x=x0+((s.id-0.5)/N-0.5)*(width-1);
      s.y=y0;
    } else {
      let i=0;
      do {
        s.x=x0+(rand()-0.5)*(width-2);
        s.y=y0+(rand()-0.5)*16;
        if(++i>800) throw Error('crowded');
      } while(placed.some(q=>dist(q,s)<s.d.radius+(q.r??q.d.radius)+0.8));
    }
    s.yaw=headingOf(x0-s.x,-s.y);placed.push(s);
  }
  if (bottleneck(w.posts,[],w.hero.d.radius) < 1) throw Error('invalid pass');
  return w;
}

