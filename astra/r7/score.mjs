import {run} from './run.mjs';
import {open} from '../r6/writers.mjs';
import fs from 'node:fs';

const base=448101;
const routes={
  burn:{pilot:'around'},
  coast:{pilot:'coast',missiles:'stuck'},
  mixed:{pilot:'pulse',after:true,push:1.05,dx:12,dy:21,corner:6}
};
const config={distance:85,layout:'rear',hp:240,cap:26};
const hands=['typical','best10'];
const pilots={};
for(const hand of hands)for(const [name,route] of Object.entries(routes))pilots[hand+'_'+name]={...route,hands:hand};
const enough=(arm,sum,n)=>Math.max(sum[arm+'_burn'],sum[arm+'_coast'])>=25||n-sum[arm+'_mixed']>=15;
const [mode='main',arg='']=process.argv.slice(2);

if(mode==='main'){
  const rows=[],totals=Object.fromEntries(Object.keys(pilots).map(key=>[key,0]));
  let count=0;
  while(count<48&&!hands.every(hand=>enough(hand,totals,count))){
    for(const [variant,options]of Object.entries(pilots)){
      const z=run(base+count,{...config,...options});
      rows.push({variant,...z});totals[variant]+=z.out;
    }
    count++;
    console.log(count,Object.values(totals).join('/'));
  }
  const f=open('primary',base,count,pilots,config);
  for(const row of rows)f.append(row);
  f.close();
}else if(mode==='controls'){
  const {count}=JSON.parse(fs.readFileSync('primary.json'));
  const variants=arg==='wait'?Object.fromEntries(hands.flatMap(hand=>[0,40].map(wait=>
    [hand+'_'+(wait?'wait':'far'),{hands:hand,pilot:'around',far:true,wait}])))
    :Object.fromEntries(Object.entries(pilots).map(([k,v])=>[k,{...v,layout:arg}]));
  const file=open(arg,base,count,variants,config);
  for(let i=0;i<count;i++){
    for(const [variant,c]of Object.entries(variants))file.append({variant,...run(base+i,{...config,...c})});
    if(i%4===3)console.log(base+i);
  }
  file.close();
}else if(mode==='duration'){
  const origin=448201,n=48,hand=arg;
  const variants=Object.fromEntries([240,480,720].flatMap(hp=>['rear','base'].map(layout=>
    [layout+'_'+hp,{hands:hand,pilot:'around',layout,hp,cap:90}])));
  const file=open('length_'+hand,origin,n,variants,{distance:85});
  for(let i=0;i<n;i++){
    const paired={};
    for(const [variant,opt]of Object.entries(variants)){
      const row=run(origin+i,{...config,...opt});
      const previous=paired[opt.layout];
      if(previous&&(previous.first240!==row.first240||previous.firstShot!==row.firstShot))
        throw Error('Different first-stage trajectory '+variant+' '+row.seed);
      paired[opt.layout]=row;
      file.append({variant,...row});
    }
    if(i%4===3)console.log(origin+i);
  }
  file.close();
}else throw Error('Unknown batch');
