import {dist,headingOf} from '../../petri/core.mjs';

export const carrier={angle:-Math.PI/4,phi:-Math.PI/4,offset:-45,diag:true,approach:19,band:1.2,m:215,
  bearingError:5,jitter:6,spread:1.3,dash:'body',leave:.3,hangar:true};

export function mouth(w){
  const d=w.drum,t=d.a+(w.face+.5)*2*Math.PI/d.n;
  return {x:Math.cos(t),y:Math.sin(t)};
}
function opening(w){
  if(!w.shuffle)return mouth(w);
  const d=w.drum,step=2*Math.PI/d.n,phase=d.a+step/2;
  const t=phase+step*(w.shuffleIndex-Math.round(phase/step));
  return {x:Math.cos(t),y:Math.sin(t)};
}
function slots(w){
  const u=opening(w);
  return [-1.65,1.65].map(q=>({x:6.4*u.x-q*u.y,y:6.4*u.y+q*u.x}));
}

export function ready(w){
  const spots=slots(w);
  for(const s of w.ships)if(s.alive&&s.x*s.x+s.y*s.y<121)
    for(const p of spots)if(dist(p,s)<1.6+s.d.radius)return false;
  return true;
}

export function launchPair(w,rows,c){
  if(rows.length!==2||rows[0].d.mass!==rows[1].d.mass)throw Error('The twin rail takes equal masses');
  const d=w.drum,u=opening(w),p=slots(w),speed=c.eject??16;
  const extra=2*rows[0].d.mass*(6.4**2+1.65**2);
  d.v*=d.I/(d.I+extra);
  for(let j=0;j<2;j++){
    const s=rows[j];s.x=p[j].x;s.y=p[j].y;s.yaw=headingOf(u.x,u.y);
    s.vx=speed*u.x-d.v*s.y;s.vy=speed*u.y+d.v*s.x;
    s.launched=w.t;
  }
  const L=Math.hypot(w.hero.x,w.hero.y)||1;
  const toward=(u.x*w.hero.x+u.y*w.hero.y)/L;
  const s=w.freight;
  const load=w.berthMode?{carried:Math.hypot(s.x-s.start,s.y-s.startY),oldDamage:s.taken}:{};
  w.departures.push({...load,t:w.t,mark:mouth(w).y,ids:rows.map(s=>s.id),x:u.x,y:u.y,hx:w.hero.x,hy:w.hero.y,toward});
  if(w.shuffle)w.shuffleIndex=Math.floor(w.nextDoor()*d.n);
  if(w.effects)w.events.push({t:w.t,e:'sortie',x:u.x,y:u.y});
}

export function reportPort(w){
  const f=w.departures[0],a=w.departures;
  const stats={launches:a.length,firstAt:f?.t,exitX:f?.x,exitY:f?.y,dot:f?.toward,
    pilotY:f?.hy,markY:f?.mark,laneSum:a.reduce((s,e)=>s+e.y,0),near:0,exchange:0,toHero:0,fromHero:0,
    exposed:0,contactTime:10,closeKills:0,rock:0};
  if(w.berthMode){
    stats.pairHit=0;stats.toCargo=0;stats.firstOffset=f?.carried;stats.oldDamage=f?.oldDamage;
  }
  if(!f)return stats;
  for(const e of w.events){
    const t=e.t-f.t;
    if(t<0||t>=10)continue;
    if(e.e==='kill'&&f.ids.includes(e.id))stats.closeKills++;
    if(e.e!=='hit')continue;
    if(e.id===0)stats.exposed+=e.dmg;
    if(w.berthMode&&e.id===w.freight.id&&f.ids.includes(e.by)){stats.pairHit=1;stats.toCargo+=e.dmg;}
    if(e.by===-1&&f.ids.includes(e.id))stats.rock+=e.dmg;
    const toHero=e.id===0&&f.ids.includes(e.by),fromHero=e.by===0&&f.ids.includes(e.id);
    if(toHero||fromHero){
      stats.contactTime=Math.min(stats.contactTime,t);
      stats.exchange++;
      if(t<5)stats.near=1;
      if(toHero)stats.toHero+=e.dmg;
      if(fromHero)stats.fromHero+=e.dmg;
    }
  }
  return stats;
}

