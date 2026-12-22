import {clamp,DT,hurt} from '../../petri/core.mjs';

export function before(w){
  return {flight:w.shots,seq:w.shotId,events:w.events.length};
}

function intersects(b,p){
  const x=b.x-p.x,y=b.y-p.y;
  const t=clamp((x*b.vx+y*b.vy)/(b.vx*b.vx+b.vy*b.vy),0,DT);
  return (x-b.vx*t)**2+(y-b.vy*t)**2<=p.d.radius**2+1e-8;
}

export function addImpulse(body,jx,jy){
  body.vx+=jx/body.d.mass;body.vy+=jy/body.d.mass;
}

// Petri leaves the swept segments, including same-tick hits, on the previous flight array.
export function transfer(w,snap,cfg){
  const keep=new Set(w.shots),stats=w.metrics;
  const hits=[];
  for(let i=snap.events;i<w.events.length;i++){
    const e=w.events[i];
    if(e.e==='block'||(e.e==='hit'&&e.by>=0&&e.dmg===w.ships[e.by].gun.dmg))hits.push(e);
  }
  let next=0;
  for(const b of snap.flight){
    const s=b.by,f=s.crew??'blue',V=Math.hypot(b.vx,b.vy);
    const J=cfg.kick*(cfg.fixed??b.dmg),x=J*b.vx/V,y=J*b.vy/V;
    if(b.id>=snap.seq){
      stats[f].shots++;
      if(cfg.recoil!==false)addImpulse(s,-x,-y);
    }
    if(keep.has(b)||b.left<=0)continue;
    const e=hits[next];
    if(!e||e.by!==s.id||!intersects(b,w.ships[e.id]))continue;
    next++;
    const t=w.ships[e.id];
    if(cfg.impact!==false && (t!==w.cargo||cfg.inert!==true))addImpulse(t,x,y);
    if(t===w.cargo) {
      stats[f].hullShots++;
      stats[f].gunX+=x;stats[f].gunY+=y;
      w.events.push({t:w.t,e:'shove',id:t.id,by:s.id,x,y});
    } else if(s.crew&&t.crew&&t.crew!==s.crew) {
      stats[f].strays++;
      w.summary.gunCross+=b.dmg;
      if(w.t-(stats[t.crew].lastStray??-1e3)<=2)w.summary.returnFire++;
      stats[f].lastStray=w.t;
      w.events.push({t:w.t,e:'crossfire',id:t.id,by:s.id,dmg:b.dmg});
      if(cfg.crossDamage!==false&&t.alive){
        hurt(w,t,b.dmg,s);
        if(!t.alive)w.summary.gunDeaths++;
      }
    }
  }
  if(next!==hits.length)throw Error('Unmatched projectile at tick '+w.tick+': '+next+' of '+hits.length+' '+JSON.stringify(hits[next]));
}

