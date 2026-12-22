import {DT,step,dist,headingOf,aimYaw,clamp,lead,rng,wrap,hurt} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {defaults,create,live,blockers,prepare,finish} from './yard.mjs';
import {make} from './shield.mjs';
import {light} from './rays.mjs';
import {sample} from './run.mjs';

export function ballast(seed,options={},save=0){
  const c={...defaults,after:18,salvo:1.25,tow:false,slab:2.75,slabX:0,slabY:13,slabMass:920,side:1,...options};
  c.heroX=-(c.hitRange??8)*c.side;c.heroY=c.fireY??15.4;
  const w=create(seed,c),h=w.hero,b=w.slab,R=rng(seed*319+1);
  const mind=make(c),frames=[],orders=[],warm=Math.round(c.warm/DT);
  if(c.fixed)b.loose=false;
  h.yaw=headingOf(c.aimStart?c.side:-c.side,0);
  if(c.place){
    h.x=0;h.y=-50;h.cloaked=true;b.loose=false;
  }
  let current={head:h.yaw,thrust:0,strafe:0,fire:false};
  const row={seed,side:c.side,hit:0,hot:0,ownHit:0,contact:0};
  function note(prefix){
    const crew=live(w),B=blockers(w);
    const avg=fn=>crew.reduce((a,s)=>a+fn(s),0)/crew.length;
    row[prefix+'_x']=c.side*b.x;row[prefix+'_y']=b.y;
    row[prefix+'_mean']=avg(s=>c.side*s.x);
    row[prefix+'_left']=avg(s=>+(c.side*s.x<0));
    row[prefix+'_cap']=c.side*w.captain.x;
    row[prefix+'_over']=avg(s=>+(Math.abs(s.x-b.x)<b.d.radius));
    row[prefix+'_shadow']=w.hatches.reduce((a,z)=>a+1-light(w,{...z,d:{radius:.43}},B),0)/w.hatches.length;
  }
  for(let k=-warm;k<=Math.round(c.after/DT);k++){
    const t=k*DT;
    h.cloaked=k<0||c.place;
    if(k===0)note('prior');
    if(!c.place&&k>=0&&k%Math.round(c.input/DT)===0){
      const a=t<c.salvo?lead(h,b,h.gun.speed):{x:h.x-10*c.side,y:h.y+8};
      const head=headingOf(a.x-h.x,a.y-h.y)+R.gauss()*c.error*Math.PI/180;
      drive(h,clamp(c.heroX-h.x,-10,10),clamp(c.heroY-h.y,-10,10));
      orders.push({at:k+Math.round(c.delay/DT),head,fire:t<c.salvo&&Math.abs(wrap(h.yaw-head))<.25,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe)});
    }
    if(orders.length&&orders[0].at<=k)current=orders.shift();
    h.cmd.yaw=aimYaw(h,current.head);h.cmd.thrust=current.thrust;h.cmd.strafe=current.strafe;h.cmd.fire=current.fire;
    if(save&&k%save===0)frames.push(sample(w,t,c));
    const pre=prepare(w,c,(w,C)=>mind.act(w,C));
    if(c.drop!==undefined&&Math.abs(t-c.drop)<.005)hurt(w,w.captain,1e4,h);
    step(w);finish(w,pre,c);
    for(let i=pre.events;i<w.events.length;i++){
      const e=w.events[i];if(e.e==='hit'&&e.id===b.id&&e.by===0&&e.dmg===h.gun.dmg)row.hit++;
    }
    if(k===150)note('early');
    if(k===350)note('mid');
    if(k===650)note('late');
    if(t>=0&&live(w).some(s=>s.mark?.body===b))row.contact+=DT;
  }
  note('end');
  return save?{seed,c,row,frames}:row;
}

