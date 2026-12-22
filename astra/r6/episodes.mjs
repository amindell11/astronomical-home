import {DT,wrap,headingOf,clamp} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {blocked} from '../r4/rays.mjs';

function arc(s,p){
  const x=p.x-s.x,y=p.y-s.y,d=Math.hypot(x,y);
  if(d>=s.gun.range)return -1;
  const error=wrap(headingOf(x,y)-s.yaw);
  return Math.exp(-.5*(error/settings.focus)**2)*clamp((60-d)/15,0,1);
}
function covered(s,p,mark=false){
  const o=mark?s.mark:s;
  if(!o||mark&&o.body)return false;
  return blocked({x:p.x,y:p.y,nx:0,ny:1,L:26,slope:settings.cloud,skin:settings.skin},
    s,o.x,o.y,s.d.radius)>.5;
}
function cannotDodge(q,b,start,tick){
  const n=tick-start.tick,d=q.d.linearDrag,k=1/(1+DT*d),u=(1-k**n)/d;
  const a=Math.hypot(Math.max(q.d.fwd,q.d.rev),q.d.maxStrafe)/q.d.mass;
  const reach=a*DT/(1-k)*(n*DT-u);
  const x=start.x+u*start.vx-b.x,y=start.y+u*start.vy-b.y;
  const dx=-DT*b.vx,dy=-DT*b.vy,t=clamp((x*dx+y*dy)/(dx*dx+dy*dy),0,1);
  const gap=Math.hypot(x-t*dx,y-t*dy);
  return {time:n*DT,reach,gap,locked:+(reach+gap<q.d.radius)};
}
export function watch(){
  const states=Array.from({length:10},()=>({holds:new Map(),pending:[],bare:0}));
  const shots=[],returns=[];
  const row={lostPoint:0,unguarded:0,sameBack:0,turnBack:0,plannedBack:0,firstReturn:null,locked:0,fast:0};
  return {shots,returns,row,
    impact(q,b,start,tick){
      const hit=cannotDodge(q,b,start,tick);
      shots.push({...hit,id:q.id,source:b.by.id,t:tick*DT});
      row.locked+=hit.locked;row.fast+=+(hit.time<q.aim.delay);
    },
    watch(A,sky){
      const {w,B,S,deck}=A;
      const guards=B.filter(q=>q.alive),guns=S.filter(q=>q.alive);
      if(!guards.length)return;
      for(let j=0;j<deck.length;j++){
        const p=deck[j],a=states[j],holding=guards.filter(q=>covered(q,p));
        const free=!holding.length&&!covered(w.prize,p);
        if(free)a.bare++;else a.bare=0;
        for(const [s,h]of a.holds){
          if(!s.alive||!holding.includes(s)){
            if(s.alive&&h.time>=25&&free){
              const incoming=guns.filter(g=>arc(g,p)>=settings.fireRisk);
              if(incoming.length){
                a.pending.push({actor:s,t:w.tick,orig:incoming.map(g=>[g,g.yaw]),empty:false,
                  out:h.away!==null&&w.tick-h.away<=settings.step,
                  saw:incoming.some(g=>s.gunSources?.includes(g.id))});
                row.lostPoint++;
              }
            }
            a.holds.delete(s);
          }
        }
        for(const s of holding){
          let h=a.holds.get(s);
          if(!h){h={time:0,away:null};a.holds.set(s,h);}
          h.time++;
          if(s.mark&&!covered(s,p,true))h.away=w.tick;
        }
        a.pending=a.pending.filter(e=>{
          const s=e.actor;
          if(w.tick-e.t>settings.horizon/DT||!s.alive)return false;
          if(!e.empty&&a.bare>=25){e.empty=true;row.unguarded++;}
          if(!e.empty&&!free)return false;
          if(!e.empty)return true;
          const turned=e.orig.find(([g,a0])=>g.alive&&arc(g,p)>=0&&arc(g,p)<.02&&Math.abs(wrap(g.yaw-a0))>settings.focus);
          if(turned&&!e.returnAt&&covered(s,p,true))e.inward=true;
          if(!holding.includes(s)){e.returnAt=null;return true;}
          if(e.returnAt==null){e.returnAt=w.tick;e.turned=turned?.[0];e.inward||=!!turned&&covered(s,p,true);}
          if(w.tick-e.returnAt<24)return true;
          row.sameBack++;
          const moved=!!e.turned&&e.turned.alive;
          const decided=!!(moved&&e.saw&&e.out&&e.inward);
          if(moved)row.turnBack++;
          if(decided){row.plannedBack++;row.firstReturn??=e.returnAt*DT;}
          returns.push({id:s.id,hatch:j,start:e.t*DT,back:e.returnAt*DT,turned:moved,aimed:e.saw,
            leftOnPurpose:e.out,planned:e.inward??false,both:decided,by:e.turned?.id});
          return false;
        });
      }
    }
  };
}
