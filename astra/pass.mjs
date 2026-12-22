import { createWorld, rng, headingOf, clearLine, aimYaw, lead, clamp, wrap, dist, step, foes, over, DT } from '../petri/core.mjs';
import { pilot, bridge, chase, promotion } from './pilot.mjs';
import { bottleneck } from './bridge.mjs';
import { writeFileSync } from 'node:fs';

import {passWorld} from './field.mjs';
export {passWorld} from './field.mjs';
function steering(h,tx,ty) {
  const v=clamp(4*(tx-h.x)/Math.max(1,(ty-h.y)/7),-16,16);
  return clamp((v-h.vx)/4,-1,1);
}
function hole(w) {
  const pieces=[...w.posts,...foes(w).filter(f=>clearLine(w,w.hero,f))]
    .sort((a,b)=>a.x-b.x);
  let score=-Infinity,x=w.mid.x;
  for(let i=0;i+1<pieces.length;i++){
    const a=pieces[i],b=pieces[i+1], l=a.x+(a.r??a.d.radius), r=b.x-(b.r??b.d.radius), m=(l+r)*0.5;
    if(Math.abs(m-w.mid.x)>w.width/2-w.hero.d.radius) continue;
    if(r-l>score) {score=r-l;x=m;}
  }
  return x;
}
function crossing(w,style,state,time) {
  const h=w.hero, mid=w.mid;
  if(state.tx==null) state.tx=style==='middle'?mid.x:hole(w);
  if(style==='shoot' || style==='shootWait') {
    if(!state.target) {
      const seen=foes(w).filter(s=>clearLine(w,h,s));
      state.target=seen.sort((a,b)=>(a.hull+a.shield+Math.abs(a.x-mid.x))-(b.hull+b.shield+Math.abs(b.x-mid.x)))[0];
      if(state.target)state.tx=state.target.x;
    }
    const t=state.target;
    if(t?.alive) {
      const p=lead(h,t,h.gun.speed),a=headingOf(p.x-h.x,p.y-h.y);
      h.cmd.yaw=aimYaw(h,a);
      h.cmd.fire=Math.abs(wrap(a-h.yaw))<0.04&&clearLine(w,h,t);
      h.cmd.thrust=style==='shootWait'&&time<2?0:1;
      h.cmd.strafe=0;
      return;
    }
    h.cmd.fire=false;
    if(!state.aimed){state.tx=hole(w);state.aimed=true;}
  }
  const tx=state.tx;
  const dx=tx-h.x,dy=mid.y-h.y;
  const yaw=headingOf(dx,Math.max(dy,10));
  h.cmd.yaw=aimYaw(h,yaw); h.cmd.thrust=1;
  h.cmd.strafe=steering(h,tx,mid.y); h.cmd.fire=false;
}

function point(w,t,opening) {
  return { t, opening, s:w.ships.map(s=>s.alive?[s.x,s.y,s.yaw,s.cmd.fire?1:0,s.hull,s.shield,s.vx,s.vy]:null) };
}

export function runPass(config) {
  const {seed=1,N=5,width=25,style='wait',mode='network',dry=true,prep=8,seconds=7,trace=false}=config;
  const w=passWorld(config),h=w.hero;
  const opts={...config,dry:true},brain=pilot(mode==='chase'?chase:mode==='promotion'?promotion:bridge,opts),state={};
  const frames=[],settled=[],totals=[],start=bottleneck(w.posts,foes(w),h.d.radius);
  const wait=Math.round(prep/DT),last=wait+Math.round(seconds/DT);
  let first=null,duration=0,maxSeal=0,approach=null,end='timeout',breach=false,clean=false,impact=0,impactAt=null,crossX=null,contactAt=null;
  for(let i=0;i<=last;i++){
    const team=foes(w),opening=bottleneck(w.posts,team,h.d.radius);
    if(trace && (i%5===0 || !h.alive))frames.push(point(w,w.t,opening));
    if(i<wait) {
      if(opening<=0) {first??=w.t;duration+=DT;maxSeal=Math.max(maxSeal,duration);} else duration=0;
      if(i>=wait-100)settled.push(opening);
      totals.push(opening);
    } else {
      approach??=opening;
      if(style==='wait'){end='held';break;}
      opts.dry=dry;
      if(!h.alive) {end='death';break;}
      if(h.y>=w.mid.y+6){
        breach=crossX!==null && Math.abs(crossX)<=width/2-h.d.radius+1e-5;end=breach?'cross':'outside';clean=breach&&impactAt===null&&contactAt===null;break;
      }
      crossing(w,style,state,(i-wait)*DT);
    }
    const eventIndex=w.events.length;
    const y=h.y;
    brain.act(w,team);step(w);
    if(y<w.mid.y && h.y>=w.mid.y) crossX=h.x-w.mid.x;
    if(i>=wait && [...team,...w.posts].some(a=>dist(h,a)<=h.d.radius+(a.r??a.d.radius)+1e-6)) contactAt??=w.t;
    for(let j=eventIndex;j<w.events.length;j++){
      const e=w.events[j];
      if(e.e==='hit'&&e.id===0 && (dry|| e.by===-1 || w.events.slice(eventIndex).some(z=>z.e==='hit'&&z.by===0&&z.id===e.by))){
        impact+=e.dmg;impactAt??=e.t;
      }
    }
  }
  const avg=A=>A.reduce((t,x)=>t+x,0)/A.length;
  const row={seed,N,width,style,mode,dry,prep,seconds,scale:opts.scale??1.25,samples:opts.samples??20,stride:opts.stride??8,aimLoose:w.aimLoose,
    start,first,maxSeal,pre:avg(totals.map(g=>+(g<=0))),late:avg(settled.map(g=>+(g<=0))),lateGap:avg(settled),approach,
    end,breach,clean,crossX,impact,impactAt,contactAt,noise:opts.noise??0.6,terminal:opts.terminal??4,steps:opts.steps??9,t:w.t-prep,taken:h.taken,kills:N-foes(w).length,alive:h.alive,rock:w.events.filter(e=>e.e==='hit'&&e.by===-1&&e.id!==0).length};
  return {row,trace:{row,mid:w.mid,rocks:w.posts,frames,events:w.events,radii:w.ships.map(s=>s.d.radius)}};
}

if(process.argv[1]?.endsWith('pass.mjs')){
  const [file='pass',n='8',first='1',raw='{}']=process.argv.slice(2);
  const grid=JSON.parse(raw),configs=Object.entries(grid).reduce((sets,[field,values])=>
    sets.flatMap(c=>[values].flat().map(v=>({...c,[field]:v}))),[{}]);
  const out=[];
  for(const cfg of configs) {
    const rows=[];
    for(let i=0;i<+n;i++){
      const {row,trace}=runPass({...cfg,seed:+first+i});out.push(row);rows.push(row);
      if(cfg.trace)writeFileSync(file+'-'+[row.mode,row.N,row.width,row.style,row.seed].join('-')+'.json',JSON.stringify(trace));
    }
    const avg=k=>+(rows.reduce((t,r)=>t+Number(r[k]),0)/rows.length).toFixed(3);
    console.log(JSON.stringify(cfg), 'late',avg('late'),'gap',avg('lateGap'),'first',rows.filter(r=>r.first!=null).length,
      'cross',avg('breach'),'clean',avg('clean'),'taken',avg('taken'),'kills',avg('kills'),'rock',avg('rock'));
  }
  writeFileSync(file+'.jsonl',out.map(r=>JSON.stringify(r)).join('\n')+'\n');
}

