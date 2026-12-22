import {scene,PILOTS} from '../../lead/table.mjs';
import {late} from '../../opus/r3/pilots.mjs';
import {DT,step,foes,dist,headingOf,wrap} from '../../petri/core.mjs';
import shared from './shared.mjs';

export function route(seed,c={},save=0){
  const S=scene(seed,'bastion','new'),{w,J}=S,h=w.hero;
  const crew=c.old?S.b:shared({...c,hatches:J.stops.map(p=>({x:p.x,y:p.y}))});
  const bot=late(PILOTS[c.pilot??'burn'](S),c.delay??.30);
  const frames=[],start=w.t,events=w.events;
  let closest=1e4,hits=0,bumps=0,bounces=0,inside=0,first=-1,entries=0,never=0,inward=0,headed=0,exposed=0,fire=0;
  let target=0,was=false,earliest=0;
  const reached=[-1,-1,-1],finished=[-1,-1,-1];
  while(w.t<(c.limit??150)&&h.alive){
    S.land();bot.act(w,h);
    const team=foes(w);
    crew.act(w,team);
    if(c.mute)for(const s of team)s.cmd.fire=false;
    const A=J.stops[J.i],D=A?dist(h,A):Infinity;
    const dx=A?(A.x-h.x)/(D||1):0,dy=A?(A.y-h.y)/(D||1):0,v=dx*h.vx+dy*h.vy;
    if(A&&D<40&&v>1){inward++;headed+=+(Math.abs(wrap(headingOf(dx,dy)-h.yaw))<.4);}
    if(save&&w.tick%save===0)frames.push({t:w.t,i:J.i,s:w.ships.filter(o=>o.alive).map(s=>[s.id,s.x,s.y,s.yaw,s.d.radius,s.side,s.vx,s.vy,s.mark?.x,s.mark?.y])});
    const begin=events.length;
    const active=w.shots,seq=w.shotId;
    step(w);
    for(const b of active)if(b.id>=seq&&b.by!==h)fire++;
    if(A){
      const d=dist(h,A);
      closest=Math.min(closest,d);
      if(d<7){
        inside+=DT;
        if(!was){entries++;was=true;}
        if(reached[J.i]<0)reached[J.i]=w.t;
      }else was=false;
      const delta=v-(h.vx*dx+h.vy*dy);
      if(delta>1&&team.some(s=>dist(s,h)<=s.d.radius+h.d.radius+.06)){
        hits++;
        if(D>7&&reached[J.i]<0){bumps++;if(v>0&&v-delta<0)bounces++;}
        if(first<0)first=w.t;
      }
    }
    if(J.tick())break;
    if(target!==J.i){finished[target]=w.t;target=J.i;was=false;}
  }
  const row={seed,done:+!!J.done,died:+!h.alive,t:w.t,stops:J.i,damage:h.taken,hits,bumps,bounces,first,entries,inside,closest,
    pointed:headed/Math.max(inward,1),fire,kills:w.ships.filter(s=>s.side===1&&!s.alive).length,arrivals:S.landed,
    r1:reached[0],r2:reached[1],r3:reached[2],f1:finished[0],f2:finished[1],f3:finished[2]};
  return save?{seed,c,row,frames,stops:J.stops}:row;
}

