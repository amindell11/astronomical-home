import fs from 'node:fs';
import {DT,aimYaw,dist,headingOf,clearLine,rocksNear,rng} from '../../petri/core.mjs';
import {scene} from './point.mjs';
import {strongpoint} from './job.mjs';
import {step} from './shot-step.mjs';
import {envelope,angular} from './reach.mjs';

function setup(seed,y){
  const {A,sky}=scene(seed,{range:y,lifetime:false,reach:'reach',friends:'game',rockSight:true});
  const {w,B}=A,h=w.hero;
  h.x=0;h.y=y;h.yaw=Math.PI;h.gun.dmg=24;
  const goal=strongpoint(w);A.hatches.length=0;
  if(rocksNear(w,h,h.d.radius+.5).length||B.some(s=>!clearLine(w,s,h)))return null;
  const p={...h,age:0},cells=envelope(w,p,goal.body),bins=angular(cells,goal.body);
  if(Math.abs(bins.reduce((v,b)=>v+b.mass,0)-1)>1e-12)throw Error('Probability mass');
  for(const c of cells)if(dist(c,goal.body)<h.d.radius+goal.r-1e-6||dist(c,h)>1.7*h.d.maxSpeed+1e-6)throw Error('Impossible origin');
  const frames=[];
  for(let k=0;k<=200&&h.alive;k++){
    h.cmd={thrust:0,strafe:0,yaw:aimYaw(h,headingOf(-h.x,goal.y-h.y)),fire:false};
    sky.act();
    frames.push({t:w.t,guards:B.filter(s=>s.alive).map(o=>[o.x,o.y,o.yaw,o.d.radius]),
      wreck:[w.prize.x,w.prize.y,w.prize.d.radius],pylon:[goal.x,goal.y,goal.r],player:[h.x,h.y]});
    step(w,goal);sky.observe();
  }
  return {y,frames,cells,bins};
}
let seed=441021;
const heights=[50,8];
for(;seed<=441040;seed++){
  const outcomes=heights.map(y=>setup(seed,y));
  if(!outcomes.every(Boolean))continue;
  const random=rng(seed*5267+173);if(random()<.5)outcomes.reverse();
  const k=Math.min(...outcomes.map(o=>o.frames.length))-1;
  const images=outcomes.map(o=>{const {player,...x}=o.frames[k];return x;});
  const fmt=(k,v)=>typeof v==='number'?+v.toFixed(5):v;
  fs.writeFileSync('shape.json',JSON.stringify(images,fmt));
  fs.writeFileSync('shape-key.json',JSON.stringify({seed,t:k*DT,order:outcomes.map(o=>o.y),outcomes},fmt));
  console.log(seed,k,'blind stills ready. Cloud weights and collision bounds checked.');break;
}
if(seed>441040)throw Error('All demonstration sightlines obstructed');
