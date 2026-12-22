import fs from 'node:fs';
import {wall} from './wall.mjs';
import {plan,settle,capture} from './sector.mjs';
import {DT,step,clamp,dist} from '../../petri/core.mjs';
import {light} from '../r4/rays.mjs';

const datum={x:0,y:0,d:{radius:1.6}};
const remote=s=>Math.hypot(s.x-clamp(s.x,-6,6),s.y);
function pose(s){return [s.x,s.y,s.vx,s.vy,s.yaw,s.yawRate,s.alive,s.cmd.fire];}
function read(s,q){[s.x,s.y,s.vx,s.vy,s.yaw,s.yawRate,s.alive,s.cmd.fire]=q;}
function record(A){return {p:pose(A.w.prize),ships:A.S.map(pose),loose:A.w.prize.loose};}
function observe(A,tape,k,mode){
  const w=A.w,q=tape[k],p=w.prize;
  read(p,q.p);
  A.S.forEach((s,i)=>read(s,q.ships[i]));
  if(mode==='ships'||mode==='blank')p.alive=false;
  if(mode!=='ships'&&mode!=='all')for(const s of A.S)s.alive=false;
  if(mode==='offset')p.y-=25;
  w.tethers=(mode==='fixed'||mode!=='free'&&!q.loose)?[{a:A.S[0],b:p}]:[];
  A.brains[1]=empty;
  plan(A);
  w.tethers=[];
  for(const s of A.B)s.cmd.fire=false;
}
const empty={act(){}};
function advanceGhost(A){
  const w=A.w,live=w.prize.alive,actors=A.S.map(s=>s.alive);
  w.prize.alive=false;for(const s of A.S)s.alive=false;
  step(w);
  w.prize.alive=live;A.S.forEach((s,i)=>s.alive=actors[i]);
}
export function follow(seed,options={},tape=null,mode='real',stride=0){
  const {quiet=true,seconds=60,...other}=options;
  const A=wall(seed,{...other,quiet}),w=A.w,p=w.prize;
  const frames=[],records=[];
  const row={seed,depart:null,back:null,absent:0,firstRun:null,away10:0,away30:0,away60:0,
    distant10:0,behind10:0,work10:0,loose10:0,forward10:0,heading10:0,farGoal:0,plan10:0,
    at10:0,at20:0,at30:0,at60:0,atEnd:0,lateShade:0,lateNear:0,earlyShade:0,
    leaves:0,pressLeaving:0,markAvailable:0,postPress:0,postTravel:0,
    visiblePress:0,homeMarks:0,drift:0,firstAim:null,firstContact:null,dead:0};
  const gone=new Set();
  let absent=0,back=0,lateCount=0;
  for(let k=0;k<Math.round(seconds/DT);k++){
    const t=w.t;
    if(mode==='real'){
      plan(A);records.push(record(A));
    }else observe(A,tape,k,mode);
    if(stride&&k%stride===0)frames.push(capture(A));
    const actors=A.B.filter(s=>s.alive),near=actors.filter(s=>remote(s)<=8),far=actors.filter(s=>remote(s)>10);
    const cover=1-light(w,datum,[...actors,...A.S.filter(s=>s.alive),...(p.alive?[p]:[])]);
    if(t<10-1e-7){
      row.earlyShade+=cover*DT;row.distant10+=far.length*DT;
      row.loose10+=+(p.loose&&p.alive)*DT;
      if(actors.some(s=>s.mark?.body===p))row.plan10+=DT;
      for(const s of actors){
        if(s.mark?.body===p){
          row.visiblePress+=DT;
          if(Math.abs(s.mark.x)<=6&&s.mark.y>0&&s.mark.y<=26)row.homeMarks+=DT;
        }
      }
    }
    for(const s of far){
      const assigned=s.mark?.body===p;
      if(!gone.has(s.id)){
        gone.add(s.id);row.leaves++;
        if(assigned)row.pressLeaving++;
        if(s.mark)row.markAvailable++;
      }
      if(assigned)row.postPress+=DT;
      if(!s.mark)row.drift+=DT;
      row.postTravel+=DT;
    }
    if(far.length>=2){
      if(row.depart===null&&absent===0)row.firstRun=t;
      absent+=DT;row.absent+=DT;
      if(row.depart===null&&absent>=.5-1e-7)row.depart=row.firstRun;
    }else absent=0;
    if(row.depart!==null&&row.back===null){
      back=near.length>=3?back+DT:0;
      if(back>=1-1e-7)row.back=t+DT-1;
    }
    if(t>=seconds-10-1e-7){row.lateShade+=cover;row.lateNear+=near.length;lateCount++;}
    if(actors.some(s=>s.mark?.body===p)&&row.firstAim===null)row.firstAim=t;
    if(p.alive&&actors.some(s=>dist(s,p)<s.d.radius+p.d.radius+.03)&&row.firstContact===null)row.firstContact=t;
    for(const q of [10,20,30,60])if(k===50*q-1){row['at'+q]=near.length;row['away'+q]=far.length;}
    if(mode==='real'){step(w);settle(A);}else advanceGhost(A);
  }
  row.atEnd=A.B.filter(s=>s.alive&&remote(s)<=8).length;
  row.lateShade/=lateCount;row.lateNear/=lateCount;row.dead=A.B.filter(s=>!s.alive).length;
  row.duration=row.back!==null?row.back-row.depart:null;
  return {row,frames,records};
}
if(process.argv[1]?.endsWith('diagnose.mjs')){
  const [name,start,n,raw='{}']=process.argv.slice(2);
  const base=+start,count=+n,c=JSON.parse(raw);
  const modes=c.modes??['all','hull','free','fixed','ships','offset','blank'];
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,options:c,modes},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');let head;
  for(let i=0;i<count;i++){
    const seed=base+i,r=follow(seed,c);
    for(const variant of ['real',...modes]){
      const v=variant==='real'?r:follow(seed,c,r.records,variant);
      const z={variant,...v.row},keys=Object.keys(z).join(',');
      if(!head){fs.writeSync(file,keys+'\n');head=keys;}
      if(head!==keys)throw Error('Row fields');
      fs.writeSync(file,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');
    }
  }
  fs.closeSync(file);console.log(name,count,'matched scenes',modes.length,'interventions');
}

