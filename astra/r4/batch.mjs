import fs from 'node:fs';
import {test} from './run.mjs';
const [name,start,N,raw,more='{}']=process.argv.slice(2);
const base=+start,count=+N,plan=JSON.parse(raw),common=JSON.parse(more);
const old=[[426001,426128],[427001,427128],[428001,428064],[429001,429096],[429201,429328]];
if(base<425201||base+count>430000||!count||old.some(([a,b])=>base+count>a&&base<=b))throw Error('Range');
fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
const f=fs.openSync(name+'.csv','wx');
let header=false;
const fmt=v=>typeof v==='number'?+v.toFixed(6):v??'';
for(const [variant,options] of Object.entries(plan)){
  const stats=[];
  for(let i=0;i<count;i++){
    const z={variant,...test(base+i,{...common,...options})};
    if(!header){fs.writeSync(f,Object.keys(z).join(',')+'\n');header=true;}
    fs.writeSync(f,Object.values(z).map(fmt).join(',')+'\n');stats.push(z);
  }
  const avg=fn=>+(stats.reduce((t,z)=>t+fn(z),0)/stats.length).toFixed(2);
  console.log(variant,'deck',avg(z=>z.before),'v',avg(z=>z.speed),'after',avg(z=>z.after),'guard',avg(z=>z.guard),
  'heat',avg(z=>z.charge),'land',avg(z=>z.landed),'pass',avg(z=>z.pass),'damage',avg(z=>z.damage),'kills',avg(z=>z.kills),'shift',avg(z=>z.moved));
}
fs.closeSync(f);

