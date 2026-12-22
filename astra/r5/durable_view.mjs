import fs from 'node:fs';
import {permanent} from './durable.mjs';
const plan=JSON.parse(fs.readFileSync('wreck.json','utf8'));
const [header,...lines]=fs.readFileSync('wreck.csv','utf8').trim().split(/\r?\n/);
const names=header.split(',');
const rows=lines.map(line=>Object.fromEntries(line.split(',').map((v,i)=>[names[i],v])));
const clips={};
for(const k of ['both','bastion','shoal','war','noFire']){
  const a=permanent(plan.base,plan.plan[k],10);
  const r=rows.find(z=>z.variant===k&&+z.seed===plan.base);
  for(const [key,v] of Object.entries(r)){
    if(key==='variant'||!v)continue;
    if(isNaN(+v)?v!==a.row[key]:!(Math.abs(a.row[key]-Number(v))<.000001))throw Error(k+' '+key);
  }
  clips[k]={row:a.row,frames:a.frames.map(f=>({t:f.t,s:f.s.map(s=>s.slice(0,6)),rope:f.rope.map(r=>r.slice(0,2)),shot:f.shot})),
    pile:a.pile,rock:a.rock,score:['shade','pile','none'].map(status=>rows.filter(z=>z.variant===k&&z.end===status).length)};
  console.log(k,a.row.at,a.row.end);
}
fs.writeFileSync('durable-scenes.json',JSON.stringify(clips,(k,v)=>typeof v==='number'?+v.toFixed(3):v));

