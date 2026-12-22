import { foes, step, dist, clamp, DT, clearLine, aimYaw } from '../petri/core.mjs';
import { prepare,snap,shootAt,throttle,payload } from './narrows.mjs';
import { census } from './fieldcuts.mjs';
import { appendFileSync,writeFileSync } from 'node:fs';

const avg=A=>A.reduce((t,x)=>t+x,0)/A.length;
function probe(w, cfg, kills, state) {
  const h=w.hero,t=w.t-w.go;
  const team=foes(w).filter(s=>clearLine(w,h,s));
  const key=s=>{
    let val=Math.abs(s.x-w.mid.x);
    if(cfg.pick==='edge')val=-val;
    return val+(s.rank===(cfg.pick==='rival'?'rival':'minion')?0:30);
  };
  h.cmd.fire=false;h.cmd.yaw=aimYaw(h,0);
  const shot=(cfg.rounds??1)>kills.length && (kills.length===0 || w.t-kills.at(-1).t>=(cfg.pause??9));
  if (shot&&team.length) {
    if(!state.victim?.alive||!team.includes(state.victim))state.victim=team.sort((a,b)=>key(a)-key(b))[0];
    shootAt(w,state.victim);
    if(cfg.wound && state.victim.taken>=24)h.cmd.fire=false;
  }
  let y=0;
  if((cfg.rounds??1)>1) y=Math.min(w.mid.y-12,kills.length*10);
  throttle(h,clamp((w.mid.x-h.x)*1.5,-4,4),clamp((y-h.y)*1.5,-4,6));
}
export function runNarrow(cfg) {
  const {w,brain,frames}=prepare(cfg),h=w.hero;
  const kills=[],state={},timeline=[],shots=[],crew0=foes(w).length;
  const chart=cfg.natural?census(w):null;
  const start=snap(w),limit=cfg.seconds??((cfg.rounds??1)*12+1);
  const firstY=w.mid.y;
  for(let i=0;i<Math.round(limit/DT);i++){
    const team=foes(w);
    if(!team.length||!h.alive)break;
    if(i%5===0) {
      const f=snap(w);
      if(cfg.trace)frames.push(f);
      const y=avg(team.map(s=>s.y)),target=payload(w),r=team.map(s=>dist(s,target));
      timeline.push({t:w.t,count:team.length,y:y-firstY,r:Math.min(...r),all:Math.max(...r),
        best:f.holes.indexOf(Math.min(...f.holes)),closed:f.holes.findIndex(g=>g<=0),holes:f.holes,
        span:Math.max(...team.map(s=>s.y))-Math.min(...team.map(s=>s.y)),
        speed:avg(team.map(s=>Math.hypot(s.vx,s.vy)))});
    }
    probe(w,cfg,kills,state);
    const idx=w.events.length;
    brain.act(w,team);step(w);
    for(let j=idx;j<w.events.length;j++){
      const e=w.events[j];if(e.e==='kill')kills.push(e);
      if(e.e==='hit'&&e.by===0)shots.push(e);
    }
  }
  const checkpoints=kills.filter(e=>e.id>0).map((e,i)=>{
    const frame=sec=>timeline.find(f=>f.t-e.t>=sec-1e-7);
    const prior=timeline.filter(f=>f.t<e.t).at(-1);
    const following=timeline.filter(f=>f.t>=e.t && f.t<e.t+(cfg.pause??9));
    const after=following.filter(f=>f.t>=e.t+6);
    const target=Math.min(i+1,w.cuts.length);
    const when=following.find(x=>x.closed===target);
    const changes=following.reduce((t,f,i)=>t+(i>0&&f.best!==following[i-1].best?1:0),0);
    return {rank:w.ships[e.id].rank,id:e.id,by:e.by,at:e.t-w.go,y0:prior.y,y5:frame(5)?.y,y8:frame(8)?.y,
      span5:frame(5)?.span,speed5:frame(5)?.speed,dy5:frame(5)?.y-prior.y,
      best5:frame(5)?.best,closed5:frame(5)?.closed,holes5:frame(5)?.holes,
      late:after.length?avg(after.map(f=>+(f.closed===target))):null,
      dist5:frame(5)?.r,dist8:frame(8)?.r,far8:frame(8)?.all, changes,
      first:when?when.t-e.t:null};
  });
  const row={...cfg,crew0,chart,initial:start.holes,checkpoints,
    yEnd:timeline.at(-1).y,holesEnd:timeline.at(-1).holes,died:!h.alive,taken:h.taken,
    shots:shots.length,live:foes(w).length,rock:w.events.filter(e=>e.e==='hit'&&e.by<0).length};
  const trace={row,frames,mid:w.mid,rocks:w.chart??w.cuts.flat(),radii:w.ships.map(s=>s.d.radius),
    events:w.events.map(e=>({...e,t:e.t-w.go}))};
  return {row,trace};
}

if(process.argv[1]?.endsWith('narrow_run.mjs')) {
  const [file='narrow',n='5',first='1',raw='{}']=process.argv.slice(2);
  const grid=JSON.parse(raw),configs=Object.entries(grid).reduce((sets,[field,values])=>
    sets.flatMap(c=>[values].flat().map(v=>({...c,[field]:v}))),[{}]);
  writeFileSync(file+'.jsonl','');
  for(const cfg of configs) {
    const rows=[];
    for(let i=0;i<+n;i++){
      const {row,trace}=runNarrow({...cfg,seed:+first+i});rows.push(row);
      if(cfg.trace)writeFileSync(file+'-'+[row.mode,row.pick??'center',row.seed].join('-')+'.json',JSON.stringify(trace));
    }
    appendFileSync(file+'.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
    const by=(i,k)=>+avg(rows.map(r=>r.checkpoints[i]?.[k]).filter(Number.isFinite)).toFixed(2);
    console.log(JSON.stringify(cfg),'live',avg(rows.map(r=>r.live)),'end',+avg(rows.map(r=>r.yEnd)).toFixed(1),
      Array.from({length:cfg.rounds??1},(_,i)=>['y5','y8','late','dist8','changes'].map(k=>by(i,k)).join('/')).join(' | '));
  }
}

