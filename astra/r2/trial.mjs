import {reinforce} from '../../petri/more.mjs';
import {DT,step,dist,foes,clearLine} from '../../petri/core.mjs';
import {defaults,common,create,plan,settle,frame} from './game.mjs';
import {player} from './pilots.mjs';
import {appendFileSync,writeFileSync} from 'node:fs';

export function run(o){
  const cfg={...defaults,seconds:30,bot:'watch',...(o.same?common:{}),...o};
  if(cfg.bot==='watch')Object.assign(cfg,{x:0,y:-80});
  const w=create(cfg),h=w.hero,c=w.cargo,hero=player(cfg),frames=[];
  const T=Math.round(cfg.seconds/DT);
  const more=cfg.reinforce?reinforce(w,'bastion'):null;
  let arrivals=0,clearSeconds=0,entered=0,unseenArrivals=0;
  const start=w.ships.map(s=>[s.x,s.y,s.yaw]);
  let result='timeout',maxX=0,minX=0,peak=0,path=0,first=null,back=0,wobble=0,old=0;
  for(let i=0;i<T;i++){
    if(more){
      const n=w.ships.length;
      arrivals=more().length;
      for(let j=n;j<w.ships.length;j++){
        const s=w.ships[j];s.crew=cfg.crew;entered++;
        if(!clearLine(w,s,h))s.known=null;
        if(dist(s,c)>=70)unseenArrivals++;
      }
    }
    if(!w.ships.some(s=>s!==w.cargo&&s.side===1&&s.alive))clearSeconds+=DT;
    if(cfg.trace&&i%5===0)frames.push(frame(w));
    const x=c.x,y=c.y;
    hero(w);
    if(cfg.interval && h.gun.sinceShot<cfg.interval)h.cmd.fire=false;
    const snap=plan(w,cfg);
    step(w);
    const verdict=settle(w,snap,cfg);
    const v=Math.hypot(c.vx,c.vy);
    first??=v>1?w.t:null;
    maxX=Math.max(maxX,c.x);minX=Math.min(minX,c.x);peak=Math.max(peak,v);
    path+=Math.hypot(c.x-x,c.y-y);
    if(c.vx<-2)back+=DT;
    wobble+=Math.abs(v-old);old=v;
    if(!Number.isFinite(peak+path))throw Error('invalid state');
    if(verdict){result=verdict;break;}
  }
  const row={...o,result,t:w.t,hp:h.alive?h.hull+h.shield:0,taken:h.taken,kills:cfg.N+entered-foes(w).filter(s=>s!==c).length,arrivals,entered,unseenArrivals,clearSeconds,unopposed:foes(w).every(s=>s===w.cargo),
    xFinal:c.x,yFinal:c.y,maxX,minX,peak,path,first,back,wobble,metrics:w.metrics,...w.summary};
  row.homeY=w.home.y;row.blueY=w.recovery.y;
  row.pilotKills=0;row.laserKills=0;
  for(let j=0;j<w.events.length;j++){
    const e=w.events[j];
    if(e.e==='kill'&&e.by===0&&e.id!==c.id){row.pilotKills++;if(w.events[j-1].dmg===h.gun.dmg)row.laserKills++;}
  }
  if(!cfg.trace)return {row};
  frames.push(frame(w));
  return {row,trace:{row,start,frames,events:w.events,rocks:[...w.cells.values()].flat(),
    goals:w.goals,blue:w.recovery,radii:w.ships.map(s=>s.d.radius),crews:w.ships.map(s=>s.crew??null)}};
}
export function gridRun(file,n,first,grid,fn=run) {
  const sets=Object.entries(grid).reduce((a,[k,vs])=>a.flatMap(c=>[vs].flat().map(value=>({...c,[k]:value}))),[{}]);
  writeFileSync(file+'.jsonl','');
  for(const [ci,opts] of sets.entries()){
    const rows=[];
    for(let i=0;i<n;i++) {
      const {row,trace}=fn({...opts,seed:first+i});rows.push(row);
      if(trace)writeFileSync([file,ci,opts.crew,opts.bot,first+i].join('_')+'.json',JSON.stringify(trace));
    }
    appendFileSync(file+'.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
    const count=f=>rows.reduce((x,r)=>x+Number(f(r)),0),mean=f=>+(count(f)/n).toFixed(2);
    console.log(ci,opts.crew,opts.bot,['blue','bastion','shoal','veil','wreck','death','timeout'].map(k=>count(r=>r.result===k)).join('/'),
      't',mean(r=>r.t),'hp',mean(r=>r.taken),'peak',mean(r=>r.peak),'veilTouches',count(r=>r.metrics.veil.contacts>0),'byshot',mean(r=>r.metrics.veil.hullShots),'breaks',mean(r=>r.breaks));
  }
}
if(process.argv[1]?.endsWith('trial.mjs')){
  const [file,n,first,raw]=process.argv.slice(2);gridRun(file,+n,+first,JSON.parse(raw));
}

