import fs from 'node:fs';
import {repeat} from './repeat.mjs';
const [name,start,N,raw,more='{}']=process.argv.slice(2);
const base=+start,count=+N,plan=JSON.parse(raw),common=JSON.parse(more);
if(base<420001||base+count>430000||!count)throw Error('Range');
fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
const f=fs.openSync(name+'.csv','wx');
let header=false;
const fmt=v=>typeof v==='number'?+v.toFixed(6):v??'';
for(const [variant,options] of Object.entries(plan)){
  const rows=[];
  for(let i=0;i<count;i++)for(const sign of [1,-1]){
    const z={variant,...repeat(base+i,{...common,...options,sign})};
    for(let j=0;j<3;j++)for(const k of ['try','range','angle','error'])z[k+j]??=null;
    if(!header){fs.writeSync(f,Object.keys(z).join(',')+'\n');header=true;}
    fs.writeSync(f,Object.values(z).map(fmt).join(',')+'\n');rows.push(z);
  }
  const avg=fn=>+(rows.reduce((t,z)=>t+fn(z),0)/rows.length).toFixed(3);
  console.log(variant,'success',avg(z=>z.success),'alive',avg(z=>z.alive),'half',avg(z=>z.reached),'tries',avg(z=>z.tries),'sec',avg(z=>z.stop),
    'no try',avg(z=>z.tries===0),'wrong',avg(z=>z.wrong),'touch',avg(z=>z.heroBumps>0));
}
fs.closeSync(f);

