import {DT,dist,clamp,clearLine} from '../../petri/core.mjs';
import {job} from './job.mjs';
import {open} from './writers.mjs';
import fs from 'node:fs';

function cuts(s,h,q){
  const x=h.x-s.x,y=h.y-s.y,L=x*x+y*y;
  const t=clamp(((q.x-s.x)*x+(q.y-s.y)*y)/(L||1),0,1);
  return Math.hypot(q.x-s.x-t*x,q.y-s.y-t*y)<q.d.radius;
}
function report(seed,c,stride=0){
  const z={sideTime:0,total:0,possible:0,blocked:0,allBlocked:0,shotsStopped:0,before:0,beyond:0,gunfire:0,helped:0};
  let counted=0;
  function hits(w,g){
    while(g.hits.length>counted){counted++;z[w.hero.y<g.y?'beyond':'before']++;}
  }
  function watch(A,g){
    const {w,B}=A,h=w.hero;
    hits(w,g);
    if(!g.body.alive)return;
    z.total+=DT;
    if(h.y<g.y)z.sideTime+=DT;
    const could=B.filter(s=>s.alive&&dist(s,h)<70&&clearLine(w,s,h)&&(!w.prize.alive||!cuts(s,h,w.prize)));
    const hidden=could.filter(s=>cuts(s,h,g.body));
    z.possible+=could.length*DT;
    z.blocked+=hidden.length*DT;
    if(could.length&&hidden.length===could.length)z.allBlocked+=DT;
    if(h.cmd.fire){
      z.gunfire+=DT;
      if(could.length&&hidden.length===could.length)z.helped+=DT;
    }
  }
  function finish(A,g){hits(A.w,g);z.shotsStopped=g.friendly;}
  const r=job(seed,{...c,pylon:true,cap:90,watch,finish},stride);
  return stride?{row:{...r.row,...z},frames:r.frames}:{...r,...z};
}

const original=JSON.parse(fs.readFileSync('pylon.json'));
const [title,...rows]=fs.readFileSync('pylon.csv','utf8').trim().split(/\r?\n/);
const fields=title.split(',');
const check=new Map(rows.map(line=>{const x=line.split(',');return [x[0]+','+x[1],x];}));
const [name='pillarControls',n='48']=process.argv.slice(2),base=original.base,count=+n;
const arms={},clips={};
for(const hands of ['typical','best10'])for(const mode of ['around','straight','stare']){
  const main=original.arms[hands+'_'+mode];
  for(const [tag,d]of Object.entries({actual:{},alone:{noB:true},silent:{mute:true},noWreck:{noWreck:true}})){
    arms[hands+'_'+mode+'_'+tag]={...main,...d};
  }
}
const file=open(name,base,count,arms,{pylon:true,cap:90});
for(let i=0;i<count;i++){
  for(const [variant,c]of Object.entries(arms)){
    const keep=i===0&&variant.startsWith('typical_')&&variant.endsWith('_actual');
    const res=report(base+i,c,keep?4:0),q=keep?res.row:res;
    if(keep)clips[variant]=res;
    const key=variant.replace(/_actual$/,'');
    if(key!==variant){
      const old=check.get(key+','+(base+i));
      fields.forEach((k,j)=>{if(j&&old[j]&&!(Math.abs(+old[j]-q[k])<.00000052))throw Error('Different replay '+k+' '+key);});
    }
    file.append({variant,...q});
  }
  if(i%8===7)console.log(base+i);
}
file.close();
fs.writeFileSync(name+'-frames.json',JSON.stringify(clips,(k,v)=>typeof v==='number'?+v.toFixed(4):v));
