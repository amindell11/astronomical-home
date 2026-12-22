import { foes,step,dist,aimYaw,headingOf,dash,DT,clamp } from '../petri/core.mjs';
import { prepare,snap,throttle } from './narrows.mjs';
import {writeFileSync} from 'node:fs';
function approach(w,st,{targetX=22,yTurn=30,hold=3}){
  const h=w.hero;
  if(st.turn==null && h.y>=yTurn){
    st.turn=w.t;
    dash(w,h,-h.vx,-h.vy);
  }
  const x=w.mid.x+targetX;
  const y=st.turn==null?yTurn+1:st.turn+hold>w.t?yTurn:8;
  const tx=x-h.x,ty=y-h.y;
  const speed=st.turn==null?25:Math.min(24,Math.hypot(tx,ty)*1.6);
  const r=Math.hypot(tx,ty)||1, vx=speed*tx/r,vy=speed*ty/r;
  h.cmd.yaw=aimYaw(h,headingOf(vx-h.vx,vy-h.vy));
  throttle(h,vx,vy);
}
function experiment(cfg) {
  const {w,brain,frames}=prepare({...cfg,mode:'mouth',graph:'ships',expiry:12});
  const h=w.hero,st={};
  let peak=-Infinity,misled=0,moved=-Infinity,open=0,breakSeconds=0,rock=0,away=0,first=null;
  for(let i=0;i<Math.round(9/DT)&&h.alive;i++){
    const team=foes(w);
    approach(w,st,cfg);brain.act(w,team);step(w);
    if(i%5!==0)continue;
    const f=snap(w);
    const fooled=team.filter(s=>!brain.minds.get(s.id)?.options?.includes(w.mid.y)).length;
    f.fooled=fooled;
    const ahead=team.reduce((a,s)=>a+s.y,0)/team.length-w.mid.y;
    if(w.t-w.go>1){
      peak=Math.max(peak,h.y-w.mid.y);
      misled=Math.max(misled,fooled);
      if(fooled===5)away+=.1;
      moved=Math.max(moved,ahead);
      open=Math.max(open,f.holes[0]);
      if(f.holes[0]>2)breakSeconds+=.1;
      if(fooled===team.length) first??=f.t;
    }
    if(cfg.trace)frames.push(f);
  }
  rock=w.events.filter(e=>e.id===0&&e.e==='hit'&&e.by<0).length;
  const row={...cfg,peak,misled,away,moved,open,breakSeconds,first,rock,died:!h.alive,taken:h.taken,n:foes(w).length};
  return {row,trace:{row,frames,mid:w.mid,rocks:w.cuts.flat(),events:w.events.map(e=>({...e,t:e.t-w.go})),radii:w.ships.map(s=>s.d.radius)}};
}
const [file='feint',n=6,first=1,grid='{}']=process.argv.slice(2);
const configs=Object.entries(JSON.parse(grid)).reduce((sets,[key,values])=>
  sets.flatMap(c=>[values].flat().map(v=>({...c,[key]:v}))),[{}]);
const all=[];
for(const cfg of configs){
  const rows=[];
  for(let i=0;i<+n;i++) {
    const {row,trace}=experiment({...cfg,seed:+first+i});rows.push(row);all.push(row);
    if(cfg.trace)writeFileSync(file+'-'+[cfg.lastSide?'last':'coast',row.seed].join('-')+'.json',JSON.stringify(trace));
  }
  console.log(JSON.stringify(cfg),Object.fromEntries(['peak','misled','away','moved','open','breakSeconds','died','rock','taken'].map(k=>[k,+(rows.reduce((a,r)=>a+Number(r[k]),0)/rows.length).toFixed(2)])));
}
writeFileSync(file+'.jsonl',all.map(r=>JSON.stringify(r)).join('\n')+'\n');

