import fs from 'node:fs';
import {DT,aimYaw,dist,headingOf,step,rng,clamp,makeShip} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {wall} from './wall.mjs';
import {plan,settle,press,capture} from './sector.mjs';
import {light} from '../r4/rays.mjs';

const deck={x:0,y:0,d:{radius:1.6}};
export function rig(seed,c){
  const A=wall(seed,{...c,player:true,from:c.from??18,noS:!c.shoal});
  const w=A.w,b=w.prize;
  if(c.lateral)b.x=c.lateral;
  if(c.twins){
    const extra=makeShip(w,w.ships.length,2,'salvage','BulwarkRival','LightLasers',c.lateral?0:25,c.peg??4,0);
    extra.d=b.d;extra.hull=b.hull;extra.shield=0;extra.fixture=true;extra.loose=true;
    w.ships.push(extra);A.twin=extra;
  }
  return A;
}
export function controls(A,c){
  const {w}=A,h=w.hero,p=w.prize,lag=c.clean?0:Math.round((c.latency??.3)/DT),random=rng(w.seed*3967+317),orders=[];
  let cmd={head:h.yaw,thrust:0,strafe:0};
  return (k,leaving)=>{
    const t=k*DT;
    if(k%5===0){
      const first=k===0,second=k===Math.round((c.pressAt??.7)*10)*5;
      const show=c.move!=='straight'&&(first||second);
      const wait=(c.move==='straight'?0:c.wait??1.1);
      const x=-h.x,y=(leaving?-55:0)-h.y,L=Math.hypot(x,y)||1;
      const noise=random.gauss()*(c.clean?0:c.error??5)*Math.PI/180;
      const dx=show?p.x+(first?0:(c.flip?-24:24))-h.x:x;
      const dy=show?p.y-h.y:y;
      const yaw=headingOf(dx,dy)+(!show&&c.reverse?Math.PI:0)+noise;
      const cursor=show&&c.move==='throw'?{x:h.x+dx*Math.cos(noise)-dy*Math.sin(noise),y:h.y+dx*Math.sin(noise)+dy*Math.cos(noise)}:null;
      const v=t<wait?0:Math.min(c.speed??19,1.1*L);
      drive(h,v*x/L,v*y/L);
      orders.push({due:k+lag,head:yaw,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe),cursor});
    }
    if(orders.length&&orders[0].due<=k){
      cmd=orders.shift();if(cmd.cursor)press(w,cmd.cursor);
    }
    const brush=!c.clean&&k%250<8;
    h.cmd={thrust:cmd.thrust,strafe:brush?(Math.floor(k/250)%2?1:-1):cmd.strafe,yaw:aimYaw(h,cmd.head),fire:false};
  };
}
const off=q=>Math.hypot(q.x-clamp(q.x,-6,6),q.y)>10;
export function raid(seed,options={},stride=0){
  const c={move:'throw',limit:26,...options};
  const A=rig(seed,c),w=A.w,h=w.hero,p=w.prize,act=controls(A,c);
  const row={seed,clean:+!!c.clean,out:0,died:0,seconds:0,firstTen:0,close:0,touch:0,done:null,
    time:0,damage:0,shots:0,hostile:0,hooked:0,threw:0,wrong:0,chase:0,went:0,offTime:0,
    maxOut:0,homePlan:0,depart:null,back:null,returnTime:null,shade:0,live:0,guardKills:0,
    firstMotion:null,shotAt:null,open:0,openWhile:0,firstHit:null};
  const frames=[];
  let streak=0,home=0;
  for(let k=0;k<Math.round(c.limit/DT)&&h.alive;k++){
    act(k,row.seconds>=8);
    if(stride&&k%stride===0)frames.push(capture(A));
    plan(A);

    step(w);settle(A);
    const team=A.B.filter(q=>q.alive),n=team.filter(off).length;
    for(const b of A.prior.flight)if(b.id>=A.prior.seq){
      if(b.by===h)row.shots++;else row.hostile++;
    }
    if(row.firstHit===null&&h.taken>0)row.firstHit=w.t;
    if(row.firstMotion===null&&Math.hypot(p.x-(c.lateral??0),p.y-4)>.5)row.firstMotion=w.t;
    if(w.t<=10.00001){
      row.maxOut=Math.max(n,row.maxOut);
      row.offTime+=n*DT;
      row.shade+=(1-light(w,deck,[p,...team,...(A.twin?[A.twin]:[])]))*DT;
      const marks=team.filter(q=>q.mark?.body===p);
      if(marks.length)row.chase+=DT;
      if(marks.some(s=>off(s)))row.went=1;
      row.homePlan+=marks.filter(o=>Math.abs(o.mark.x)<=6&&o.mark.y>0&&o.mark.y<26).length*DT;
      const clear=[...team,p,...(A.twin?[A.twin]:[])].every(q=>Math.hypot(q.x,q.y-clamp(q.y,0,9))>q.d.radius+h.d.radius);
      if(clear)row.open+=DT;
      if(clear&&dist(h,deck)<=7)row.openWhile+=DT;
    }
    if(row.depart===null){streak=n>=2?streak+DT:0;if(streak>.499)row.depart=w.t-.5;}
    if(row.depart!==null&&row.back===null){
      home=team.filter(s=>Math.hypot(s.x-clamp(s.x,-6,6),s.y)<=8).length>=3?home+DT:0;
      if(home>.999){row.back=w.t-1;row.returnTime=row.back-row.depart;}
    }
    const d=dist(h,deck);
    if(d<7&&row.seconds<8){
      row.seconds+=DT;
      if(w.t<=10.000001)row.firstTen+=DT;
      if(row.seconds>=8)row.done=w.t;
    }
    if(d<2.8)row.close+=DT;
    if(d<=h.d.radius)row.touch=1;
    if(h.alive&&row.seconds>=8&&h.y<=-35){row.out=1;break;}
  }
  row.time=w.t;row.damage=h.taken;row.died=+!h.alive;row.live=+h.alive;
  row.hooked=+(w.trawl.id===p.id);row.wrong=+(w.trawl.id!=null&&!row.hooked);
  row.threw=+(row.hooked&&w.trawl.reason==='throw');
  row.shotAt=w.trawl.release??null;
  row.guardKills=A.losses.filter(x=>x.side===1).length;
  if(row.shots)throw Error('Pilot fired a laser');
  return stride?{seed,c,row,frames,losses:A.losses,deck:A.deck}:row;
}

if(process.argv[1]?.endsWith('raid.mjs')){
  const [name,start,n,raw,extra='{}']=process.argv.slice(2);
  const plan=JSON.parse(raw),common=JSON.parse(extra),base=+start,count=+n;
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,plan,common},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');let head;
  for(const [variant,c] of Object.entries(plan)){
    const rows=[];
    for(let i=0;i<count;i++){
      const z={variant,...raid(base+i,{...common,...c})},keys=Object.keys(z).join(',');
      if(!head){fs.writeSync(file,keys+'\n');head=keys;}
      if(keys!==head)throw Error('Fields');
      fs.writeSync(file,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');rows.push(z);
    }
    const mean=k=>+(rows.reduce((u,z)=>u+z[k],0)/count).toFixed(3);
    console.log(variant,'out',mean('out'),'seconds',mean('seconds'),'dmg',mean('damage'),'throw',mean('threw'),'pursuit',mean('went'));
  }
  fs.closeSync(file);
}

