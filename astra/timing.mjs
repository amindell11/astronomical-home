import { performance } from 'node:perf_hooks';
import { foes, step, createWorld, aimYaw } from '../petri/core.mjs';
import {install,resolve} from './collar.mjs';
import {scatter, flow} from './dipole.mjs';
import { hold, defaults, yard } from './narrows.mjs';
import { pilot, chase } from './pilot.mjs';
import { net, views, impulse } from './laws.mjs';
import { writeFileSync } from 'node:fs';

function time(cfg, ticks, seed=41) {
  const opts={...defaults,...cfg,N:9,seed,dry:true}, yardCase=opts.map==='yard';
  const w=yardCase?yard(opts):createWorld({seed,density:.35,team:{faction:opts.faction??'shoal',minions:8}});
  w.go=0;w.expiry=30;
  if(opts.goal==='flow')scatter(w,opts);
  if(opts.shape)install(w,opts);
  const team=foes(w), brain=opts.goal==='flow'?flow(opts):pilot(({net,views,impulse,chase,hold})[opts.goal],opts);
  const brainMs=[],frameMs=[],solves=[];
  for(let i=-120;i<ticks;i++) {
    w.hero.cmd.strafe=Math.sin(w.t*2);
    w.hero.cmd.yaw=aimYaw(w.hero,Math.sin(w.t*1.25));
    const t0=performance.now();
    if(opts.shape)resolve(w,opts);
    brain.act(w,team);
    const t1=performance.now();
    step(w);
    const t2=performance.now();
    // A timing run keeps all nine bodies alive. No healing enters gameplay trials.
    for(const s of w.ships){s.alive=true;s.hull=500;s.shield=0;}
    if(i>=0){
      brainMs.push(t1-t0);frameMs.push(t2-t0);
      solves.push(brain.minds?team.filter(s=>brain.minds.get(s.id).updated===w.tick-1).length:0);
    }
  }
  return {cfg,seed,brainMs,frameMs,solves};
}
export const stats=l=>{
  const a=l.slice().sort((x,y)=>x-y),n=a.length;
  const index=q=>a[Math.floor(n*q)];
  return [a.reduce((a,b)=>a+b)/n,index(.5),index(.95),index(.99),a.at(-1)].map(z=>+z.toFixed(3));
};
const [file='timing',ticks=400,raw='[]']=process.argv.slice(2);
const runs=[];
for(const cfg of JSON.parse(raw)){
  const trial=time(cfg,+ticks);runs.push(trial);
  console.log(JSON.stringify(cfg), 'brain',stats(trial.brainMs),'whole',stats(trial.frameMs));
}
writeFileSync(file+'.json',JSON.stringify(runs));

