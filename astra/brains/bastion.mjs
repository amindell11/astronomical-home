import {step} from '../../petri/core.mjs';
import {init as start,prepare,finish,roster} from '../r4/yard.mjs';
import {make} from '../r4/shield.mjs';
import {settings} from '../r4/shared.mjs';
import {scene,draw} from '../r4/display.mjs';
import {press} from '../r4/trawl.mjs';
export {default as shared} from '../r4/shared.mjs';

const live={...settings,trawl:true,podR:1.6,podM:800,gun:1,lethal:true};
export const variants=[{arg:'ferry',label:'Bastion · The crossing',density:.47,team:roster(live),
  note:'Get the white lifeboat to rest in the blue shadow. E hooks at the cursor. E again throws. Wait 6.5 s to let go.'}];

export default function bastion(arg='ferry',options={}){
  const c={...live,...options},controller=make(c);
  let previous;
  function think(w){return prepare(w,c,(world,ships)=>controller.act(world,ships));}
  function init(w){
    if(w.config===c)return;
    start(w,c);
    const h=w.hero;h.yaw=Math.PI;
    w.rounds=[];w.input={};
    const control=h.cmd;
    h.cmd={thrust:0,strafe:0,yaw:0,fire:false};h.cloaked=true;
    for(let i=0;i<Math.round(c.warm/.02);i++){
      const snap=think(w);step(w);finish(w,snap,c);
    }
    h.cloaked=false;h.cmd=control;
  }
  return {name:'Bastion · The crossing',init,scene,draw,act(w){
    init(w);
    if(previous)finish(w,previous,c);
    if(w.rounds.length&&w.rounds[0]<=w.t)w.rounds.shift();
    const q=w.input.request;w.input.request=null;
    if(q&&w.hero.alive){
      if(w.trawl.cable)press(w,q);
      else if(!w.trawl.flight&&w.rounds.length<3&&w.t>=(w.nextHook??0)){
        w.trawl={};press(w,q);
        w.rounds.push(Math.max(w.t,w.rounds.at(-1)??0)+6);
        w.nextHook=w.t+.6;
      }
    }
    previous=think(w);
  }};
}

