import fs from 'node:fs';
import {defend} from './fort.mjs';
import {watch} from './episodes.mjs';
import {open} from './writers.mjs';

const [name,b,n,raw,rules='game']=process.argv.slice(2),base=+b,count=+n,arms=JSON.parse(raw);
const file=open(name,base,count,arms,{rules,seconds:60});
const events=fs.openSync(name+'.jsonl','wx');
for(let i=0;i<count;i++){
  const seed=base+i;
  for(const [variant,{mode='all',...options}] of Object.entries(arms)){
    const witness=watch();
    const z=defend(seed,mode,rules,{...options,witness});
    if(witness.shots.length!==z.bGunDead)throw Error('Missing launch record');
    file.append({variant,...z,...witness.row});
    fs.writeSync(events,JSON.stringify({variant,seed,shots:witness.shots,returns:witness.returns})+'\n');
  }
  console.log(seed);
}
file.close();fs.closeSync(events);
