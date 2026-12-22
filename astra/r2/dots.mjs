import {writeFileSync} from 'node:fs';
import {rng} from '../../petri/core.mjs';
import {run} from './trial.mjs';

const cases=['bastion','shoal','veil'];
export function sample(crew,bot,seed,seconds){
  const f=run({same:true,seed,bot,crew,seconds,trace:true}).trace.frames;
  return f.map(s=>s.s.slice(1).map(z=>z&&z.slice(0,2).map(x=>+x.toFixed(3))));
}
function sheet(name,first,bot,kind){
  const r=rng(first+17),deck=Array.from({length:4},()=>cases).flat();
  for(let i=deck.length-1;i;i--){
    const j=Math.floor(r()*(i+1));[deck[i],deck[j]]=[deck[j],deck[i]];
  }
  const records=deck.map((crew,i)=>{
    const frames=sample(crew,bot,first+i,4);
    return {seed:first+i,crew,frames:frames.map(poses=>kind==='prize'?poses.slice(0,1):poses.slice(1))};
  });
  writeFileSync(name+'.json',JSON.stringify(records));
}
if(process.argv[1]?.endsWith('dots.mjs')){
  sheet('prize',410501,'watch','prize');sheet('ships',410521,'watch','ships');
  sheet('prize_live',410541,'brush','prize');sheet('ships_live',410561,'brush','ships');
}

