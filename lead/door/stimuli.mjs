import {DT,integrate,dist} from '../../petri/core.mjs';

export function witness(){
  return {motion:[],fields:{
    firstKnown:null,firstMotion:null,firstPowered:null,firstBurn:null,firstBump:null,
    firstBurnDistance:null,firstOwnShot:null,firstVeilShot:null,firstVeilHit:null,firstAimedHit:null,
    firstRangeAfterBurn:null,firstRoundAfterBurn:null,firstHitAfterBurn:null,notices:0,bumps:0,
    powered:0,firstVShotBehind:null,charge:null,shotsAtYou:0,hitsAtYou:0,stray:0,
    seenRear:0,quietRear:0,heardRear:0,rangeRear:0
  }};
}
export function independentFlight(h){
  const {x,y,vx,vy,yaw,yawRate,d,cmd}=h;
  const ghost={x,y,vx,vy,yaw,yawRate,d};
  integrate(ghost,cmd.thrust,cmd.strafe,cmd.yaw,d,DT);
  return ghost;
}
export function record(w,h,prior,trace){
  trace.motion.push({power:Math.hypot(h.cmd.thrust,h.cmd.strafe)>.12,
    contact:Math.hypot(h.vx-prior.vx,h.vy-prior.vy)>1e-6||dist(h,prior)>1e-6});
}
export function noticed(w,team,trace,prev,current){
  const z=trace.fields;
  if(current)z.firstKnown??=w.t;
  if(!prev||!current)return;
  const a=current.t-prev.t;
  if(a<=.05)return;
  const q=Math.exp(-.3*a),u=(1-q)/.3;
  const impulse=a<.35?Math.max(0,Math.hypot(current.vx-prev.vx*q,current.vy-prev.vy*q)-.05):
    Math.min(40,2*Math.hypot(current.x-prev.x-prev.vx*u,current.y-prev.y-prev.vy*u)/a);
  if(impulse<=1e-8)return;
  const span=trace.motion.slice(Math.round(prev.t/DT)+1,Math.round(current.t/DT)+1);
  z.notices++;z.firstMotion??=w.t;
  if(span.some(s=>s.contact)){z.bumps++;z.firstBump??=w.t;}
  if(!span.some(s=>s.power))return;
  z.powered++;z.firstPowered??=w.t;
  if(z.firstBurn==null&&a<.35&&!span.some(s=>s.contact)){
    z.firstBurn=w.t;
    z.firstBurnDistance=Math.min(...team.map(s=>dist(current,s)));
  }
}

function aimed(a,s){return a.observer?.minds.get(s.id)?.on?.kind==='you';}
function emission(a,s,toward){
  const z=a.trace.fields,w=a.w;
  if(s.side!==3)return;
  z.firstVeilShot??=w.t;
  if(!toward)return;
  z.shotsAtYou++;z.firstOwnShot??=w.t;
  if(w.hero.y<a.g.y)z.firstVShotBehind??=w.t;
  if(z.firstBurn!=null)z.firstRoundAfterBurn??=w.t;
}
export function births(a,shots,seq){
  for(const b of shots)if(b.id>=seq&&b.by.side===3){
    const to=aimed(a,b.by);a.directions.set(b,to);emission(a,b.by,to);
  }
}
export function incoming(a,shots,e){
  const {w,h}=a,z=a.trace.fields;
  if(e.e==='beam'||e.e==='charge'){
    const s=w.ships[e.id];if(s.side!==3)return;
    if(e.e==='beam')emission(a,s,aimed(a,s));
    else if(aimed(a,s))z.charge??=w.t;
  }
  if(e.e!=='hit'||e.id!==h.id||w.ships[e.by]?.side!==3)return;
  z.firstVeilHit??=w.t;
  if(z.firstBurn!=null)z.firstHitAfterBurn??=w.t;
  const enemy=w.ships[e.by];
  const shot=shots.find(b=>b.by===enemy&&b.left>0&&!w.shots.includes(b)&&near(b,h));
  const direct=shot?a.directions.get(shot):aimed(a,enemy);
  if(direct){z.hitsAtYou++;z.firstAimedHit??=w.t;}else z.stray++;
}
function near(b,h){
  const x=b.x-h.x,y=b.y-h.y,dx=-b.vx*DT,dy=-b.vy*DT;
  const t=Math.min(1,Math.max(0,-(x*dx+y*dy)/(dx*dx+dy*dy)));
  return Math.hypot(x+dx*t,y+dy*t)<h.d.radius;
}
