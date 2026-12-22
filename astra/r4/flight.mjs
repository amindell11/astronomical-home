import fs from 'node:fs';
import {deflateSync} from 'node:zlib';
import {rng} from '../../petri/core.mjs';
import {passage} from './passage.mjs';
import {sunlight} from './sky.mjs';

const {plan,common}=JSON.parse(fs.readFileSync('winch.json'));
const rand=rng(427431),patterns=Array.from({length:12},(_,i)=>i<6?'time':'timeNo');
for(let n=11;n;n--){
  const k=Math.floor(rand()*(n+1));
  [patterns[n],patterns[k]]=[patterns[k],patterns[n]];
}
const frames=[],key=[];
const columns=fs.readFileSync('winch.csv','utf8').trim().split(/\r?\n/);
const header=columns.shift().split(',');
for(const [i,pattern] of patterns.entries()){
  const seed=427431+i,{row,frames:series,c}=passage(seed,{...common,...plan[pattern]},5);
  const raw=columns.find(v=>v.startsWith(pattern+','+seed+',')).split(',');
  header.forEach((k,n)=>{
    if(n&&raw[n]&&!(Math.abs(+raw[n]-row[k])<.00000051))throw Error('Mismatch '+k);
  });
  const t=10.6,f=series.find(q=>q.t===t);
  const rocks=[-1,1].map(s=>({x:s*c.x,y:c.y,r:c.rock,kind:'rock'}));
  const rows=[...rocks,...f.s.filter(s=>s[0]).map(([id,x,y,a,kind,fire,m,n,k,r,vx,vy,size,side,sun])=>({id,x,y,a,kind,r:size,sun,transparent:kind==='deck'}))];
  const x0=-22.5,y0=17.5,z=7,W=315,H=245;
  const px=sunlight(rows,x0,y0,z,W,H,t,c.skin);
  const trails=series.filter(q=>q.t>=t-2.2&&q.t<=t).map(o=>o.s.filter(s=>s[0]).map(v=>[v[0],v[1],v[2]]));
  frames.push({W,H,z,x0,y0,rows,trails,layer:deflateSync(px).toString('base64')});
  key.push({seed,canPush:pattern==='time',held:row.stay,settled:row.finish});
}
fs.writeFileSync('trails.json',JSON.stringify(frames,(k,v)=>typeof v==='number'?+v.toFixed(3):v));
fs.writeFileSync('flight-key.json',JSON.stringify(key,null,2));

