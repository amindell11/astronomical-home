import fs from 'node:fs';
import {run} from './sector.mjs';
import {rng} from '../../petri/core.mjs';
const t=rng(436101),modes=Array.from({length:12},(_,i)=>i<6?'both':'war');
for(let j=11;j;j--){
  const i=Math.floor(t()*(j+1));[modes[i],modes[j]]=[modes[j],modes[i]];
}
const strips=[],answers=[];
for(const [i,mode] of modes.entries()){
  const seed=436101+i,clip=run(seed,{mode,seconds:60},1);
  const {row,frames}=clip;
  const limit=row.first==='none'?row.t:row.at;
  const f=frames.filter((q,j)=>q.t<=limit+.000001&&(j%5===0||Math.abs(q.t-limit)<.0001));
  const last=f.at(-1);
  const points=last.s.map(s=>s[0]);
  const kills=clip.losses.filter(q=>q.t<=limit+.000001).length;
  strips.push({frames:f.map(q=>({t:q.t,s:q.s.map(([id,side,x,y])=>[id,x,y])})),rock:clip.rock,pile:clip.pile});
  answers.push({panel:i+1,seed,mode,first:row.first,at:limit,dead:kills,end:row.end,deadAtEnd:row.dead,changes:clip.changes});
}
const brief=(k,v)=>typeof v==='number'?+v.toFixed(3):v;
fs.writeFileSync('blind-tracks.json',JSON.stringify(strips,brief));
fs.writeFileSync('tracks-key.json',JSON.stringify(answers,brief,2));

