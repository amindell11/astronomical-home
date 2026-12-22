import fs from 'node:fs';
import {GUNS,DT} from '../../petri/core.mjs';
import {point} from './point.mjs';
import {open} from './writers.mjs';

const gun=GUNS.Lasers;
const rock=[-1,2,-15,9,0,5];
function entry(x,y,vx,vy,q){
  const dx=x-q[2],dy=y-q[3],b=dx*vx+dy*vy,c=dx*dx+dy*dy-q[5]*q[5],a=vx*vx+vy*vy;
  if(c<=0)return 0;
  if(b>=0||b*b<=a*c)return Infinity;
  const t=c/(-b+Math.sqrt(b*b-a*c));
  return t<=1?t:Infinity;
}
function path(F,i,side){
  const [,,x,y,a,r,vx,vy]=F[i].s[0],tx=side*5.4;
  const hatch=[-2,-1,tx,0,0,1.2],end=entry(x,y,tx-x,-y,hatch);
  const clear=!F[i].s.slice(1).concat([rock]).some(o=>entry(x,y,tx-x,-y,o)<end);
  const dx=-Math.sin(a),dy=Math.cos(a);
  let bx=x+dx*r,by=y+dy*r;
  const sx=DT*(vx+gun.speed*dx),sy=DT*(vy+gun.speed*dy);
  let arrival=Infinity;
  for(let j=i;j<F.length&&(j-i+1)*DT<gun.range/gun.speed;j++){
    const at=entry(bx,by,sx,sy,hatch);
    if(at<Infinity){arrival=j;break;}
    bx+=sx;by+=sy;
  }
  if(arrival===Infinity)return {clear,aligned:false,passes:false};
  bx=x+dx*r;by=y+dy*r;
  for(let j=i;j<=arrival;j++){
    const stop=j===arrival?entry(bx,by,sx,sy,hatch):1;
    if(F[j].s.slice(1).concat([rock]).some(q=>entry(bx,by,sx,sy,q)<=stop))
      return {clear,aligned:true,passes:false};
    bx+=sx;by+=sy;
  }
  return {clear,aligned:true,passes:true};
}
function check(source,key,seed,z){
  const r=source.get(key+','+seed);
  for(const [k,v]of Object.entries(z)){
    if(r[k]===''&&v==null)continue;
    if(!(Math.abs(+r[k]-v)<.00000052))throw Error([key,seed,k,r[k],v].join(' '));
  }
}
function evaluate(clip,seed){
  const z={seed,aim:0,open:0,free:0,half:0,whole:0,round:0,aligned:0,through:0,openingShot:0,clearBack:0,loss:0,
    hadLine:0,shadedHit:0,firstAim:null,firstShot:null,firstBare:null,either:0,passedBoth:0,everAligned:0,anyBlock:0};
  const F=clip.frames;
  let consecutive=0,steady=0,previous=0;
  const holes=new Set(),shots=new Set();
  for(let i=0;i<F.length;i++){
    const f=F[i],dir=f.who;
    if(!dir){consecutive=0;steady=0;previous=0;continue;}
    if(previous!==dir){consecutive=0;steady=0;}
    previous=dir;
    const a=dir<0?0:8;
    const off=f.cover[a]<=.5&&f.cover[a+1]<=.5;
    const info=path(F,i,dir);
    f.pass=info.passes;f.bare=off;f.clear=info.clear;f.aligned=info.aligned;
    z.firstAim??=f.t;z.aim+=DT;
    if(off){z.open+=DT;z.firstBare??=f.t;}
    if(info.clear){z.hadLine=1;z.free+=DT;}
    if(info.aligned){z.aligned+=DT;z.everAligned=1;}
    if(info.passes){
      z.through+=DT;z.round=1;z.firstShot??=f.t;
      if(!off)z.shadedHit=1;
    }
    if(off&&info.aligned&&!info.passes)z.loss+=DT;
    if(off&&info.passes)z.openingShot+=DT;
    if(off&&!info.clear)z.anyBlock=1;
    consecutive=off?consecutive+1:0;
    steady=off&&info.clear?steady+1:0;
    if(steady>=25)z.half=1;
    if(consecutive>=25){
      holes.add(dir);
      if(F.slice(i-24,i+1).some(f=>f.pass))shots.add(dir);
    }
  }
  z.either=+(holes.size>0);z.whole=+(holes.size===2);
  z.passedBoth=+(shots.size===2);
  if(z.either!==clip.row.openOne||z.whole!==clip.row.openBoth)throw Error('Gap definition mismatch');
  for(const ep of clip.events){
    if(!ep.clear)continue;
    const a=Math.round(ep.start/DT),b=Math.round(ep.back/DT);
    if(F.slice(a,b).some(f=>f.bare&&f.pass&&f.who===ep.end))z.clearBack=1;
  }
  z.cleanHole=+(shots.size>0);
  return z;
}

const [name='beam',which='pointer',subset='usual,priced,backwards,wrongCost,fullLook,mirrorPrice,cleanPrice,longUsual,longPrice,longWrong']=process.argv.slice(2);
const {base,count,arms,config}=JSON.parse(fs.readFileSync(which+'.json'));
const [header,...rows]=fs.readFileSync(which+'.csv','utf8').trim().split(/\r?\n/),keys=header.split(',');
const stored=new Map(rows.map(r=>{const x=r.split(',');return [x[0]+','+x[1],Object.fromEntries(keys.map((k,i)=>[k,x[i]]))]}));
const modes=subset.split(','),file=open(name,base,count,modes,{which});
const saved={};
for(let i=0;i<count;i++){
  const seed=base+i;
  for(const variant of modes){
    const clip=point(seed,{...config,...arms[variant]},1);
    check(stored,variant,seed,clip.row);
    const z=evaluate(clip,seed);
    file.append({variant,...z});
    if([445501,445512,445527].includes(seed)&&['usual','priced','backwards','longUsual','longPrice','longWrong'].includes(variant)){
      const {row,events}=clip;
      const frames=clip.frames.filter((_,k)=>k%3===0).map(f=>({t:f.t,s:f.s.map(v=>v.slice(0,6)),cover:f.cover,who:f.who,clear:f.clear,pass:f.pass,bare:f.bare,shot:f.shot}));
      (saved[seed]??={})[variant]={frames,events,row,summary:z};
    }
  }
  if(i%8===7)console.log(seed);
}
file.close();
fs.writeFileSync(name+'-frames.json',JSON.stringify(saved,(k,v)=>typeof v==='number'?+v.toFixed(4):v),{flag:'wx'});
