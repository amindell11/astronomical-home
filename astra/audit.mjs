// Optional full replay of the stored hull experiments. No simulation files are overwritten.
import {readdirSync,readFileSync,writeFileSync} from 'node:fs';
import {runTow} from './tow_run.mjs';
const audit=[],fields=['cause','t','taken','near','endX','endY','peakSpeed'];
for(const file of readdirSync('.').filter(f=>f.endsWith('.jsonl')).sort()){
  const text=readFileSync(file,'utf8').trim();
  if(!text.includes('"peakSpeed":'))continue;
  const rows=text.split('\n').map(JSON.parse);
  const problems=[];
  for(const [i,r] of rows.entries()){
    const out=runTow({...r,trace:false}).row;
    const changed=fields.filter(k=>typeof r[k]==='string'?r[k]!==out[k]:!(Math.abs(r[k]-out[k])<1e-7));
    if(changed.length)problems.push({row:i+1,seed:r.seed,changed});
  }
  audit.push({file,trials:rows.length,problems});
  console.log(file,rows.length,'disagreements',problems.length);
}
writeFileSync('audit.json',JSON.stringify({fields,audit},null,2));
if(audit.some(a=>a.problems.length))process.exitCode=1;

