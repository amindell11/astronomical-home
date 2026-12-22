import { rng, createWorld, foes, step, dist, DT, aimYaw, headingOf, clearLine, clamp, lead, wrap, dash } from '../petri/core.mjs';
import { longKite } from './range.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import { scatter, flow, installGoal } from './dipole.mjs';
import {resolveFork} from './fork.mjs';
import { install,resolve } from './collar.mjs';
import { retrieve } from './reclaim.mjs';
import { shootAt,throttle } from './narrows.mjs';
import { writeFileSync,appendFileSync } from 'node:fs';

function shadow(w,bot,state) {
  const h=w.hero,c=w.cargo;
  if(bot==='watch')return;
  if(bot==='long'){state.b??=longKite();state.b.act(w,h);return;}
  if(BOTS[bot]){
    state.b??=BOTS[bot]();state.b.act(w,h);return;
  }
  const visible=foes(w).filter(s=>clearLine(w,h,s));
  const target=bot==='cut'?visible.filter(s=>s!==c).sort((a,b)=>dist(a,c)-dist(b,c))[0]:
    visible.includes(c)?c:null;
  h.cmd.fire=false;
  if(target){
    const d=dist(h,target),p=lead(h,target,h.gun.speed),a=headingOf(p.x-h.x,p.y-h.y);
    h.cmd.yaw=aimYaw(h,a);
    h.cmd.fire=!['ram','block'].includes(bot)&&d<h.gun.range*.96&&Math.abs(wrap(a-h.yaw))<.04;
    const mov=bot==='ram'||bot==='smash',closing=mov?25:clamp(d-30,-7,12);
    throttle(h,(target.x-h.x)/d*closing,(target.y-h.y)/d*closing);
    if(mov&&h.dash<=0&&d<13&&d>6)dash(w,h,target.x-h.x,target.y-h.y);
    state.last={x:target.x,y:target.y};
  } else {
    const b=state.last??w.home;
    h.cmd.yaw=aimYaw(h,headingOf(b.x-h.x,b.y-h.y));
    h.cmd.thrust=1;h.cmd.strafe=0;
  }
}
export function runTow(cfg) {
  const {seed=1,N=5,density=0,seconds=24,bot='watch',trace=false,aimLoose=1.8}=cfg;
  const w=createWorld({seed,density,team:{faction:'bastion',minions:N-1},aimLoose});
  if(cfg.hullRadius){
    const cargo=w.ships[1],r=cfg.hullRadius;
    cargo.d={...cargo.d,radius:r,inertia:cargo.d.inertia*(r/cargo.d.radius)**2};
  }
  const original=w.ships[1].d;
  if(cfg.spawnRadius)w.ships[1].d={...original,radius:cfg.spawnRadius};
  scatter(w,{...cfg,bot});const h=w.hero,c=w.cargo;
  c.d=original;
  if(cfg.shape)install(w,cfg);
  if(cfg.fork)w.fork={impulses:0,maxSpin:0,peak:0,hero:0,any:0};
  if(cfg.contest)w.recovery=installGoal(w,-(cfg.length??50));
  if(cfg.drag!=null||cfg.cap!=null)for(const s of w.ships)s.d={...s.d,linearDrag:cfg.drag??s.d.linearDrag,maxSpeed:(cfg.cap??1)*s.d.maxSpeed};
  w.home.r=cfg.radius??5;
  const brain=flow({...cfg,dry:cfg.dry??(bot==='watch')});
  const state={},commands=[],noise=rng(seed*773+2),frames=[],pushed=new Set(),handovers=[];
  let sideHits=0,body=0,gear=0,speed=0,double=0,start=null,near=1e5,rear=0,rebounds=0,front=0,touched=0;
  const counts=new Map();
  let recent=-1,far=0,samples=0,maxRange=0;
  const capture=()=>frames.push({t:w.t,s:w.ships.map(s=>s.alive?[s.x,s.y,s.yaw,+s.cmd.fire,s.hull,s.shield,s.vx,s.vy]:null)});
  const max=Math.round(seconds/DT);
  let cause='timeout';
  for(let i=0;i<max;i++){
    if(trace&&i%5===0)capture();
    if(cfg.contest&&['grapple','hybrid','bump','brush','shove','nudge','flank'].includes(bot))retrieve(w,bot,state,cfg);
    else shadow(w,bot,state);
    if(cfg.hold||cfg.delay||cfg.yawNoise||cfg.keys){
      if(i%(cfg.hold??1)===0){
        const head=h.desiredYaw;
        if(!Number.isFinite(head))throw Error('input test requires a steering bot');
        commands.push({tick:i+(cfg.delay??0),head,cmd:{...h.cmd},err:noise.gauss()*(cfg.yawNoise??0)*Math.PI/180});
      }
      while(commands.length&&commands[0].tick<=i)state.act=commands.shift();
      const u=state.act;
      h.cmd=u?{...u.cmd}:{yaw:0,strafe:0,thrust:0,fire:false};
      if(u)h.cmd.yaw=aimYaw(h,u.head+u.err);
      if(cfg.keys){
        h.cmd.thrust=Math.round(h.cmd.thrust);h.cmd.strafe=Math.round(h.cmd.strafe);
      }
    }
    if(i>=Math.round((cfg.release??Infinity)/DT))h.cmd={yaw:0,thrust:0,strafe:0,fire:false};
    const team=foes(w),e0=w.events.length;
    brain.act(w,team);
    const flip=cfg.order==='reverse'||(cfg.order==='alternate'&&i%2);
    if(flip)w.ships.reverse();
    step(w);
    if(flip)w.ships.reverse();
    const tips=cfg.shape?resolve(w,cfg):cfg.fork?resolveFork(w,cfg):null;
    speed=Math.max(speed,Math.hypot(c.vx,c.vy));near=Math.min(near,dist(c,w.home));
    for(const a of team)if(a!==c){
      const radius=dist(a,c);
      if(radius>30)far++;
      maxRange=Math.max(maxRange,radius);
      samples++;
    }
    const hit=team.filter(s=>s!==c&&(tips?.has(s.id)||dist(s,c)<=s.d.radius+c.d.radius+.005));
    if(hit.length) {
      start??=w.t;touched+=DT;
      if(hit.length>1)double+=DT;
      const current=hit.sort((a,b)=>dist(a,c)-dist(b,c))[0];
      if(current.id!==recent) {recent=current.id;handovers.push({t:w.t,id:current.id});}
      for(const s of hit) {
        pushed.add(s.id);counts.set(s.id,(counts.get(s.id)??0)+DT);
        const q=brain.memory.get(s.id)?.direction;
        if(q?.c>0)rear+=DT;else front+=DT;
      }
    }
    for(let j=e0;j<w.events.length;j++){
      const e=w.events[j];
      if(e.e!=='hit')continue;
      if(e.id===c.id) {if(e.by>0)sideHits+=e.dmg;else if(e.by<0)gear+=e.dmg;else body+=e.dmg;}
      if(e.id>1&&e.by>1)rebounds+=e.dmg;
    }
    if(!c.alive){cause='wreck';break;}
    if(!h.alive){cause='death';break;}
    if(near<=w.home.r){cause='home';break;}
    if(cfg.contest&&dist(c,w.recovery)<=w.recovery.r){cause='recovered';break;}
  }
  if(trace)capture();
  const row={...cfg,bot,N,density,seconds,aimLoose,seed,cause,recovered:cause==='recovered',arrived:cause==='home',denied:cause==='wreck',dead:!h.alive,
    t:w.t,near,final:dist(c,w.home),endY:c.y,endX:c.x,peakSpeed:speed,touched,double,sideHits,rebounds,gear,body,
    forkStats:w.fork,collar:w.collar,far:far/samples,maxRange,holders:pushed.size,switches:handovers.length,firstTouch:start,rear,front,taken:h.taken,kills:N-foes(w).length,counts:Object.fromEntries(counts)};
  return {row,trace:{row,frames,home:w.home,recovery:w.recovery,rocks:[...w.cells.values()].flat(),events:w.events,radii:w.ships.map(s=>s.d.radius),handovers}};
}

if(process.argv[1]?.endsWith('tow_run.mjs')){
  const [file='haul',n='4',first='1',raw='{}']=process.argv.slice(2);
  const configs=Object.entries(JSON.parse(raw)).reduce((sets,[field,values])=>
    sets.flatMap(c=>[values].flat().map(v=>({...c,[field]:v}))),[{}]);
  writeFileSync(file+'.jsonl','');
  for(const cfg of configs) {
    const rows=[];
    for(let i=0;i<+n;i++){
      const {row,trace}=runTow({...cfg,seed:+first+i});rows.push(row);
      if(cfg.trace)writeFileSync(file+'-'+[row.method??'dipole',row.bot,row.density,row.seed].join('-')+'.json',JSON.stringify(trace));
    }
    appendFileSync(file+'.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
    const sum=k=>rows.reduce((t,r)=>t+Number(r[k]),0),avg=k=>+(sum(k)/rows.length).toFixed(2);
    console.log(JSON.stringify(cfg),'home',sum('arrived'),'rescued',sum('recovered'),'wreck',sum('denied'),'dead',sum('dead'),'t',avg('t'),'nearest',avg('near'),'pushers',avg('holders'),'double',avg('double'),'off',avg('far'),'far',avg('maxRange'),'friendly',avg('sideHits'),'taken',avg('taken'));
  }
}

