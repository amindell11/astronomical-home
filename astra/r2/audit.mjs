import {readFileSync,writeFileSync,readdirSync} from 'node:fs';
import {run} from './trial.mjs';
const counted=new Map(),rows=[];
const invalid=new Set(['explore','first','shots1','veil1','veil2','fieldscan','snapscan','crossover','snap2','more','hardware','dead_probe','response']);
const keys=['crew','bot','same','seconds','density','kick','armor','recoil','impact','model','outerOnly','aimNear','retarget','driveHull','factorPace','crewArmor','reinforce','interval','aimNoise','death','silent','friendlyOnly','clusters','skew','stand','lastSide','gun','free','order','fixed','field','radial'];
for(const name of readdirSync('.').filter(n=>n.endsWith('.jsonl')).sort()){
  if(invalid.has(name.slice(0,-6)))continue;
  const data=readFileSync(name,'utf8').trim().split('\n').map(JSON.parse);
  const cells=new Set();
  for(const r of data) {
    if(!r.metrics||!Number.isFinite(r.t))throw Error('bad row in '+name);
    const k=JSON.stringify(keys.map(p=>r[p]));
    if(cells.has(k))continue;cells.add(k);
    const next=run({...r,trace:false}).row;
    const diff=['t','taken','xFinal','yFinal','peak','path','breaks'].filter(p=>!(Math.abs(next[p]-r[p])<1e-6));
    if(r.result!==next.result)diff.push('result');
    rows.push({name,seed:r.seed,crew:r.crew,bot:r.bot,diff});
  }
  counted.set(name,{trials:data.length,checked:cells.size});console.log(name,cells.size);
}
const checks=rows.length,trials=[...counted.values()].reduce((s,a)=>s+a.trials,0);
const failed=rows.filter(r=>r.diff.length);
writeFileSync('audit.json',JSON.stringify({trials,checks,failed,files:Object.fromEntries(counted)},null,2));
console.log(trials,checks,failed.length);
if(failed.length)process.exitCode=1;

