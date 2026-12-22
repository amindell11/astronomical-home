import {DT,step,hurt,rng} from '../../petri/core.mjs';
import {defaults,create,live,prepare,finish} from './yard.mjs';
import {make} from './shield.mjs';
import {bottleneck} from '../bridge.mjs';
import {sample} from './run.mjs';

export function cuts(seed,options={},save=0){
  const c={...defaults,after:22,tow:false,scatter:0,heroX:0,heroY:50,density:.001,mute:true,...options};
  const w=create(seed,c),brain=make(c),h=w.hero,R=rng(seed*61);
  for(const key of w.cells.keys())w.cells.set(key,[]);
  const posts=[25,20,15].map((width,i)=>[-1,1].map(s=>({x:s*(width/2+3.2),y:36-i*14,r:3.2})));
  w.piers=posts.flat();
  for(const p of w.piers)w.cells.get(Math.floor(p.x/14)+','+Math.floor(p.y/14)).push(p);
  const initial=live(w);
  initial.forEach((s,i)=>{s.x=4.9*(i-2);s.y=36+(R()-.5)*.6;s.yaw=0;});
  h.yaw=Math.PI;
  const row={seed},frames=[];
  const ticks=new Map([[-1,'a'],[250,'b'],[650,'c'],[1050,'d']]);
  for(let k=-500;k<=1050;k++){
    const t=k*DT;
    if(save&&k%save===0)frames.push(sample(w,t,c));
    const pre=prepare(w,c,(v,q)=>brain.act(v,q));
    if(k===0||k===400||k===800){
      const target=initial.filter(s=>s.side===1&&s.rank==='minion').sort((a,b)=>Math.abs(a.x)-Math.abs(b.x))[0];
      hurt(w,target,1e4,h);
    }
    step(w);finish(w,pre,c);
    if(ticks.has(k)){
      const key=ticks.get(k),team=initial.filter(s=>s.side===1&&s.alive),all=initial.filter(s=>s.alive);
      const d=team.map(s=>s.y).sort((a,b)=>a-b);
      row[key+'Y']=d.length%2?d[d.length>>1]:(d[d.length/2]+d[d.length/2-1])/2;
      row[key+'Live']=team.length;
      for(const [j,p] of posts.entries())row[key+'Gap'+j]=bottleneck(p,all,h.d.radius);
    }
  }
  row.fell=+(row.aY-row.bY>8&&row.bY-row.cY>8);
  row.three=+(Math.abs(row.aY-36)<4&&Math.abs(row.bY-22)<4&&Math.abs(row.cY-8)<4);
  row.arrivals=w.log.arrivals;
  return save?{seed,c,row,frames}:row;
}

