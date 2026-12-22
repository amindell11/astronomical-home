import fs from 'node:fs';
import {straight} from './straight.mjs';
import {passage} from './passage.mjs';
const [name,start,N,raw,settings='{}']=process.argv.slice(2);
const base=+start,count=+N,plan=JSON.parse(raw),common=JSON.parse(settings);
if(base<431001||base+count>440000||!count)throw Error('Range');
fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
const f=fs.openSync(name+'.csv','wx');
const route=common.study==='route'?(await import('./route.mjs')).route:null;
let header=null;
const fmt=x=>typeof x==='number'?+x.toFixed(6):x??'';
for(const [variant,options] of Object.entries(plan)){
  const rows=[];
  for(let i=0;i<count;i++)for(const reverse of common.study?[false]:[false,true]){
    const run=common.study==='ferry'?passage:route??straight;
    const z={variant,...run(base+i,{...common,...options,reverse})};
    const keys=Object.keys(z).join(',');
    if(!header){header=keys;fs.writeSync(f,keys+'\n');}
    if(header!==keys)throw Error('Shape mismatch');
    fs.writeSync(f,Object.values(z).map(fmt).join(',')+'\n');rows.push(z);
  }
  const avg=k=>+(rows.reduce((s,r)=>s+r[k],0)/rows.length).toFixed(3);
  if(common.study==='route')console.log(variant,'done',avg('done'),'dead',avg('died'),'stops',avg('stops'),'hurt',avg('damage'),'bump',avg('bumps'),'bounce',avg('bounces'),'aim',avg('pointed'),'t',avg('t'));
  else if(common.study==='ferry')console.log(variant,'finish',avg('finish'),'stay',avg('stay'),'deaths',avg('died'));
  else{
    const split=k=>[0,1].map(d=>+rows.filter(r=>r.reverse===d).reduce((s,r)=>s+r[k]/count,0).toFixed(2)).join('/');
    console.log(variant,'reach',split('entered'),'hit',split('ahead'),'bounce',split('bounce'),'cover',split('guard'),'work',split('worked'));
  }
}
fs.closeSync(f);

