import { foes, step, dist, clamp, DT, clearLine, aimYaw, headingOf, dash, wrap,makePlanner,safety,rocksNear,lead } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import { prepare, snap, shootAt, throttle, payload } from './narrows.mjs';
import { writeFileSync, appendFileSync } from 'node:fs';

function fly(h,target) {
  const dx=target.x-h.x,dy=target.y-h.y,L=Math.max(.1,Math.hypot(dx,dy));
  const yaw=headingOf(dx,dy);
  h.cmd.yaw=aimYaw(h,yaw);
  throttle(h,25*dx/L,25*dy/L);
}

export function direct(w,style,state) {
  const h=w.hero,team=foes(w),age=w.t-w.go;
  h.cmd.fire=false;
  if((style==='kite'||style==='circle') && team.length) {
    state.bot??=BOTS[style]();state.bot.act(w,h);return;
  }
  const reachable=team.filter(s=>clearLine(w,h,s));
  const goal=payload(w,dist(h,payload(w))/24);
  if(style==='courier'||style==='armed'){
    state.plan??=makePlanner({samples:30,steps:9,terminal:2});
    const mark=style==='armed'?reachable.sort((a,b)=>dist(a,h)-dist(b,h))[0]:null;
    const face=q=>{
      const u=mark?lead(q,mark,h.gun.speed):goal;
      return headingOf(u.x-q.x,u.y-q.y);
    };
    if(w.tick%5===0||!state.commands) {
      const rocks=rocksNear(w,h,44), mates=reachable.map(s=>({path:Array.from({length:9},(_,k)=>({x:s.x+s.vx*(k+1)*.17,y:s.y+s.vy*(k+1)*.17}))}));
      state.commands=state.plan.solve(w,h,(q,k,t)=>{
        const p=payload(w,t);
        return dist(q,p)+safety(q,k,h,rocks,mates);
      },face);
    }
    h.cmd.thrust=state.commands.thrust;h.cmd.strafe=state.commands.strafe;
    if(mark)shootAt(w,mark);else h.cmd.yaw=aimYaw(h,face(h));
    return;
  }
  if(style==='outside'||style==='left'||style==='boost') {
    const side=style==='left'?-1:1;
    if(!state.out && h.y<w.mid.y+27) {
      const y=h.y-w.mid.y;
      const target=y<1?{x:w.mid.x+22*side,y:w.mid.y+1}:
        y<15?{x:w.mid.x+20*side,y:w.mid.y+16}:{x:w.mid.x+17.5*side,y:w.mid.y+29};
      fly(h,target);
      if(style==='boost'&&age<DT&&h.dash<=0)dash(w,h,target.x-h.x,target.y-h.y);
      return;
    }
    state.out=true;
  }
  if(style==='punch'||style==='wait'||style==='leader'||style==='edge'||style==='joust') {
    if(!state.target&&reachable.length) {
      const score=s=>(s.rank===(style==='leader'?'rival':'minion')?0:30)
        +(style==='edge'?-1:1)*Math.abs(s.x-w.mid.x);
      state.target=reachable.sort((a,b)=>score(a)-score(b))[0];
    }
    if(state.target?.alive && state.target.y>h.y+1 && clearLine(w,h,state.target)){
      const t=state.target;
      shootAt(w,t);
      if(style==='wait'||style==='leader')throttle(h,0,0);
      else {
        const time=Math.max(.2,(t.y-h.y)/23);
        throttle(h,clamp((t.x-h.x)/time,-13,13),24);
      }
      return;
    }
  }
  if(style==='joust' && team.length){
    const t=reachable.filter(s=>s.y>h.y+2).sort((a,b)=>dist(h,a)-dist(h,b))[0];
    if(t&&Math.abs(t.x-h.x)<5) {
      shootAt(w,t);throttle(h,clamp((goal.x-h.x),-10,10),24);return;
    }
  }
  if(style==='dash'&&age<DT&&h.dash<=0)dash(w,h,goal.x-h.x,goal.y-h.y);
  fly(h,goal);
}
export function rescue(cfg) {
  const {bot='straight',expiry=12,trace=false,delay=0}=cfg;
  const {w,brain,frames}=prepare({mode:'mouth',graph:'ships',dry:false,expiry,...cfg});
  const h=w.hero,state={},crossed=[],contacts=[],start=foes(w).length;
  let got=false,closest=Infinity,rangeTime=0,inside=0,firstShot=null,firstKill=null;
  const init=snap(w);
  let yPeak=0,impact=0,rock=0;
  for(let i=0;i<Math.round(expiry/DT);i++) {
    if(trace&&i%5===0)frames.push(snap(w));
    if(i>=Math.round(delay/DT))direct(w,bot,state);
    const team=foes(w),j0=w.events.length,y=h.y;
    if(team.length)brain.act(w,team);
    step(w);
    if(h.cmd.fire&&firstShot===null)firstShot=w.t-w.go;
    for(let j=j0;j<w.events.length;j++) {
      const e=w.events[j];
      if(e.e==='kill'&&e.id>0&&firstKill===null)firstKill=e.t-w.go;
      if(e.e==='hit'&&e.id===0){
        if(e.by<0)rock+=e.dmg;
        else if(w.events.slice(j0).some(z=>z.id===e.by&&z.by===0&&z.e==='hit'&&Math.abs(e.dmg*h.d.mass-z.dmg*w.ships[e.by].d.mass)<1e-5))impact+=e.dmg;
      }
    }
    for(let j=0;j<w.cuts.length;j++){
      const [a,b]=w.cuts[j];
      if(y<a.y&&h.y>=a.y&&!crossed[j])
        crossed[j]={t:w.t-w.go,x:h.x-w.mid.x,in:h.x>a.x+a.r&&h.x<b.x-b.r};
    }
    for(const s of team)if(dist(h,s)<=s.d.radius+h.d.radius+1e-6&&!contacts.includes(s.id))contacts.push(s.id);
    const p=payload(w);yPeak=Math.max(yPeak,h.y);
    if(!h.alive)break;
    if(dist(h,p)<closest){closest=dist(h,p);rangeTime=w.t-w.go;}
    if(closest<=p.pick){got=true;break;}
  }
  if(trace)frames.push(snap(w));
  const row={...cfg,bot,got,died:!h.alive,t:w.t-w.go,closest,rangeTime,yPeak,
    hp:h.alive?h.hull+h.shield:0,taken:h.taken,impact,rock,kills:start-foes(w).length,firstShot,firstKill,
    startHole:init.holes[0],crossed,contacts};
  return {row,trace:{row,frames,mid:w.mid,rocks:w.chart??w.cuts.flat(),radii:w.ships.map(s=>s.d.radius),events:w.events.map(e=>({...e,t:e.t-w.go}))}};
}

if(process.argv[1]?.endsWith('rescue.mjs')){
  const [file='rescue',n='4',first='1',raw='{}']=process.argv.slice(2);
  const grid=JSON.parse(raw),configs=Object.entries(grid).reduce((sets,[field,values])=>
    sets.flatMap(c=>[values].flat().map(v=>({...c,[field]:v}))),[{}]);
  writeFileSync(file+'.jsonl','');
  for(const cfg of configs) {
    const rows=[];
    for(let i=0;i<+n;i++){
      const {row,trace}=rescue({...cfg,seed:+first+i});rows.push(row);
      if(cfg.trace)writeFileSync(file+'-'+[row.mode??'mouth',row.bot,row.seed].join('-')+'.json',JSON.stringify(trace));
    }
    appendFileSync(file+'.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
    const sum=k=>rows.reduce((t,r)=>t+Number(r[k]),0),avg=k=>+(sum(k)/rows.length).toFixed(2);
    console.log(JSON.stringify(cfg),'got',sum('got'),'died',sum('died'),'time',avg('t'),'taken',avg('taken'),'kills',avg('kills'),'hits',rows.filter(r=>r.contacts.length).length,'rock',avg('rock'));
  }
}

