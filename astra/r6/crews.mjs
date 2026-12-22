import {rocksNear} from '../../petri/core.mjs';
import {createSky} from '../../petri/sky.mjs';
import today from '../../petri/brains/today.mjs';
import {inCone} from '../../opus/brains/veil.mjs';
import shared,{settings} from '../r4/shared.mjs';
import {seeing} from '../r4/yard.mjs';
import {make} from './cover.mjs';

export function multiBastion({hatches,...opts}){
  const c={...settings,...opts},mind=make(c),solo=shared({hatches,...opts});
  return {name:'Bastion',act(w,team){
    if(!w.contacts||w.hero.alive&&w.hero.worldSide===undefined)return solo.act(w,team);
    const rows=hatches.map(p=>({...p,r:0}));
    const geometry=new Set();
    const wards=w.ships.filter(s=>s.alive&&s.ward);
    for(const p of [...rows,...wards])for(const k of rocksNear(w,p,33))geometry.add(k);
    // A shooter cannot cover its own ray. Other visible hulls can.
    const view={...w,hero:null,hatches:rows,piers:[...geometry],config:c};
    if(opts.bearings)view.contacts=s=>opts.bearings(w,s,w.contacts(s));
    mind.act(view,team);
  }};
}

export function wire(A,mode='all',options={}){
  const defs=A.crews.map(o=>{
    if(o.name==='veil')return {...o,player:true,sight:(_w,s,q)=>inCone(s,q)};
    if(o.name==='bastion'){
      const brain=mode==='today'?today('bastion'):multiBastion({hatches:A.hatches,focusOnly:mode==='nearest',...options});
      return {...o,brain,sight:seeing};
    }
    return o;
  });
  return createSky(A.w,defs);
}
