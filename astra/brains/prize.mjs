import {defaults,common,roster,setup,plan,settle} from '../r2/game.mjs';
import {scene,draw} from '../r2/overlay.mjs';

export const variants=[
  {arg:'bastion',label:'Bastion pushes',note:'Four ships, one prize. Bring gold to blue. Every shot pushes and kicks back.'},
  {arg:'shoal',label:'Shoal tows',note:'Same prize. The cables stretch and snap. Get gold to blue.'},
  {arg:'veil',label:'Veil repels',note:'Same prize. Green pressure pushes without contact. Get gold to blue.'},
].map(v=>({...v,team:roster(defaults)}));

export default function prize(arg='bastion',options={}){
  const cfg={...defaults,...common,crew:arg,...options};
  let previous=null;
  function init(w){if(!w.cargo)setup(w,cfg);}
  return {name:'Shared prize / '+arg,init,scene,draw,
    act(w){
      init(w);
      if(previous&&!w.verdict){
        const result=settle(w,previous,cfg);
        if(result&&result!=='death')w.verdict=result==='blue'?'You recovered the hull':result==='wreck'?'The hull broke up':result[0].toUpperCase()+result.slice(1)+' delivered';
      }
      previous=plan(w,cfg);
    }
  };
}

