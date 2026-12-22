// Use Petri's interactive order, including a one-step-old contact pose at command time.
import make,{variants} from './brains/relic.mjs';
import {createWorld,step,foes,rng,aimYaw,over,DT} from '../petri/core.mjs';
import {retrieve} from './reclaim.mjs';
import {writeFileSync} from 'node:fs';

const preset=variants.find(v=>v.arg==='rim');
function play(seed,mu,density){
  const w=createWorld({team:preset.team,density,seed}),h=w.hero,controller=make('rim',{...preset,mu});
  const state={},noise=rng(773*seed+2),queue=[];
  let command;
  for(let tick=0;tick<1500&&!over(w);tick++){
    if(tick===0)controller.act(w,foes(w));
    if(tick%5===0){
      retrieve(w,'brush',state,{preview:.25,cursor:'hull'});
      queue.push({at:tick+10,yaw:h.desiredYaw+noise.gauss()*5*Math.PI/180,
        thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe)});
    }
    if(queue[0]?.at===tick)command=queue.shift();
    h.cmd=command?{...command,yaw:aimYaw(h,command.yaw),fire:false}:{thrust:0,strafe:0,yaw:0,fire:false};
    if(tick>0)controller.act(w,foes(w));
    if(over(w))break;
    step(w);
  }
  return {seed,mu,density,t:w.t,verdict:w.verdict??(h.alive?'timeout':'death'),recovered:w.verdict==='Recovered intact',arrived:w.verdict==='Bastion took it home'};
}
const rows=[];
for(const density of [0,.35])for(const mu of [0,.25])for(let seed=3101;seed<3165;seed++)rows.push(play(seed,mu,density));
writeFileSync('menu_test.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');

