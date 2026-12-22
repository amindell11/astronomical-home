import {performance} from 'node:perf_hooks';
import {step,foes} from '../../petri/core.mjs';
import {create,plan,settle,defaults,common} from './game.mjs';
import {player} from './pilots.mjs';
import {writeFileSync} from 'node:fs';
const rows=[];
for(const f of ['bastion','shoal','veil','both']){
  const blocks=[];
  for(let trial=-2;trial<10;trial++){
    const cfg={...defaults,...common,N:8,crew:f,seed:419301+trial+2,bot:f==='both'?'north':'lean',clusters:f==='both',y:f==='both'?-9:-25,friendlyOnly:f==='both'};
    const w=create(cfg),bot=player(cfg);
    let done;
    for(let i=0;i<240&&!done;i++){
      bot(w);
      const n=foes(w).length;
      const a=performance.now(),snap=plan(w,cfg),b=performance.now();
      step(w);
      const c=performance.now();done=settle(w,snap,cfg);const d=performance.now();
      if(trial>=0&&n===9)blocks.push({tick:i,seed:cfg.seed,all:d-a,brain:b-a+d-c});
    }
  }
  for(const key of ['brain','all']){
    const a=blocks.map(b=>b[key]).sort((x,y)=>x-y);
    console.log(f,key,a.length,(a.reduce((x,y)=>x+y,0)/a.length).toFixed(4),a[Math.floor(.95*a.length)].toFixed(4));
  }
  rows.push({crew:f,blocks});
}
writeFileSync('cost.json',JSON.stringify(rows));

