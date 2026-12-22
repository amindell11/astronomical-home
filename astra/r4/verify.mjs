import fs from 'node:fs';
import assert from 'node:assert/strict';
import {createWorld,step,aimYaw,foes,headingOf,nose} from '../../petri/core.mjs';
import bastion,{variants,shared} from '../brains/bastion.mjs';
import {spec,hook,apply,pull,webThrow} from './trawl.mjs';
import {test} from './run.mjs';
import {passage} from './passage.mjs';
import {life} from './life.mjs';
import {hole} from './hole.mjs';
import {ballast} from './ballast.mjs';
import {natural} from './natural.mjs';
import {cuts} from './cuts.mjs';
import {drive} from '../r3/aim.mjs';

const close=(a,b)=>assert(Math.abs(a-b)<1e-6,a+' differs from '+b);
const b={x:0,y:0,vx:8,vy:0,d:{mass:800}},h={x:-4,y:0};
close(webThrow(b,h,{x:1,y:0}).x,22);
close(webThrow(b,h,{x:80,y:0}).x,22);
close(webThrow(b,h,{x:-30,y:0}).x,-30);
close(webThrow(b,h,{x:0,y:0}).x,22);
close(pull(4,3,9),0);close(pull(4,5,-2),1400);close(pull(4,5,-4),0);close(pull(4,12,6),14000);
for(const length of [4,11]){
  const w=createWorld({seed:425811,density:0}),o=w.ships[1];
  w.trawl={};o.x=length;o.y=0;w.hero.cmd.thrust=o.cmd.thrust=1;
  hook(w,o);
  for(let i=0;i<324;i++){w.t=i*.02;apply(w,{});if(i===0){close(w.hero.cmd.thrust,1);close(o.cmd.thrust,.5);}}
  close(w.trawl.cable.len,Math.min(9,length));w.t=6.48;apply(w,{});
  assert.equal(w.trawl.reason,'time');
}
console.log('Trawl mechanics matched');
function renderer(){
  const listeners={},nothing=()=>{},win={addEventListener:(name,f)=>listeners[name]=f,performance:{now:()=>0}};
  const layer={createImageData:(a,b)=>({data:new Uint8ClampedArray(4*a*b)}),putImageData:nothing};
  const canvas={ownerDocument:{defaultView:win,createElement:()=>({getContext:()=>layer})},width:1000,height:660,
    getBoundingClientRect:()=>({width:1000,height:660,left:0,top:0})};
  const g={canvas};
  for(const name of ['beginPath','lineTo','moveTo','stroke','fill','fillText','arc','save','restore','closePath','drawImage','setLineDash'])g[name]=nothing;
  const view={s:12,X:x=>500+12*x,Y:y=>330-12*y};
  return {listeners,g,view};
}
function playable(seed,second=false){
  const v=variants[0],w=createWorld({seed,team:v.team,density:v.density}),m=bastion(v.arg,v),h=w.hero;
  const {listeners,g,view}=renderer();
  m.init(w);m.scene(g,w,view);
  const p=w.boat,click=(x,y)=>{
    listeners.pointermove({clientX:view.X(x),clientY:view.Y(y)});
    m.scene(g,w,view);listeners.keydown({code:'KeyE'});
  };
  let settled=0;
  for(let i=0;i<1100&&h.alive;i++){
    h.cmd={thrust:+(i>=70&&i<120),strafe:0,yaw:aimYaw(h,i<20?Math.PI:-Math.PI/2),fire:false};
    if(i===15)click(p.x,p.y);
    if(i===250&&second)click(3,7);
    if(i>=360)drive(h,Math.max(-13,Math.min(19,55-h.x)),Math.max(-13,Math.min(13,-6-h.y)));
    m.act(w,foes(w));step(w);
    if(i%70===0){m.scene(g,w,view);m.draw(g,w,view);}
    assert(Number.isFinite(h.x)&&Number.isFinite(p.x));
    if(p.x>12&&p.x<18&&p.sun<.1&&Math.hypot(p.vx,p.vy)<3)settled++;
  }
  assert.equal(w.trawl.id,w.boat.id);assert.equal(w.trawl.reason,second?'throw':'time');
  assert(w.rounds.length===0);
  console.log('live input',seed,w.trawl.reason,'safe ticks',settled);
}
playable(425812);playable(425813,true);
const benchmark=createWorld({seed:425814,density:.4,team:{faction:'bastion',minions:4,rivals:1}});
const common=shared({hatches:[{x:5,y:0},{x:0,y:4}]});
for(let j=0;j<80;j++){common.act(benchmark,foes(benchmark));step(benchmark);}
assert(foes(benchmark).every(q=>Number.isFinite(q.x)));
const all=process.argv.includes('--all');
for(const name of process.argv.slice(2).filter(s=>s!=='--all')){
  const {plan,common,base,count}=JSON.parse(fs.readFileSync(name+'.json','utf8'));
  const runner={life,pass:passage,hole,ballast,natural,cuts}[common.study]??test;
  const [columns,...lines]=fs.readFileSync(name+'.csv','utf8').trim().split(/\r?\n/);
  const keys=columns.split(',');
  assert.equal(lines.length,Object.keys(plan).length*count);
  const rows=all?lines:Object.keys(plan).map(k=>lines.find(row=>row.startsWith(k+','+(base+Math.floor(count*.35))+',')));
  for(const line of rows){
    const raw=line.split(','),options={...common,...plan[raw[0]]};
    const z=runner(+raw[1],options);
    keys.forEach((k,i)=>{
      if(!i||raw[i]===''||raw[i]==='NaN')return;
      if(k==='shots'&&name==='arc')return;
      assert(Math.abs(+raw[i]-z[k])<.00000051,[name,raw[0],raw[1],k,raw[i],z[k]].join(' '));
    });
  }
  console.log(name,rows.length,'replays match');
}

