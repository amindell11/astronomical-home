import fs from 'node:fs';
import {test} from './test.mjs';
const [name,start,N,raw,more='{}']=process.argv.slice(2);
const base=+start,count=+N,plan=JSON.parse(raw),common=JSON.parse(more);
if(base<420001||base+count>430000||!count)throw Error('Range');
fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
const f=fs.openSync(name+'.csv','wx');
let header=false;
const fmt=v=>typeof v==='number'?+v.toFixed(6):v??'';
for(const [variant,options] of Object.entries(plan)){
  const stats=[];
  for(let i=0;i<count;i++)for(const sign of options.signs??common.signs??[1,-1]){
    const z={variant,...test(base+i,{...common,...options,sign})};
    if(!header){fs.writeSync(f,Object.keys(z).join(',')+'\n');header=true;}
    fs.writeSync(f,Object.values(z).map(fmt).join(',')+'\n');stats.push(z);
  }
  const avg=fn=>+(stats.reduce((t,z)=>t+fn(z),0)/stats.length).toFixed(2);
  console.log(variant,'early',avg(z=>(z.earlyY??0)*z.sign),'at60',avg(z=>z.y*z.sign),'time',avg(z=>z.toward-z.away),
    'in',avg(z=>z.hit),'return',avg(z=>z.returned),'bump',avg(z=>z.heroBumps),
    'kpm',avg(z=>z.kills*60/z.t),'waves',avg(z=>z.post),'dead',avg(z=>z.died),'absent',avg(z=>z.out));
}
fs.closeSync(f);

