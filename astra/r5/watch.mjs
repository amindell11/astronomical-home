import fs from 'node:fs';
import {rng} from '../../petri/core.mjs';
import {assay} from './wall.mjs';
const rand=rng(438051),modes=Array.from({length:12},(_,i)=>i<6?'pull':'outside');
for(let j=11;j;j--){const i=Math.floor(rand()*(j+1));[modes[j],modes[i]]=[modes[i],modes[j]];}
const packets=[],key=[];
for(const [i,mode]of modes.entries()){
  const seed=438051+i,f=assay(seed,{quiet:true,outside:mode==='outside'},5);
  const frames=f.frames.filter(q=>q.t<=10).map(q=>({t:q.t,s:q.s.filter(v=>v[1]===1).map(v=>[v[0],v[2],v[3],v[4],v[5]])}));
  packets.push(frames);
  key.push({seed,mode,moved:f.row.moved,blocked:f.row.block,open:f.row.aperture});
}
const fmt=(k,v)=>typeof v==='number'?+v.toFixed(3):v;
fs.writeFileSync('watch.json',JSON.stringify(packets,fmt));
fs.writeFileSync('watch-key.json',JSON.stringify(key,fmt,2));


