import { rng, foes, headingOf, aimYaw, gunner, dist, rocksNear, clamp, DT } from '../petri/core.mjs';
import { trimSample } from './sight.mjs';
import { throttle } from './narrows.mjs';

export function installGoal(w,offset) {
  const candidate={x:offset,y:0};
  for(let i=0;i<50;i++) {
    candidate.y=i%2?i+1:-i;
    if(!rocksNear(w,candidate,4).length)return {...candidate,r:5};
  }
  throw Error('No clear receiver');
}

export function scatter(w,opts={}) {
  const c=w.ships[1],rand=rng(16411*w.seed+73),home=installGoal(w,opts.length??50);
  c.x=c.y=0; c.vx=c.vy=0;c.yaw=headingOf(home.x,home.y);
  w.cargo=c;w.home=home;
  const start=opts.start??'random';
  const crew=foes(w).filter(s=>s!==c),members=[c];
  const dir=rand()*Math.PI*2;
  for(const s of crew) {
    let n=0;
    do {
      let a=dir+Math.PI*2*(s.id-2)/crew.length+(rand()-.5)*.62;
      if(start==='back')a=Math.PI+.6*(s.id-2-(crew.length-1)/2)+(rand()-.5)*.23;
      if(start==='front')a=.65*(s.id-2-(crew.length-1)/2)+(rand()-.5)*.23;
      const r=6+rand()*9;
      s.x=r*Math.cos(a);s.y=r*Math.sin(a);
      if(++n>40){s.x=18*rand()-9;s.y=18*rand()-9;}
      if(n>400)throw Error('crowded setup');
    } while(members.some(a=>dist(a,s)<a.d.radius+s.d.radius+.5)||rocksNear(w,s,s.d.radius+.5).length);
    s.yaw=headingOf(-s.x,-s.y);members.push(s);
  }
  const h=w.hero;
  const x0=opts.x??(opts.bot==='watch'?-75:28);
  h.x=x0;h.y=opts.y??-25;
  for(let i=0;rocksNear(w,h,4).length;i++){
    if(i>40) throw Error('hero blocked');
    h.y-=1;
  }
  h.yaw=headingOf(-h.x,-h.y);
  w.briefing={...w.briefing,x:h.x,y:h.y,yaw:h.yaw};
}

export function course(s,b,goal,method='dipole') {
  const D=dist(s,b),mx=(b.x-s.x)/D,my=(b.y-s.y)/D;
  const len=dist(b,goal),x=(goal.x-b.x)/(len||1),y=(goal.y-b.y)/(len||1);
  const c=mx*x+my*y;
  let vx=2*c*mx-x,vy=2*c*my-y;
  if(method==='blind'){vx=mx;vy=my;}
  if(method==='radial'){vx=c*mx;vy=c*my;}
  if(method==='parallel'){vx=x;vy=y;}
  if(method==='offset') {
    vx=mx*D-x*(s.d.radius+b.d.radius)*.85;
    vy=my*D-y*(s.d.radius+b.d.radius)*.85;
  }
  if(method==='cosine'){vx+=mx;vy+=my;}
  if(method==='bounded'){
    vx=(.5+1.5*c)*mx-x;vy=(.5+1.5*c)*my-y;
  }
  const magnitude=Math.hypot(vx,vy)||1;
  return {vx:vx/magnitude,vy:vy/magnitude,c,range:D};
}

export function flow(opts={}) {
  const memory=new Map();
  return {name:'flow',memory,act(w,team){
    const c=w.cargo;
    c.cmd={thrust:0,strafe:0,yaw:0,fire:false};
    for(const s of team){
      if(s===c)continue;
      if(opts.strict)trimSample(w,s);
      gunner(w,s,{hold:!!opts.dry});
      if(!c.alive){s.cmd.thrust=s.cmd.strafe=0;continue;}
      let m=memory.get(s.id);
      if(!m)memory.set(s.id,m={});
      if(dist(c,s)<70 && (!m.data || (w.tick+s.id)%(opts.radio??5)===0)){
        m.data={x:c.x,y:c.y,vx:c.vx,vy:c.vy,d:c.d,t:w.t};
      }
      if(!m.data){s.cmd.thrust=s.cmd.strafe=0;continue;}
      const b={...m.data},age=Math.min(.6,w.t-b.t);
      b.x+=age*b.vx;b.y+=age*b.vy;
      const q=course(s,b,w.home,opts.method);
      const speed=+(opts.speed??7);
      const vx=b.vx+q.vx*speed,vy=b.vy+q.vy*speed;
      m.direction=q;
      if(opts.face!=='player'){
        const ax=(vx-s.vx)*3+s.vx*s.d.linearDrag,ay=(vy-s.vy)*3+s.vy*s.d.linearDrag;
        s.cmd.yaw=aimYaw(s,headingOf(ax,ay));
      }
      throttle(s,vx,vy);
    }
  }};
}

