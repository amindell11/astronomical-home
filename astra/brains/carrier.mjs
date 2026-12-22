import {defaults,roster,setup,beforeStep,afterStep} from '../r3/world.mjs';
import {carrier} from '../r3/port.mjs';
import {scene,draw} from '../r3/overlay.mjs';
import {releaseCargo} from '../r3/cargo.mjs';

const live={...defaults,...carrier,lethal:true,gun:1,keep:3,gap:8,bearingError:0,jitter:0,spread:0};
const shelter={...live,offset:135,berth:20,cargoAt:.02,keep:2,gap:2};
const drive={...live,law:'power',phi:.55,speed:.4,cargoAt:12,keep:2,gap:2};
const opposed={...live,even:true,N:4,keep:2,gap:2,mix:[['power',.55],['quiet',.08]]};
export const variants=[
  {arg:'wheel',label:'Carrier',note:'Face the hub. Boost with W + D or W + A. The next ships come out along the gold rails.'},
  {arg:'notch',label:'Carrier with notches',note:'The same turn. Each shield has a second opening that can catch your hull.'}
].map(v=>({...v,density:.5,team:roster(live)}));
variants.unshift({arg:'berth',label:'Protect the disabled ship',note:'Face the hub. Boost with W + D to swing the gold rails away from the green ship.',team:roster(shelter),density:.5});
variants.push({arg:'spin',label:'Reverse the wheel',note:'Boost against the spin. At 12 s a disabled ship comes from the right.',team:roster(drive),density:.5});
variants.push({arg:'both',label:'Two crews on the wheel',note:'Pink drives it. Green brakes it. Shoot either crew and watch the wheel.',team:roster(opposed),density:.5});

export default function carrierBrain(arg='wheel',options={}){
  const c={...({both:opposed,berth:shelter,spin:drive}[arg]??live),...(arg==='notch'?{shape:'open',m:244.17889620948773}:{}),...options};
  let previous;
  function init(w){
    if(w.drum)return;
    setup(w,c);w.config=c;w.effects=true;w.berthMode=!!c.berth;
  }
  return {name:'Carrier',init,scene,draw,
    act(w){
      init(w);
      if(previous)afterStep(w,previous,c);
      if(c.cargoAt&&!w.freight&&w.t>=c.cargoAt-1e-6)releaseCargo(w,c);
      previous=beforeStep(w,c);
    }
  };
}

