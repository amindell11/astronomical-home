import fs from 'node:fs';
import {run} from './sector.mjs';
const [name,start,n,params,general='{}']=process.argv.slice(2);
const base=+start,count=+n,plan=JSON.parse(params),common=JSON.parse(general);
if(base<431001||base+count>440000||!count)throw Error('Range');
fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
const f=fs.openSync(name+'.csv','wx');
const fmt=v=>typeof v==='number'?+v.toFixed(6):v??'';
let header;
for(const [variant,over] of Object.entries(plan)){
  let rows=[];
  for(let i=0;i<count;i++){
    const z={variant,...run(base+i,{...common,...over})};
    const keys=Object.keys(z).join(',');
    if(!header){header=keys;fs.writeSync(f,keys+'\n');}
    if(keys!==header)throw Error('Field mismatch '+variant);
    fs.writeSync(f,Object.values(z).map(fmt).join(',')+'\n');rows.push(z);
  }
  const avg=g=>+(rows.reduce((v,z)=>v+g(z),0)/count).toFixed(2);
  const owners=k=>rows.map(z=>z[k][0]).join('');
  console.log(variant,owners('first'),owners('end'),'dead',avg(z=>z.dead),'pull',avg(z=>z.pull),
    'push',avg(z=>z.push),'shots',avg(z=>z.sShots+z.bShots),'meet',avg(z=>z.overlap),'travel',avg(z=>z.travel));
}
fs.closeSync(f);

