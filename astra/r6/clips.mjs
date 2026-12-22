import fs from 'node:fs';
import {relay} from './relay.mjs';
import {job} from './job.mjs';

function sampled(sim,source,seed,variant){
  const manifest=JSON.parse(fs.readFileSync(source+'.json'));
  const config={...manifest.config,...manifest.arms[variant]};
  const clip=sim(seed,config,2);
  const [head,...rows]=fs.readFileSync(source+'.csv','utf8').trim().split(/\r?\n/);
  const values=rows.find(r=>r.startsWith(variant+','+seed+',')).split(',');
  head.split(',').forEach((f,i)=>{
    if(!i)return;
    const v=clip.row[f];
    if(v==null&&values[i]==='')return;
    if(!(Math.abs(v-Number(values[i]))<.00000052))throw Error([source,seed,f,v,values[i]].join(' '));
  });
  return {seed,variant,row:clip.row,frames:clip.frames.map(f=>({t:f.t,s:f.s.map(q=>q.slice(0,6)),free:f.free,clean:f.clean,shot:f.shot,hits:f.hits}))};
}
const clips={};
for(const key of ['away','look','other','heavy'])clips[key]=sampled(relay,'relaySoft',445903,key);
for(const key of ['typical_stare','typical_around','typical_straight'])clips[key]=sampled(job,'pylon',446201,key);
fs.writeFileSync('clips.json',JSON.stringify(clips,(k,v)=>typeof v==='number'?+v.toFixed(4):v));
console.log('All seven clips match their complete original rows.');
