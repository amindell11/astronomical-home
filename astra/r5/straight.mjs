import {createWorld,step,rng,DT,headingOf,clamp,dist,aimYaw,foes,wrap,hurt} from '../../petri/core.mjs';
import shared from './shared.mjs';

export const settings={speed:20,speedLimit:25,hold:false,delay:.30,error:5,aimLoose:1.8,range:87,duration:6,N:4,gun:false};
export function straight(seed,options={},save=0){
  const c={...settings,...options},R=rng(seed*14311+7),random=rng(seed*1253+89);
  const w=createWorld({seed,density:0,aimLoose:c.aimLoose,team:{faction:'bastion',minions:c.N-1,rivals:1},hullsStopShots:true});
  const angle=R()*Math.PI*2,nx=Math.cos(angle),ny=Math.sin(angle),p=(d,b=0)=>({x:d*nx-b*ny,y:d*ny+b*nx});
  const h=w.hero,crew=foes(w),origin={x:0,y:0};
  for(const [j,s] of crew.entries()){
    const a=angle+j*2*Math.PI/c.N+(R()-.5)*1.4,r=4+R()*(c.start??17);
    s.x=r*Math.cos(a);s.y=r*Math.sin(a);s.yaw=2*Math.PI*R();
  }
  Object.assign(h,p(c.range,c.off??0));
  h.vx=-nx*c.speed;h.vy=-ny*c.speed;
  const rev=c.reverse?-1:1;
  const face=headingOf(-nx,-ny);
  h.yaw=wrap(face+(rev===1?0:Math.PI));
  w.briefing={...w.briefing,t:-1e4};
  const mind=shared({hatches:[origin],...c,speed:c.squadSpeed??12});
  const frames=[],queue=[];
  let aim=h.yaw,target=c.speed,lateral=0,nearest=Infinity,near=0,stop=0,bounce=0,bump=0,first=-1,reach=-1;
  let approach=0,expected=0,guards=0,inside=0,sample=0,closest=Infinity,contacts=0,ahead=0,firstHit=0,preSpeed=0;
  let firstBounce=-1,idealSpeed=null,firstTouch=-1,finish=-1,brake=0;
  const sign=(q)=>q.x*nx+q.y*ny;
  for(let k=0;k<Math.ceil((c.range/c.speed+c.duration)/DT)&&h.alive;k++){
    const D=dist(h,origin),d=sign(h),v=-(h.vx*nx+h.vy*ny),y=-h.x*ny+h.y*nx;
    if(k%5===0){
      const want=c.hold?clamp(1.3*d,-c.speed,c.speed):c.speed;
      const hd=c.follow?headingOf(-h.x,-h.y):face;
      queue.push({at:k+Math.round(c.delay/DT),want,head:wrap(hd+(rev<0?Math.PI:0)+c.error*Math.PI/180*random.gauss()),cross:clamp(-y*1.8,-12,12)});
    }
    if(queue.length&&queue[0].at<=k){const o=queue.shift();aim=o.head;target=o.want;lateral=o.cross;}
    const damp=1/(1+h.d.linearDrag*DT);
    const ax=clamp(((-target*nx-lateral*ny)-h.vx)*2.4+h.d.linearDrag*damp*h.vx,-40,40);
    const ay=clamp(((-target*ny+lateral*nx)-h.vy)*2.4+h.d.linearDrag*damp*h.vy,-40,40);
    const s=Math.sin(h.yaw),co=Math.cos(h.yaw),force=h.d.mass*clamp(-ax*s+ay*co,-h.d.rev/h.d.mass,(c.full?h.d.fwd:h.d.rev)/h.d.mass);
    const strafe=h.d.maxStrafe+(h.d.minStrafe-h.d.maxStrafe)*Math.min(1,Math.hypot(h.vx,h.vy)/h.d.maxSpeed);
    h.cmd={thrust:force/(force>=0?h.d.fwd:h.d.rev),strafe:clamp((ax*co+ay*s)*h.d.mass/strafe,-1,1),yaw:aimYaw(h,aim),fire:false};
    const team=foes(w);
    mind.act(w,team);
    if(!c.gun)for(const q of team)q.cmd.fire=false;
    if(save&&k%save===0)frames.push({t:w.t,s:w.ships.filter(q=>q.alive).map(q=>[q.id,q.x,q.y,q.yaw,q.d.radius,q.vx,q.vy,q.mark?.x,q.mark?.y])});
    nearest=Math.min(nearest,D);
    if(D<7){if(reach<0)reach=w.t;near+=DT;stop+=DT;inside=Math.max(inside,stop);}else stop=0;
    if(d>7&&d<30){
      const ray=team.some(o=>sign(o)>0&&sign(o)<d&&Math.abs(o.x*h.y-o.y*h.x)/D<o.d.radius);
      if(ray)guards++;
      sample++;
    }
    if(d>28&&d<31){approach+=v;expected++;}
    if(idealSpeed===null&&d<60)idealSpeed=v;
    if(near>=3&&finish<0)finish=w.t;
    if(d>7&&v<0)brake+=DT;
    const prior=w.events.length;
    if(first<0)preSpeed=v;
    step(w);
    const newv=-(h.vx*nx+h.vy*ny);
    for(const o of team)if(dist(h,o)<=o.d.radius+h.d.radius+.04&&v-newv>1){
      contacts++;
      if(first<0){first=w.t;firstHit=D;}
      closest=Math.min(closest,D);
      if(D>=7)bump=1;
      if(v>0&&newv<0&&D>=7){bounce=1;if(firstBounce<0)firstBounce=w.t;}
      if(firstTouch<0)firstTouch=D;
      if(D>=7&&reach<0)ahead=1;
    }
    if(!c.hold&&(sign(h)<-8||w.t>c.range/c.speed+1.5))break;
  }
  const row={seed,reverse:+!!c.reverse,closest:nearest,entered:+(reach>=0),dwell:near,worked:+(near>=3),continuous:inside,reach,
    first,bump,bounce,ahead,contacts,firstBounce,idealSpeed,firstTouch,finish,brake,atHit:firstHit,guard:guards/(sample||1),speed:approach/(expected||1),preSpeed,damage:h.taken,dead:+!h.alive,time:w.t};
  return save?{row,c,frames,angle}:row;
}

