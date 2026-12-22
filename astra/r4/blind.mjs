import fs from 'node:fs';
import {deflateSync} from 'node:zlib';
import {createWorld,rocksNear,rng,dist} from '../../petri/core.mjs';
import {light} from './rays.mjs';
import {sunlight} from './sky.mjs';

const W=324,H=266,z=10,x0=-16.2,y0=16.7;
const rand=rng(425701);
const categories=[0,0,0,0,1,1,1,1,2,2,2,2];
for(let i=11;i;i--){
  const j=Math.floor(rand()*(i+1));
  [categories[i],categories[j]]=[categories[j],categories[i]];
}
const packets=[],answer=[];
for(let i=0;i<12;i++){
  const seed=425701+i,world=createWorld({seed,density:.53});world.config={skin:.45};
  const type=categories[i];const p={x:0,y:0,d:{radius:1.6}};
  let matched=false;
  for(let n=0;n<3000&&!matched;n++){
    const center={x:100+rand()*180,y:100+rand()*180};
    const rows=rocksNear(world,center,26).map(k=>({x:k.x-center.x,y:k.y-center.y,r:k.r,kind:'rock'}));
    if(rows.some(b=>Math.hypot(b.x,b.y)<b.r+1.9))continue;
    if(rows.some(b=>b.y>16&&Math.abs(b.x)<b.r+3))continue;
    for(let k=0;k<7;k++){
      const s={x:(rand()-.5)*24,y:2.7+rand()*11,r:k%4?1.3:1.6,kind:k%4?'minion':'rival',a:rand()*6.28};
      if(dist(p,s)<s.r+1.95||rows.some(r=>dist(s,r)<s.r+r.r+.2))continue;
      rows.push(s);
    }
    const level=light(world,p,rows);
    if(type===0&&level>=.1||type===1&&(level<.16||level>.43)||type===2&&level<.62)continue;
    const px=sunlight(rows,x0,y0,z,W,H,8,.45);
    packets.push({seed,rows,x0,y0,z,W,H,layer:deflateSync(px).toString('base64')});
    answer.push({seed,level,shade:level<.1,class:type});matched=true;
  }
  if(!matched)throw Error('No match '+seed);
}
fs.writeFileSync('blind-panels.json',JSON.stringify(packets));
fs.writeFileSync('blind-key.json',JSON.stringify(answer,null,2));

