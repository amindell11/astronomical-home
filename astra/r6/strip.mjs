import fs from 'node:fs';
import {defend} from './fort.mjs';
import {rng} from '../../petri/core.mjs';

const [name='read',b='445401',n='12',kind='game',raw='{"lifetime":true}',sec='10']=process.argv.slice(2);
const base=+b,count=+n,seconds=+sec,choice=JSON.parse(raw);
if(base<440001||base+count>450000||count%2)throw Error('Range');
const mix=rng(base*7919+8923);
const order=Array.from({length:count},(_,i)=>+(i>=count/2));
for(let i=count-1;i>0;i--){const j=Math.floor(mix()*(i+1));[order[i],order[j]]=[order[j],order[i]];}
const films=[],summary=[];
for(let i=0;i<count;i++){
  const pair=[],seed=base+i;
  for(const val of [order[i],1-order[i]]){
    const pilot=val?choice:{};
    const clip=defend(seed,'all',kind,{...pilot,seconds},4);
    summary.push({seed,proposed:!!val,...clip.row});
    pair.push({frames:clip.frames.map(f=>({
      t:f.t,s:f.s.map(o=>o.slice(0,6)),rope:f.rope.map(r=>r.slice(0,2)),shot:f.shot
    })),loss:clip.deaths.map(z=>[z.t,z.id,z.x,z.y])});
  }
  films.push(pair);
}
const round=(k,v)=>typeof v==='number'?+v.toFixed(4):v;
fs.writeFileSync(name+'-key.json',JSON.stringify({base,count,seconds,kind,choice,order,summary},round,2)+'\n',{flag:'wx'});
fs.writeFileSync(name+'-flights.json',JSON.stringify(films,round),{flag:'wx'});
console.log(count,'paired flights ready');
