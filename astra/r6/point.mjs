import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {DT,rng,dist,headingOf,aimYaw,wrap} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {blocked,add} from '../r4/rays.mjs';
import {drive} from '../r3/aim.mjs';
import {wall} from '../r5/wall.mjs';
import {capture} from '../r5/sector.mjs';
import {wire} from './crews.mjs';
import {verify,costs,countDamage,physics} from './damage.mjs';
import {watch} from './episodes.mjs';
import {open} from './writers.mjs';

const arms={0:'p',1:'b'};
const line=p=>({x:p.x,y:0,nx:0,ny:1,L:26,slope:settings.cloud,skin:settings.skin});
const end=j=>j<=1?-1:j>=8?1:0;
export function scene(seed,c){
  const random=rng(seed*9973+425);
  const x=(random()-.5)*2.5,y=c.range+(random()-.5)*3;
  const A=wall(seed,{noS:true,player:true,from:y,x}),{w,B}=A,h=w.hero;
  physics(w,'game');
  if(c.friends)w.friends=c.friends;
  w.ships=w.ships.filter(s=>!A.S.includes(s));
  A.S=[h];A.crews=[{name:'bastion',team:B,brain:A.brains[0]}];A.hatches=A.deck;
  if(c.empty)w.prize.alive=false;
  const first=c.mirror?1:-1;
  h.yaw=c.away?0:headingOf(5.4*first-x,-y);
  const bearings=(_w,_s,contacts)=>c.wrong?contacts.map(p=>({...p,yaw:p.yaw+Math.PI})):contacts;
  const sky=wire(A,'all',{singleTest:true,reach:c.reach,rockSight:c.rockSight,lifetime:c.lifetime,reversePrice:c.reversePrice,reserve:c.reserve,bearings});
  const randomAim=rng(seed*3967+317),queue=[];
  let command={yaw:h.yaw,thrust:0,strafe:0,side:c.away?0:first};
  const act=k=>{
    if(k%5===0){
      const t=k*DT,side=c.away||t>=2*c.hold?0:t<c.hold||c.fixed?first:-first;
      const aim=side?headingOf(5.4*side-h.x,-h.y):0;
      const yaw=aim+(c.clean?0:randomAim.gauss()*5*Math.PI/180);
      drive(h,1.1*(x-h.x),1.1*(y-h.y));
      queue.push({due:k+(c.clean?0:15),yaw,side,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe)});
    }
    if(queue[0]?.due<=k)command=queue.shift();
    const brush=!c.clean&&k%250<8;
    h.cmd={thrust:command.thrust,strafe:brush?(Math.floor(k/250)%2?1:-1):command.strafe,yaw:aimYaw(h,command.yaw),fire:false};
    return command.side;
  };
  return {A,sky,act};
}
export function point(seed,options={},stride=0){
  const c={range:24,hold:2.5,seconds:14,...options};
  const {A,sky,act}=scene(seed,c),{w,B}=A,h=w.hero,eyes=watch();
  const z={seed,alive:0,alive5:0,aliveTurn:0,t:0,hpLost:0,orders:0,
    openLeft:0,openRight:0,openBoth:0,openFirst:0,openSecond:0,openOne:0,clearTime:0,emptyNow:0,
    aimLeft:0,aimRight:0,tracked:0,headAway:0,firstGap:null,backAt:null,
    endBack:0,early:0,bothBack:0,planned:0,wide:0,clearReturn:0,bothClear:0,firstReturnClear:0,secondReturnClear:0,
    duringFirst:0,duringSecond:0,duringBoth:0,clockOpen:0,clockOther:0,
    cover:0,extra:0,contacts:0,pShots:0,bShots:0,bLoss:0,points:0,
    ...costs(['b','p'])};
  const frames=[],lines=A.deck.map(line),trail=[],gaps=[],locks=[];
  let left=0,right=0,prior=0,streak=0,previous=-1;
  for(let k=0;k<Math.round(c.seconds/DT)&&h.alive;k++){
    const side=act(k);
    if(prior!==side)z.orders++;
    prior=side;
    sky.act();
    if(c.mute)for(const s of B)s.cmd.fire=false;
    eyes.watch(A,sky);
    const alive=B.filter(o=>o.alive);
    const cover=lines.map(l=>{
      const base=w.prize.alive?blocked(l,w.prize):0;
      let v=base;
      for(const s of alive)v=add(v,blocked(l,s),l);
      z.cover+=Math.min(.9,v)*DT/10;
      z.extra+=(Math.min(.9,v)-Math.min(.9,base))*DT/10;
      return v;
    });
    const lx=Math.abs(wrap(headingOf(-5.4-h.x,-h.y)-h.yaw));
    const rx=Math.abs(wrap(headingOf(5.4-h.x,-h.y)-h.yaw));
    const who=Math.min(lx,rx)<=settings.focus?(lx<rx?-1:1):0;
    z.aimLeft+=+(who===-1)*DT;z.aimRight+=+(who===1)*DT;
    z.headAway+=+(Math.min(lx,rx)>Math.PI/2)*DT;
    const offL=cover[0]<=.5&&cover[1]<=.5,offR=cover[8]<=.5&&cover[9]<=.5;
    const phase=w.t<c.hold+(c.clean?0:.3)-1e-8?0:w.t<2*c.hold+(c.clean?0:.3)-1e-8?1:2;
    if(phase!==previous){streak=0;previous=phase;}
    if(phase!==2){
      const chooseLeft=c.mirror?phase===1:phase===0;
      const main=chooseLeft?offL:offR,other=chooseLeft?offR:offL;
      if(main)z.clockOpen+=DT;
      if(other)z.clockOther+=DT;
      streak=main?streak+1:0;
      if(streak>=25)z[phase?'duringSecond':'duringFirst']=1;
    }
    left=offL&&who===-1?left+1:0;right=offR&&who===1?right+1:0;
    if(left>=25)z.openLeft=1;
    if(right>=25)z.openRight=1;
    if(z.firstGap===null&&(left>=25||right>=25))z.firstGap=w.t+.02-.5;
    if(left+right>0)z.clearTime+=DT;
    z.emptyNow+=+(offL||offR)*DT;
    z.tracked+=+(who!==0&&alive.some(s=>s.gunSources?.includes(h.id)))*DT;
    if(alive.some(s=>dist(s,h)<s.d.radius+h.d.radius+.025))z.contacts++;
    if(stride&&k%stride===0)frames.push({...capture(A),cover,who});
    trail.push(B.map(s=>({x:s.x,y:s.y})));gaps.push([offL,offR]);locks.push(who);
    const e0=w.events.length,seq=w.shotId,bullets=w.shots;
    sky.step();
    for(const bullet of bullets)if(bullet.id>=seq)z[bullet.by===h?'pShots':'bShots']++;
    for(let j=e0;j<w.events.length;j++)countDamage(w,j,z,arms);
    if(w.tick===250)z.alive5=+h.alive;
    if(w.tick===Math.round((2*c.hold+1.5)/DT))z.aliveTurn=+h.alive;
  }
  z.openBoth=z.openLeft*z.openRight;
  z.openFirst=c.mirror?z.openRight:z.openLeft;
  z.openSecond=c.mirror?z.openLeft:z.openRight;
  z.openOne=+!!(z.openLeft||z.openRight);
  z.duringBoth=z.duringFirst*z.duringSecond;
  const returned=new Set(),whole=new Set();
  for(const ep of eyes.returns){
    const side=end(ep.hatch),i=B.findIndex(s=>s.id===ep.id);
    const a=Math.round(ep.start/DT),b=Math.round(ep.back/DT);
    ep.end=side;
    if(!side||!ep.turned||locks[a]!==side)continue;
    const path=trail.slice(a,b+1).map(q=>q[i]);
    ep.travel=Math.max(...path.map(q=>dist(q,path[0])));
    let empty=0;
    ep.clear=false;
    for(let k=a;k<b;k++){
      empty=gaps[k][+(side>0)]&&locks[k]===side?empty+1:0;
      if(empty>=25)ep.clear=true;
    }
    returned.add(side);z.endBack=1;z.points++;
    if(ep.back+.5<=5+1e-8)z.early=1;
    if(ep.both)z.planned=1;
    if(ep.travel>=2*B[i].d.radius)z.wide=1;
    if(ep.clear){z.clearReturn=1;whole.add(side);}
    if(z.backAt===null||ep.back<z.backAt)z.backAt=ep.back;
  }
  z.bothBack=+(returned.size===2);
  z.bothClear=+(whole.size===2);
  z.firstReturnClear=+whole.has(c.mirror?1:-1);
  z.secondReturnClear=+whole.has(c.mirror?-1:1);
  z.t=w.t;z.alive=+h.alive;z.hpLost=h.taken;z.bLoss=B.filter(s=>!s.alive).length;
  verify(z,'b',z.bLoss);verify(z,'p',+!h.alive);
  if(z.pShots)throw Error('Aiming trial fired a shot');
  const row={...z,...eyes.row};
  return stride?{row,events:eyes.returns,frames,deck:A.deck}:row;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name,b,n,raw,extra='{}']=process.argv.slice(2),base=+b,count=+n,opts=JSON.parse(extra),spec=JSON.parse(raw);
  const file=open(name,base,count,spec,opts);
  for(let i=0;i<count;i++){
    for(const [variant,c]of Object.entries(spec))file.append({variant,...point(base+i,{...opts,...c})});
    console.log(base+i);
  }
  file.close();
}
