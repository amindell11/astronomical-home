import fs from 'node:fs';
import {step,DT,dist,rng,aimYaw,headingOf,dash,nose,clamp} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {light} from '../r4/rays.mjs';
import shared from '../r4/shared.mjs';
import charged from './chargedShared.mjs';
import {sector,plan,settle,capture,press} from './sector.mjs';

export function wall(seed,options={}){
  const c={count:4,hp:1000000,delay:.3,error:5,from:25,deck:6,peg:4,pace:19,...options};
  c.py=c.peg-(c.outside?25:0);
  const A=sector(seed,{...c,player:false,mode:c.noS?'bastion':'both'});
  const w=A.w,p=w.prize,rand=rng(seed*1559+11);
  const marks=Array.from({length:10},(_,j)=>({x:(2*(j+.5)/10-1)*c.deck,y:0}));
  A.brains[0]=(c.charge?charged:shared)({hatches:marks,brain:c.off?'off':'shade',pieces:c.pieces});
  A.pile.y=c.py;
  p.ward=!!c.distress;
  const reverse=rand()<.5?1:-1;
  for(const [i,b] of A.B.entries()){
    b.x=reverse*([-6.45,-3.22,3.22,6.45][i]+.12*(rand()-.5));b.y=c.peg+(rand()-.5)*.9;
    b.yaw=(rand()-.5)*.4;
  }
  for(const [i,s] of A.S.entries()){
    const a=(i-1.5)*.34+(rand()-.5)*.07,r=14+rand()*4;
    s.x=r*Math.cos(a);s.y=c.py+r*Math.sin(a);s.yaw=headingOf(-s.x,c.py-s.y);
  }
  A.wallConfig=c;A.deck=marks;
  if(c.player){
    A.c.player=true;
    const h=w.hero;
    h.alive=true;h.cloaked=false;h.x=c.x??0;h.y=c.from;h.yaw=headingOf(-h.x,-h.y);
  }
  return A;
}

function helm(A){
  const h=A.w.hero,p=A.w.prize,c=A.wallConfig;
  const random=rng(A.w.seed*3701+103);
  const pending=[];
  let order={head:h.yaw,thrust:0,strafe:0},boosted=false;
  return ()=>{
    const w=A.w;
    if(w.tick%5===0){
      const t=w.tick*DT;
      const shoot=w.tick===0||w.tick===Math.round((c.second??.7)/DT);
      const a=random.gauss()*c.error*Math.PI/180;
      const target=shoot&&c.action!=='burn'?(w.tick?{x:(c.side??1)*24,y:c.peg}:p):{x:0,y:-25};
      const dx=target.x-h.x,dy=target.y-h.y;
      const cursor={x:h.x+dx*Math.cos(a)-dy*Math.sin(a),y:h.y+dx*Math.sin(a)+dy*Math.cos(a)};
      const head=headingOf(dx,dy)+a;
      const u=t<(c.wait??0)?0:c.pace;
      drive(h,clamp(-1.8*h.x,-16,16),-u);
      pending.push({at:w.tick+Math.round(c.delay/DT),head,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe),
        cursor:shoot&&c.action==='throw'?cursor:null,boost:c.boost&&t>=(c.dashAt??1.1)});
    }
    if(pending.length&&pending[0].at<=w.tick){
      order=pending.shift();
      if(order.cursor)press(w,order.cursor);
      if(order.boost&&!boosted){const n=nose(h);dash(w,h,n.x,n.y);boosted=true;}
    }
    h.cmd={thrust:order.thrust,strafe:order.strafe,yaw:aimYaw(h,order.head),fire:false};
  };
}
const mid={x:0,y:0,d:{radius:1.6}};
function clearance(o){
  const dy=o.y-clamp(o.y,0,9);
  return Math.hypot(o.x,dy)-o.d.radius-1.2;
}
export function assay(seed,options={},stride=0){
  const A=wall(seed,options),w=A.w,p=w.prize,c=A.wallConfig,h=w.hero,act=helm(A);
  const z={seed,moved:null,firstClear:null,firstFill:null,aperture:0,firstDraw:null,lit:0,block:0,rock:0,
    part0:0,afterOpen:0,afterCover:0,afterLit:0,afterTime:0,approach:0,firstMate:null,crewTravel:0,shove:0,seen:0,center:0,peak:0,
    pilot:0,pilotTime:null,grab:0,toss:0,otherGrab:0,bumped:0,near:1e4,dead:0,damage:0,
    through:0,tThrough:null,straight:0,firstAir:null,firstPostFill:null,unplug:0,freed:0,until:0,throughAt:0,
    passed:0,clean:0,deck:0,crossX:null,crossTime:null,whenOpen:0,hitCost:0,deckCost:0,atDeck:null,clipped:0,delayFill:null,
    interior:0,closedAgain:0,crewOn:0,bodyOn:0};
  const start={x:p.x,y:p.y},startB=A.B.map(b=>({x:b.x,y:b.y}));
  const frames=[];
  const low=()=>A.B.filter(s=>s.alive);
  z.part0=light(w,mid,low())-light(w,mid,[...low(),p]);
  if(c.gone){p.alive=false;z.moved=0;}
  let total=0;
  for(let k=0;k<1000;k++){
    const t=k*DT;
    if(stride&&k%stride===0)frames.push(capture(A));
    if(c.player&&h.alive)act();
    const hx=h.x,hy=h.y,old=A.B.map(o=>({x:o.x,y:o.y}));
    plan(A);
    if(c.mute)for(const s of A.both)s.cmd.fire=false;
    step(w);settle(A);
    const C=low(),all=A.both.filter(s=>s.alive),bodies=p.alive?[...all,p]:all;
    if(z.moved===null&&dist(p,start)>.5)z.moved=w.t;
    if(z.firstDraw===null&&w.tethers.some(t=>t.b===p&&t.pull>0))z.firstDraw=w.t;
    const elapsed=w.t-(z.moved??0),M=C.filter(q=>Math.abs(q.x)<q.d.radius&&q.y>0&&q.y<12);
    const gap=bodies.every(s=>clearance(s)>0);
    if(z.moved!==null&&elapsed<=10+1e-6){
      if(z.firstAir===null&&clearance(p)>0)z.firstAir=w.t;
      if(z.firstAir!==null){
        if(z.firstPostFill===null&&M.length)z.firstPostFill=w.t;
        if(gap)z.freed+=DT;
        if(clearance(p)>0)z.unplug+=DT;
        z.until+=DT;
      }
    }
    if(gap&&z.firstClear===null)z.firstClear=w.t;
    if(M.length&&z.firstFill===null){z.firstFill=w.t;z.firstMate=M[0].id;}
    if(z.moved!==null&&elapsed<=10+1e-6){
      z.crewOn+=+(M.length>0)*DT;
      z.bodyOn+=+(p.alive&&clearance(p)<=0)*DT;
      z.afterOpen+=+gap*DT;z.afterCover+=+(M.length>0)*DT;z.afterLit+=light(w,mid,bodies)*DT;z.afterTime+=DT;
    }
    if(w.t<=10+1e-6){
      if(gap)z.aperture+=DT;
      if(M.length)z.block+=DT;
      z.lit+=light(w,mid,bodies)*DT;
      if(p.alive)z.rock+=(light(w,mid,all)-light(w,mid,bodies))*DT;
      for(let j=0;j<A.B.length;j++){
        const o=A.B[j];
        if(o.alive){
          z.crewTravel+=dist(o,old[j])/A.B.length;
          z.peak=Math.max(z.peak,dist(o,startB[j]));
        }
      }
      if(C.some(s=>s.mark?.body===p))z.shove+=DT;
      if(C.some(s=>s.mark&&!s.mark.body&&Math.abs(s.mark.x)<s.d.radius&&s.mark.y>0&&s.mark.y<12))z.approach+=DT;
      total+=DT;
    }
    if(c.player&&w.t<=10+1e-6){
      z.near=Math.min(z.near,Math.hypot(h.x,h.y));
      if(bodies.some(s=>dist(h,s)<h.d.radius+s.d.radius+.03))z.bumped=1;
      if(z.crossX===null&&hy>=c.peg&&h.y<c.peg){
        const u=(hy-c.peg)/(hy-h.y);
        z.crossX=hx+u*(h.x-hx);z.crossTime=t+u*DT;
        z.passed=+(h.alive&&Math.abs(z.crossX)<p.d.radius+h.d.radius);
        z.clipped=z.bumped;z.clean=+(z.passed&&!z.bumped);z.whenOpen=+(z.passed&&gap);
        z.hitCost=h.taken;
      }
      if(z.atDeck===null&&hy>=0&&h.y<0){
        const u=hy/(hy-h.y);
        z.atDeck=t+u*DT;z.deckCost=h.taken;
        z.deck=+(z.passed&&h.alive&&Math.abs(hx+u*(h.x-hx))<p.d.radius+h.d.radius);
      }
      if(h.alive&&h.y<.05&&Math.abs(h.x)<p.d.radius+h.d.radius&&z.tThrough===null){
        z.through=1;z.tThrough=w.t;z.throughAt=+gap;
      }
      if(h.alive&&h.y<.05)z.straight=1;
      if(h.alive&&Math.hypot(h.x,h.y)<=h.d.radius&&z.pilotTime===null){z.pilotTime=w.t;z.pilot=1;}
      if(bodies.some(s=>dist(h,s)<=h.d.radius+s.d.radius+.02))z.bumped=1;
    }
    if(k===499){z.cover10=1-light(w,mid,bodies);z.center=+!!M.length;z.fallen=A.losses.length;z.dead=+!!(c.player&&!h.alive);z.damage=h.taken;}
    if(w.t>=10+(z.moved??0)-1e-6)break;
  }
  if(z.firstAir!==null&&z.firstPostFill!==null)z.delayFill=z.firstPostFill-z.firstAir;
  z.closedAgain=+(z.firstPostFill!==null);
  z.seen=total;z.grab=+(w.trawl.id===p.id);z.toss=+(z.grab&&w.trawl.reason==='throw');z.otherGrab=+(w.trawl.id!=null&&!z.grab);
  z.held=+(z.pilot&&!z.dead);
  z.x=p.x;z.y=p.y;
  return stride?{seed,c,row:z,frames,marks:A.deck}:z;
}

if(process.argv[1]?.endsWith('wall.mjs')){
  const [name,start,n,raw,extra='{}']=process.argv.slice(2);
  const plan=JSON.parse(raw),common=JSON.parse(extra),base=+start,count=+n;
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,plan,common},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');let header;
  for(const [variant,c] of Object.entries(plan)){
    const a=[];
    for(let i=0;i<count;i++){
      const r={variant,...assay(base+i,{...common,...c})},keys=Object.keys(r).join(',');
      if(!header){fs.writeSync(file,keys+'\n');header=keys;}
      if(keys!==header)throw Error('Fields');
      fs.writeSync(file,Object.values(r).map(q=>typeof q==='number'?+q.toFixed(6):q??'').join(',')+'\n');a.push(r);
    }
    const avg=k=>+(a.reduce((s,v)=>s+(v[k]??0),0)/count).toFixed(2);
    console.log(variant,'open',avg('aperture'),'mate',avg('block'),'light',avg('lit'),'through',avg('pilot'),'throw',avg('toss'),'dead',avg('dead'));
  }
  fs.closeSync(file);
}

