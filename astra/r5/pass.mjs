import {DT,dist,clamp,rng,headingOf,aimYaw,rocksNear,clearLine} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {hook as latch} from '../r4/trawl.mjs';
import {sector,tick,capture,report,press,ownership} from './sector.mjs';

export function pass(seed,options={},interval=0){
  const c={hp:1e6,arrival:7,lane:15,from:25,exit:32,arm:'switch',pace:19,window:14,delay:.3,error:5,...options};
  const A=sector(seed,{...c,player:false}),w=A.w,h=w.hero,p=w.prize;
  const frames=[];
  for(let k=0;k<Math.round(c.arrival/DT);k++){
    if(interval&&k%interval===0)frames.push(capture(A));
    tick(A);
  }
  const prior=report(A);
  if(c.align){c.lane=p.x;c.from-=p.y;c.exit+=p.y;}
  h.x=c.lane;h.y=-c.from;h.yaw=headingOf(0,1);
  while(rocksNear(w,h,h.d.radius).length||w.ships.some(o=>o.alive&&dist(h,o)<h.d.radius+o.d.radius+.2))h.y-=.5;
  h.alive=true;h.cloaked=false;A.c.player=true;
  const rand=rng(seed*601+77),queue=[];
  let cmd={head:h.yaw,thrust:0,strafe:0},hook=null,shot=null,close=Infinity,goal=false,haul=false,looked=null,got=0;
  if(c.latched&&c.arm!=='burn'){
    if(!c.fake)latch(w,p);
    hook=0;looked=ownership(A);
  }
  const elapsed=()=>w.t-prior.t;
  const act=()=>{
    const t=elapsed();
    if(w.tick%5===0){
      const noise=rand.gauss()*c.error*Math.PI/180;
      const can=dist(h,p)<(c.grab??29)&&clearLine(w,h,p);
      const pressNow=hook===null&&can;
      const release=hook!==null&&shot===null&&t-hook>=.60-1e-6;
      const stealing=c.arm==='take';
      const aim=c.arm!=='burn'&&(hook===null||release&&!stealing);
      const x=stealing&&hook===null?p.x:c.lane;
      let thrust=0,strafe=0,head=headingOf(x-h.x,Math.max(2,c.exit-h.y)),cursor=null;
      if(aim){
        const dt=c.lead?Math.min(1,c.delay+dist(h,p)/60):0;
        const target=release?(p.x>=0?{x:A.rock.x,y:0}:A.pile):{x:p.x+p.vx*dt,y:p.y+p.vy*dt};
        const dx=target.x-h.x,dy=target.y-h.y;
        head=headingOf(dx,dy);
        if(pressNow||release)cursor={x:h.x+Math.cos(noise)*dx-Math.sin(noise)*dy,y:h.y+Math.sin(noise)*dx+Math.cos(noise)*dy};
      }
      if(pressNow){hook=t;looked=ownership(A);}
      if(release)shot=t;
      drive(h,clamp(1.2*(x-h.x),-15,15),c.pace);
      thrust=Math.round(h.cmd.thrust);strafe=Math.round(h.cmd.strafe);
      queue.push({due:w.tick+Math.round(c.delay/DT),thrust,strafe,head:head+noise,cursor});
    }
    if(queue.length&&queue[0].due<=w.tick){
      cmd=queue.shift();
      if(cmd.cursor&&!c.fake)press(w,cmd.cursor);
    }
    h.cmd={thrust:cmd.thrust,strafe:cmd.strafe,yaw:aimYaw(h,cmd.head),fire:false};
  };
  let exitAt=null,passedBeforeThrow=false;
  for(let k=0;k<Math.round(c.window/DT)&&h.alive;k++){
    if(interval&&k%interval===0)frames.push(capture(A));
    tick(A,act);
    if(dist(h,p)<close)close=dist(h,p);
    if(h.alive&&h.y>=c.exit&&Math.abs(h.x-c.lane)<15&&exitAt===null){exitAt=elapsed();goal=true;passedBeforeThrow=w.trawl.reason!=='throw';}
    if(goal&&p.y>=c.exit&&w.trawl.id===p.id)haul=true;
    if(haul||goal&&c.arm!=='take')break;
  }
  const z=report(A);
  const row={...z,priorOwner:prior.end,priorDead:prior.dead,priorFirst:prior.first,elapsed:elapsed(),exitAt,
    success:+goal,haul:+haul,bothAlive:+h.alive,untouched:+(goal&&h.taken===0),xHero:h.x,yHero:h.y,
    incoming:z.dead-prior.dead,took:h.taken,hull:h.hull,shield:h.shield,firstLook:looked??'none',close,
    sent:+(w.trawl.id===p.id&&w.trawl.reason==='throw'),hooked:+(w.trawl.id===p.id),otherHook:+(w.trawl.id!=null&&w.trawl.id!==p.id),thrown:+(w.trawl.reason==='throw'),early:+passedBeforeThrow};
  return interval?{seed,c,row,frames,losses:A.losses,rock:A.rock,pile:A.pile}:row;
}

