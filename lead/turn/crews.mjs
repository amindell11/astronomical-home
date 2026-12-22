import {rocksNear} from '../../petri/core.mjs';
import {createSky} from '../../petri/sky.mjs';
import today from '../../petri/brains/today.mjs';
import {inCone} from '../../opus/brains/veil.mjs';
import shared,{settings} from '../../astra/r4/shared.mjs';
import {seeing} from '../../astra/r4/yard.mjs';
import {trimSample} from '../../astra/sight.mjs';
import {make} from './cover.mjs';

export function multiBastion({hatches,...opts}){
  const c={...settings,...opts},mind=make(c),solo=shared({hatches,...opts});
  return {name:'Bastion',act(w,team){
    const native=w.hero.alive&&w.hero.worldSide===undefined;
    if(!w.contacts||native&&!opts.singleTest)return solo.act(w,team);
    if(native)for(const s of team){
      trimSample(w,s);
      if(!opts.rockSight&&s.seesFoe&&!seeing(w,s,w.hero)){
        s.seesFoe=false;
        if(s.seen.length&&s.seen.at(-1).t>=w.t-.02000001)s.seen.pop();
      }
    }
    const rows=hatches.map(p=>({...p,r:0}));
    const geometry=new Set();
    const wards=w.ships.filter(s=>s.alive&&s.ward);
    for(const p of [...rows,...wards])for(const k of rocksNear(w,p,33))geometry.add(k);
    // A shooter cannot cover its own ray. Other visible hulls can.
    const view={...w,hero:native?w.hero:null,hatches:rows,piers:[...geometry],config:c};
    if(opts.bearings)view.contacts=s=>opts.bearings(w,s,w.contacts(s));
    mind.act(view,team);
  }};
}

export function wire(A,mode='all',options={}){
  const defs=A.crews.map(o=>{
    if(o.name==='veil')return {...o,player:true,sight:(_w,s,q)=>inCone(s,q)};
    if(o.name==='bastion'){
      const brain=mode==='today'?today('bastion'):multiBastion({hatches:A.hatches,focusOnly:mode==='nearest',...options});
      return {...o,brain,sight:options.rockSight?undefined:seeing};
    }
    return o;
  });
  return createSky(A.w,defs);
}
