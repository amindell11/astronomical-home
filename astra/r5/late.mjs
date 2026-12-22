import fs from 'node:fs';
import {sit} from './sit.mjs';
import {DT,dist,nose,wrap,headingOf,clearLine,clamp} from '../../petri/core.mjs';

function gap(a,b,s,r){
  const dx=b.x-a.x,dy=b.y-a.y;
  const u=clamp(((s.x-a.x)*dx+(s.y-a.y)*dy)/(dx*dx+dy*dy||1),0,1);
  return Math.hypot(a.x+u*dx-s.x,a.y+u*dy-s.y)-r;
}
function along(a,b,s,r){
  const dx=b.x-a.x,dy=b.y-a.y,L=Math.hypot(dx,dy)||1;
  const x=s.x-a.x,y=s.y-a.y,t=(x*dx+y*dy)/L;
  return t>0&&t<L&&Math.abs(x*dy-y*dx)<r*L;
}
function poses(h,T){
  const a=nose(T),d=dist(h,T)||1;
  const x=(h.x-T.x)/d,y=(h.y-T.y)/d;
  return {x,y,d,rear:x*a.x+y*a.y<0,off:Math.abs(wrap(h.yaw-headingOf(-x,-y)))>.21};
}
function reason(w,T){
  if(!T.alive)return 'victimLost';
  const q=poses(w.hero,T);
  if(!q.rear)return 'turned';
  if(q.off)return 'aim';
  if(q.d>55)return 'range';
  if(!clearLine(w,w.hero,T))return 'rock';
  return '';
}
function reach(s,t,h,T){
  const drag=s.d.linearDrag,q=1/(1+DT*drag),u=(1-q**t)/drag;
  const extra=Math.hypot(Math.max(s.d.fwd,s.d.rev),s.d.maxStrafe)/s.d.mass*DT/(1-q)*(t*DT-u);
  return gap(h,T,{x:s.x+u*s.vx,y:s.y+u*s.vy},s.d.radius+extra)<=1e-6;
}
function snapshot(o){
  return {x:o.x,y:o.y,vx:o.vx,vy:o.vy,id:o.id,d:o.d,actual:o};
}

function watch(seed,variant,records){
  const open=new Map(),follow=[];
  return (w,team)=>{
    const h=w.hero;
    for(const e of [...follow]){
      const {T,z,plan,others}=e;
      const dt=w.tick-e.tick;
      const physical=plan.some(q=>q.actual.alive&&along(h,T,q.actual,q.d.radius));
      if(z.end){
        if(physical&&T.alive)z.later=1;
        if(physical||!T.alive||dt>=(z.duration+1)/DT)follow.splice(follow.indexOf(e),1);
        continue;
      }
      const ended=reason(w,T);
      if(ended){
        z.end=ended;z.duration=dt*DT;
        z.victimTurn=+(T.alive&&(nose(T).x*e.v.x+nose(T).y*e.v.y)>=0);
        z.bearingTurn=+(T.alive&&(h.x-T.x)*e.f.x+(h.y-T.y)*e.f.y>=0);
        open.delete(T);continue;
      }
      if(!z.possible&&plan.some(q=>reach(q,dt,h,T)))z.possible=1;
      if(!z.anyPossible&&others.some(q=>reach(q,dt,h,T)))z.anyPossible=1;
      if(physical){z.arrived=1;z.later=1;}
      if(team.some(o=>o!==T&&along(h,T,o,o.d.radius)))z.anyArrival=1;
      if(z.changed==null&&!plan.some(q=>q.actual.alive&&q.actual.mark&&!q.actual.mark.body&&along(h,T,q.actual.mark,q.d.radius)))z.changed=dt*DT;
    }
    if(w.tick%5)return;
    for(const T of team){
      if(open.has(T)||reason(w,T))continue;
      const rest=team.filter(s=>s!==T);
      if(rest.some(s=>along(h,T,s,s.d.radius)))continue;
      const promises=rest.filter(s=>s.mark&&!s.mark.body&&along(h,T,s.mark,s.d.radius));
      if(!promises.length)continue;
      const plan=promises.map(snapshot),others=rest.map(snapshot);
      const gap0=Math.min(...plan.map(s=>gap(h,T,s,s.d.radius)));
      const z={variant,seed,t:w.t,victim:T.id,n:plan.length,gap:gap0,possible:0,anyPossible:0,
        arrived:0,anyArrival:0,later:0,changed:null,end:'',duration:null,victimTurn:0,bearingTurn:0};
      const e={z,T,tick:w.tick,plan,others,v:poses(h,T),f:nose(T)};
      open.set(T,e);follow.push(e);records.push(z);
    }
  };
}

const [file='promises',source='shoulder',first='437001',n='16',arms='hunterRear,hunterBow']=process.argv.slice(2);
const {common,plan}=JSON.parse(fs.readFileSync(source+'.json','utf8'));
const [title,...raw]=fs.readFileSync(source+'.csv','utf8').trim().split(/\r?\n/);
const keys=title.split(',');
const f=fs.openSync(file+'.csv','wx');let header;
for(const mode of arms.split(',')){
  const events=[];
  for(let i=0;i<+n;i++){
    const seed=+first+i,records=[];
    const r=sit(seed,{...common,...plan[mode]},0,watch(seed,mode,records));
    const orig=raw.find(x=>x.startsWith(mode+','+seed+',')).split(',');
    keys.forEach((k,j)=>{if(j&&orig[j]&&!(Math.abs(r[k]-Number(orig[j]))<.00000051))throw Error('Trace changed '+mode+' '+seed+' '+k);});
    for(const z of records){
      if(!header){header=Object.keys(z);fs.writeSync(f,header.join(',')+'\n');}
      fs.writeSync(f,header.map(k=>typeof z[k]==='number'?+z[k].toFixed(6):z[k]).join(',')+'\n');
    }
    events.push(...records.filter(q=>q.end));
  }
  console.log(mode,events.length,'possible',events.filter(z=>z.possible).length,'actual',events.filter(z=>z.arrived).length,'late',events.filter(z=>z.later&&!z.arrived).length);
}
fs.closeSync(f);

