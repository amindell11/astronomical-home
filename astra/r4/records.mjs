import fs from 'node:fs';
import {deflateSync} from 'node:zlib';
import {passage} from './passage.mjs';
import {life} from './life.mjs';
import {natural} from './natural.mjs';
import {sunlight} from './sky.mjs';

function record(file,variant,seed,evaluate){
  const {common,plan}=JSON.parse(fs.readFileSync(file+'.json'));
  const result=evaluate(seed,{...common,...plan[variant]},5),{frames,row,c}=result;
  const [header,...rows]=fs.readFileSync(file+'.csv','utf8').trim().split(/\r?\n/);
  const values=rows.find(row=>row.startsWith(variant+','+seed+',')).split(',');
  header.split(',').forEach((k,i)=>{
    if(!i||!values[i]||values[i]==='NaN')return;
    if(!(Math.abs(+values[i]-row[k])<.00000051))throw Error('Mismatch at '+file+' '+k+' '+values[i]+' vs '+row[k]);
  });
  const rocks=result.rocks??[-1,1].map(s=>({x:s*c.x,y:c.y,r:c.rock}));
  console.log(file,variant,seed,'matched',frames.length);
  return {seed,variant,frames,rocks,row,skin:c.skin,deck:!result.rocks,points:result.points};
}
const cases={
  cross:record('winch','time',427407,passage),no:record('winch','timeNo',427407,passage),
  throw:record('winch','guard',427407,passage),over:record('winch','far',427407,passage),
  watch:record('sight','threat',426501,life),cold:record('sight','other',426501,life),
  injury:record('sight','gun',426501,life),under:record('sight','underFire',426501,life),
  pasture:record('wilderness','field',426612,natural)
};
const round=(k,v)=>typeof v==='number'?+v.toFixed(3):v;
fs.writeFileSync('records.json',JSON.stringify(cases,round));
function panel(a,t,W=418,H=314,z=9,cx=0,cy=0){
  const f=a.frames.reduce((q,p)=>Math.abs(t-p.t)<Math.abs(t-q.t)?p:q);
  const rows=[...a.rocks.map(p=>({...p,kind:'rock'})),...f.s.map(([id,x,y,a,kind,fire,m,n,k,r,vx,vy,size,side,sun])=>({id,x,y,a,kind,r:size,sun,transparent:kind==='deck'}))];
  const x0=cx-W/2/z,y0=cy+H/2/z;
  const px=sunlight(rows,x0,y0,z,W,H,f.t,a.skin);
  return {W,H,z,x0,y0,rows,t:f.t,rope:f.rope,layer:deflateSync(px).toString('base64')};
}
const frames={};
for(const name of ['cross','no'])frames[name]=[2,6.8,11,17].map(t=>panel(cases[name],t));
frames.day=[-2,3.8,10,26].map(t=>panel(cases.injury,t,398,348,8,0,0));
frames.watch=[-2,10,26].map(t=>panel(cases.watch,t,398,348,8,0,0));
fs.writeFileSync('photo.json',JSON.stringify(frames,round));

