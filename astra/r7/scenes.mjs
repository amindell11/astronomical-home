import fs from 'node:fs';
import {run} from './run.mjs';
import {load} from './trace.mjs';
const archive={},seed=448202,source=load('length_typical');
const logs=fs.readFileSync('trace18.jsonl','utf8').trim().split(/\r?\n/).map(JSON.parse);
for(const [variant,args]of Object.entries(source.arms)){
  const clip=run(seed,{...source.config,...args},2);
  source.check(variant,clip.row);
  const {row,frames,centre,rock}=clip;
  const events=logs.find(x=>x.seed===seed&&x.variant===variant).bullets;
  const v=frames.map(f=>({t:f.t,s:f.s.map(s=>s.slice(0,6)),shot:f.shot,hp:f.amount,eyes:f.eyes,alert:f.alert}));
  archive[variant]={row,centre,rock,events,frames:v};
}
const a=archive.rear_240.frames.filter(q=>q.t<archive.rear_240.row.done-.001);
for(const key of ['rear_480','rear_720']){
  const p=archive[key].frames.slice(0,a.length);
  for(let k=0;k<a.length;k++)if(JSON.stringify(p[k].s)!==JSON.stringify(a[k].s))throw Error('Pre-break motion changed');
}
fs.writeFileSync('scene.json',JSON.stringify(archive,(k,v)=>typeof v==='number'?+v.toFixed(3):v));
console.log('Three matched sky trajectories identical to the 240 break. Six source rows reproduced.');
