// Local test copy of astra/r4/shared.mjs wired to the side-relative shield copy. Original untouched.
import {rocksNear} from '../petri/core.mjs';
import {defaults,seeing} from '../astra/r4/yard.mjs';
import {make} from './astra_shield_sidefix.mjs';
import {trimSample} from '../astra/sight.mjs';

export const settings={...defaults,scatter:13,focus:.22,fireRisk:.48,area:true,behind:true,
  horizon:8,skin:.45,coast:.45,close:.8,predict:1,cooling:.1,flare:8};

// The caller owns the world, damage, props, cable and arrivals. Only pilots passed to act receive commands.
export default function shared({hatches=[],...options}={}){
  const c={...settings,...options},mind=make(c),known=new WeakSet();
  return {name:'Bastion',act(w,team){
    const crew=team.filter(s=>s.alive&&!s.fixture&&!s.ward);
    const points=typeof hatches==='function'?hatches(w):hatches;
    const rows=points.map(p=>({x:p.x,y:p.y,r:0}));
    const bodies=w.ships.filter(s=>s.alive&&s.ward);
    const geometry=new Set();
    for(const p of [...bodies,...rows])for(const b of rocksNear(w,p,33))geometry.add(b);
    const view={...w,hatches:rows,piers:[...geometry],cargo:w.cargo?.ward?null:w.cargo,
      briefing:{...w.briefing,t:-1e4},config:c};
    for(const s of crew){
      if(!known.has(s)){known.add(s);s.mark=null;s.threat=0;s.known=null;}
      trimSample(w,s);
      if(s.seesFoe&&!seeing(w,s,w.hero)){
        s.seesFoe=false;
        if(s.seen.length&&s.seen.at(-1).t>=w.t-.02000001)s.seen.pop();
      }
    }
    mind.act(view,crew);
  }};
}

