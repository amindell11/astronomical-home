import {defaults,roster,setup,beforeStep,afterStep} from '../r3/world.mjs';
import {carrier} from '../r3/port.mjs';
import {scene,draw} from '../r3/overlay.mjs';

const live={...defaults,...carrier,lethal:true,gun:1,keep:3,gap:8,bearingError:0,jitter:0,spread:0};
export const variants=[
  {arg:'wheel',label:'Carrier',note:'Face the hub. Boost with W + D or W + A. The next ships come out along the gold rails.'},
  {arg:'notch',label:'Carrier with notches',note:'The same turn. Each shield has a second opening that can catch your hull.'}
].map(v=>({...v,density:.5,team:roster(live)}));

export default function carrierBrain(arg='wheel',options={}){
  const c={...live,...(arg==='notch'?{shape:'open',m:244.17889620948773}:{}),...options};
  let previous;
  function init(w){
    if(w.drum)return;
    setup(w,c);w.config=c;w.effects=true;
  }
  return {name:'Carrier',init,scene,draw,
    act(w){
      init(w);
      if(previous)afterStep(w,previous,c);
      previous=beforeStep(w,c);
    }
  };
}

