import fs from 'node:fs';
import {assay} from './wall.mjs';
const fmt=(k,v)=>typeof v==='number'?+v.toFixed(3):v;
const saved={};
const {plan}=JSON.parse(fs.readFileSync('opening.json'));
const [names,...rows]=fs.readFileSync('opening.csv','utf8').trim().split(/\r?\n/);
for(const name of ['pull','empty','outside','both_throw','both_fake','both_burn','solo_throw','solo_burn']){
  const seed=438001,r=assay(seed,plan[name],3);
  const a=rows.find(v=>v.startsWith(name+','+seed+',')).split(',');
  names.split(',').forEach((k,i)=>{if(i&&a[i]&&!(Math.abs(Number(a[i])-r.row[k])<.000001))throw Error(name+' '+k);});
  saved[name]=r;
}
fs.writeFileSync('wall-frames.json',JSON.stringify(saved,fmt));

