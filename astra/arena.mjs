import { createWorld, foes, over, step, dist, clearLine, DT, wrap, headingOf } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import today from '../petri/brains/today.mjs';
import { pilot, chase } from './pilot.mjs';
import { net, views, impulse } from './laws.mjs';
import { writeFileSync,appendFileSync } from 'node:fs';

function point(w,team,minds,detail) {
  const f={t:w.t,s:w.ships.map(s=>s.alive?[s.x,s.y,s.yaw,s.cmd.fire?1:0,s.hull,s.shield,s.vx,s.vy,s.seesFoe?1:0]:null)};
  if(detail && minds) f.intent=team.map(s=>{
    const m=minds.get(s.id);
    return {id:s.id,path:m.sent?.path,tree:m.net?.at(-1),pred:m.tree?.[0].at(-1),seen:s.known};
  });
  return f;
}
export function brainFor(mode,faction,opts) {
  if(mode==='today')return today(faction);
  if(mode==='chase')return pilot(chase,opts);
  if(mode==='net')return pilot(net,opts);
  if(mode==='impulse')return pilot(impulse,opts);
  if(mode==='views')return pilot(views,opts);
  throw Error(mode);
}
function diagnostic(w,team,A) {
  const h=w.hero, seen=team.filter(s=>s.seesFoe);
  A.ticks++; A.near+=team.some(s=>dist(s,h)<10);A.lost+=seen.length===0;
  A.surround+=0;
  const live=seen.filter(s=>dist(s,h)<=30);
  if(live.length<2)return;
  A.multiple++;
  let n=0,v=0,front=false,back=false;
  for(let i=0;i<live.length;i++){
    const a=live[i],dx=a.x-h.x,dy=a.y-h.y;
    const dot=dx*h.vx+dy*h.vy;
    if(dot>0)front=true;else if(dot<0)back=true;
    for(let j=i+1;j<live.length;j++){
      const b=live[j],ex=b.x-h.x,ey=b.y-h.y;
      const z=(dx*ey-dy*ex)**2/Math.max(1e-12,(dx*dx+dy*dy)*(ex*ex+ey*ey));
      v+=z;n++;
    }
  }
  A.sin2+=v/n; A.surround+=front&&back;
  const B=live.map(u=>Math.atan2(u.y-h.y,u.x-h.x)).sort((a,b)=>a-b);
  let g=2*Math.PI+B[0]-B.at(-1);
  for(let i=1;i<B.length;i++)g=Math.max(g,B[i]-B[i-1]);
  if(g<=Math.PI)A.inside++;
}
export function runArena(cfg) {
  const {seed=1,N=4,mode='net',faction='shoal',bot='kite',density=0.35,seconds=60,aimLoose=1.8,trace=false,dry=false,hero='Vanguard',detail=false}=cfg;
  const w=createWorld({seed,density,aimLoose,team:{faction,minions:N-1},hero});
  const brain=brainFor(mode,faction,cfg), h=w.hero,H=BOTS[bot](),frames=[];
  const d={ticks:0,multiple:0,sin2:0,surround:0,lost:0,near:0,inside:0};
  let ram=0,gun=0,rock=0,friendly=0,enemyRock=0,rounds=0;
  const blows=[];
  const hits=Array.from({length:Math.ceil(seconds/5)},()=>0);
  const limit=Math.round(seconds/DT);
  for(let i=0;i<limit && !over(w);i++){
    const team=foes(w);
    if(i%10===0){
      diagnostic(w,team,d);
      if(trace)frames.push(point(w,team,brain.minds,detail));
    }
    H.act(w,h);brain.act(w,team);
    if(dry) for(const s of w.ships) s.cmd.fire=false;
    const j0=w.events.length, k0=w.shotId, vx=h.vx,vy=h.vy;
    step(w);rounds+=w.shotId-k0;
    for(let j=j0;j<w.events.length;j++){
      const e=w.events[j];if(e.e!=='hit')continue;
      if(e.id===0) {
        if(e.by<0)rock+=e.dmg;
        else if(w.events.slice(j0).some(z=>z.id===e.by&&z.by===0&&z.e==='hit'&&Math.abs(e.dmg*h.d.mass-z.dmg*w.ships[e.by].d.mass)<1e-5)){
          ram+=e.dmg;
          const sp=Math.hypot(vx,vy),post=Math.hypot(h.vx,h.vy);
          blows.push({t:w.t,id:e.by,d:e.dmg,sp,post,turn:Math.atan2(Math.abs(vx*h.vy-vy*h.vx),vx*h.vx+vy*h.vy),dv:Math.hypot(h.vx-vx,h.vy-vy)});
        }
        else gun+=e.dmg;
        hits[Math.min(hits.length-1,Math.floor(e.t/5))]+=e.dmg;
      } else if(e.by<0)enemyRock+=e.dmg;
      else if(e.by!==0) friendly+=e.dmg;
    }
  }
  if(trace)frames.push(point(w,foes(w),brain.minds,detail));
  const row={seed,N,mode,faction,bot,density,seconds,aimLoose,hero,dry,params:cfg,
    won:h.alive&&over(w),died:!h.alive,t:w.t,kills:N-foes(w).length,taken:h.taken,dealt:h.dealt,
    hp:h.alive?h.hull+h.shield:0,blows,ram,gun,rock,friendly,enemyRock,rounds,hits,...d};
  return {row,trace:{row,frames,events:w.events,rocks:[...w.cells.values()].flat(),radii:w.ships.map(s=>s.d.radius)}};
}

if(process.argv[1]?.endsWith('arena.mjs')){
  const [file='arena',n='8',first='1',raw='{}']=process.argv.slice(2);
  const grid=JSON.parse(raw),configs=Object.entries(grid).reduce((sets,[field,values])=>
    sets.flatMap(c=>[values].flat().map(v=>({...c,[field]:v}))),[{}]);
  writeFileSync(file+'.jsonl','');
  for(const cfg of configs) {
    const rows=[];
    for(let i=0;i<+n;i++){
      const {row,trace}=runArena({...cfg,seed:+first+i});rows.push(row);
      if(cfg.trace)writeFileSync(file+'-'+[row.mode,row.faction,row.N,row.bot,row.density,cfg.independent?'solo':'group',row.seed].join('-')+'.json',JSON.stringify(trace));
    }
    appendFileSync(file+'.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
    const sum=k=>rows.reduce((t,r)=>t+Number(r[k]),0),avg=k=>+(sum(k)/rows.length).toFixed(2);
    console.log(JSON.stringify(cfg),'win',sum('won'),'died',sum('died'),'t',avg('t'),'gun',avg('gun'),'ram',avg('ram'),'rock',avg('rock'),'kills',avg('kills'),'inside',+(sum('inside')/sum('ticks')).toFixed(2),'sin2',+(sum('sin2')/sum('multiple')).toFixed(2));
  }
}

