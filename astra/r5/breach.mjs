import {DT,aimYaw,dist,headingOf,lead,step,rng,clamp,wrap,rocksNear} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {rig} from './raid.mjs';
import {plan,settle,press,capture} from './sector.mjs';
import {batch} from './batch.mjs';

const target={x:0,y:0,vx:0,vy:0};
function intersect(b,q,r){
  const dx=b.vx*DT,dy=b.vy*DT;
  const x=b.x-dx-q.x,y=b.y-dy-q.y;
  const u=dx*dx+dy*dy,v=x*dx+y*dy,w=x*x+y*y-r*r;
  if(w<0)return 0;
  if(v>=0||v*v<=u*w)return Infinity;
  const t=w/(-v+Math.sqrt(v*v-u*w));
  return t<=1?t:Infinity;
}
export function countShots(A,z,c){
  const w=A.w,h=w.hero;
  for(const b of A.prior.flight){
    if(b.by!==h)continue;
    if(b.id>=A.prior.seq)z.fired++;
    if(b.left<=0)continue;
    const t=intersect(b,target,c.size);
    const survives=w.shots.includes(b);
    if(t!==Infinity){
      const stopped=!survives&&(w.ships.some(o=>o!==h&&o.alive&&intersect(b,o,o.d.radius)<=t)
        ||rocksNear(w,b,1).some(o=>intersect(b,o,o.r)<=t));
      if(!stopped){
        z.hits++;
        if(z.first===null)z.first=w.t;
        if(z.hits===c.need)z.done=w.t;
        if(h.y>=0)z.fromNorth++;else z.fromSouth++;
        z.hitRange+=dist(h,target);
        if(survives)w.shots.splice(w.shots.indexOf(b),1);
        continue;
      }
    }
    if(!survives)z.blocked++;
  }
}
function controls(A,c,z){
  const {w}=A,h=w.hero,p=w.prize,lag=c.clean?0:Math.round(c.latency/DT),random=rng(w.seed*3967+317),orders=[];
  const turn=c.turn!==undefined;
  if(turn&&!c.faceFirst)h.yaw=0;
  let cmd={head:h.yaw,thrust:0,strafe:0,fire:false};
  let approach=!!c.edge,ready=!turn;
  return k=>{
    const t=k*DT;
    if(k%5===0){
      const first=k===0,second=k===Math.round(c.pressAt*10)*5;
      const show=c.move!=='straight'&&(first||second);
      const wait=c.move==='straight'?0:c.wait;
      const exiting=z.hits>=c.need;
      if(approach&&(h.y<=(c.corner??2)||t-wait>5))approach=false;
      if(turn&&!ready&&(h.y<=c.turn||t-wait>=c.latest)){
        ready=true;z.turnAt=t;z.turnY=h.y;
      }
      const x=(exiting?0:approach?c.edge:c.stopX??0)-h.x;
      const y=(exiting?-55:approach?(c.corner??2)-3:c.stop)-h.y;
      const L=Math.hypot(x,y)||1;
      const noise=random.gauss()*(c.clean?0:c.error)*Math.PI/180;
      const aim=lead(h,target,h.gun.speed);
      const dx=show?p.x+(first?0:(c.flip?-24:24))-h.x:exiting?x:ready?aim.x-h.x:0;
      const dy=show?p.y-h.y:exiting?y:ready?aim.y-h.y:1;
      const yaw=headingOf(dx,dy)+noise;
      const cursor=show&&c.move==='throw'?{x:h.x+dx*Math.cos(noise)-dy*Math.sin(noise),y:h.y+dx*Math.sin(noise)+dy*Math.cos(noise)}:null;
      const v=t<wait?0:Math.min(c.speed,c.k*L);
      drive(h,v*x/L,v*y/L);
      const fire=!show&&t>=wait&&ready&&!exiting&&Math.abs(wrap(yaw-h.yaw))<c.window;
      orders.push({due:k+lag,head:yaw,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe),cursor,fire});
    }
    if(orders.length&&orders[0].due<=k){
      cmd=orders.shift();if(cmd.cursor)press(w,cmd.cursor);
    }
    const brush=!c.clean&&k%250<8;
    h.cmd={thrust:cmd.thrust,strafe:brush?(Math.floor(k/250)%2?1:-1):cmd.strafe,yaw:aimYaw(h,cmd.head),fire:cmd.fire};
  };
}

export function breach(seed,options={},stride=0){
  const c={move:'straight',limit:26,need:3,size:1.2,stop:4,latest:3,k:1.1,speed:19,window:.36,
    error:5,latency:.3,wait:1.1,pressAt:.7,half:false,...options};
  const A=rig(seed,c),w=A.w,h=w.hero,p=w.prize;
  h.gun.dmg=0;
  const z={seed,out:0,complete:0,died:0,time:0,damage:0,seconds:0,fired:0,hits:0,blocked:0,first:null,done:null,
    fromNorth:0,fromSouth:0,hitRange:0,threw:0,wrong:0,turnAt:null,turnY:null,shotKills:0,guardDeaths:0,
    threats:0,went:0,depart:0,chase:0,offTime:0,opened:0,firstHit:null,closest:100,contact:0,visible:0};
  const act=controls(A,c,z),frames=[];
  let away=0;
  for(let k=0;k<Math.round(c.limit/DT)&&h.alive;k++){
    act(k);
    if(stride&&k%stride===0)frames.push({...capture(A),hits:z.hits});
    plan(A);step(w);settle(A);countShots(A,z,c);
    if(z.firstHit===null&&h.taken>0)z.firstHit=w.t;
    const d=dist(h,target);
    z.closest=Math.min(d,z.closest);
    if(d<7)z.seconds+=DT;
    const team=A.B.filter(q=>q.alive);
    if(w.t<=10.000001){
      const far=team.filter(q=>Math.hypot(q.x-clamp(q.x,-6,6),q.y)>10);
      z.offTime+=far.length*DT;
      away=far.length>=2?away+DT:0;
      if(away>=.5-1e-8)z.depart=1;
      if(far.some(q=>q.mark?.body===p))z.went=1;
      if(team.some(q=>q.mark?.body===p))z.chase+=DT;
      const bodies=[...team,p,...(A.twin?[A.twin]:[])];
      if(bodies.every(q=>Math.hypot(q.x,q.y-clamp(q.y,0,9))>q.d.radius+h.d.radius))z.opened+=DT;
      const L=d*d||1;
      if(!bodies.some(q=>{
        const t=clamp((q.x*h.x+q.y*h.y)/L,0,1);
        return Math.hypot(q.x-h.x*t,q.y-h.y*t)<q.d.radius;
      }))z.visible+=DT;
      if(bodies.some(q=>dist(q,h)<h.d.radius+q.d.radius+.04))z.contact=1;
    }
    if(h.alive&&z.hits>=c.need&&h.y<=-35){z.out=1;break;}
  }
  z.time=w.t;z.damage=h.taken;z.died=+!h.alive;z.complete=+(z.hits>=c.need);
  z.threw=+(w.trawl.id===p.id&&w.trawl.reason==='throw');
  z.wrong=+(w.trawl.id!=null&&w.trawl.id!==p.id);
  z.guardDeaths=A.losses.filter(a=>a.side===1).length;z.threats=A.stats.bShots;
  if(h.gun.dmg||z.hits>z.fired||z.fired!==A.stats.hShots)throw Error('Laser accounting');
  return stride?{seed,c,row:z,frames,losses:A.losses,deck:A.deck}:z;
}
if(process.argv[1]?.endsWith('breach.mjs'))batch(breach,['out','complete','hits','damage','threw','depart']);
