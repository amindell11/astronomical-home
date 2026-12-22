import {nose,rocksNear} from '../../petri/core.mjs';
import shared from '../r4/shared.mjs';
import {settings} from '../r4/shared.mjs';
import {make as original} from '../r4/shield.mjs';
import {make} from './guard.mjs';
import {seeing} from '../r4/yard.mjs';
import {trimSample} from '../sight.mjs';

export function marks(team,actor,edge){
  const list=[];
  if(!edge)return list;
  for(const q of team)if(q!==actor&&q.alive){
    const n=nose(q),r=q.d.radius;
    list.push({x:q.x+edge*n.x*r,y:q.y+edge*n.y*r,r:0});
  }
  return list;
}

export function shoulder({hatches,edge=0,...options}={}){
  if(options.fast)return quick(hatches,edge,options);
  let extra=[];
  const mind=shared({...options,hatches:()=>[...hatches,...extra]});
  return {name:'Bastion / moving hatch',act(w,team){
    for(const s of team){
      extra=marks(team,s,edge);
      mind.act(w,[s]);
    }
  }};
}

export function ferryMind(c){
  const b=original(c);
  if(!c.edgeSign)return b;
  return {act(w,team){
    for(const s of team){
      const hatches=[...w.hatches,...marks(team,s,c.edgeSign)];
      b.act({...w,hatches},[s]);
    }
  }};
}


function quick(hatches,edge,options){
  const c={...settings,...options},brain=make(c),known=new WeakSet();
  return {name:'Bastion',act(w,team){
    const fixed=hatches.map(o=>({x:o.x,y:o.y,r:0}));
    const bodies=w.ships.filter(o=>o.alive&&o.ward);
    for(const s of team){
      if(!known.has(s)){known.add(s);s.mark=null;s.threat=0;s.known=null;}
      trimSample(w,s);
      if(s.seesFoe&&!seeing(w,s,w.hero)){
        s.seesFoe=false;
        if(s.seen.length&&s.seen.at(-1).t>=w.t-.02000001)s.seen.pop();
      }
      const full=[...fixed,...marks(team,s,edge)];
      const points=c.split==='trigger'?fixed:full;
      const triggerHatches=c.split==='move'?fixed:c.split==='trigger'?full:null;
      const geometry=new Set();
      for(const p of [...bodies,...points])for(const b of rocksNear(w,p,33))geometry.add(b);
      const view={...w,hatches:points,triggerHatches,piers:[...geometry],cargo:w.cargo?.ward?null:w.cargo,
        briefing:{...w.briefing,t:-1e4},config:c};
      brain.act(view,[s]);
    }
  }};
}
