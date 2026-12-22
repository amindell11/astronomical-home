import {DT,step,dist,headingOf,hurt} from '../../petri/core.mjs';
import {defaults,create,live,blockers,prepare,finish} from './yard.mjs';
import {make} from './shield.mjs';
import {light} from './rays.mjs';
import {sample} from './run.mjs';

const mean=a=>a.reduce((s,q)=>s+q,0)/a.length;
function readings(w,objects){
  return w.hatches.map(p=>1-light(w,{...p,d:{radius:.4}},objects));
}

export function hole(seed,options={},save=0){
  const c={...defaults,tow:false,after:16,...options},w=create(seed,c),h=w.hero,mind=make(c);
  h.cloaked=true;h.yaw=Math.PI;
  const warm=Math.round(c.warm/DT),frames=[];
  const row={seed};let q,weight,first,alive,team;
  const tick=new Map([[0,'first'],[50,'one'],[200,'four'],[400,'eight'],[750,'late']]);
  function score(label){
    const objects=blockers(w),r=readings(w,objects);
    const at=a=>a.reduce((s,z,i)=>s+z*weight[i],0);
    row[label+'_shade']=mean(r);row[label+'_local']=at(r);
    for(const [tag,choose] of Object.entries({shell:b=>b===q,others:b=>b.side===1&&b!==q,
      rock:b=>b===w.slab||!b.d,captain:b=>b===w.captain})){
      row[label+'_'+tag]=at(r)-at(readings(w,objects.filter(b=>!choose(b))));
    }
    const armed=live(w).filter(o=>o!==q);
    row[label+'_mates']=armed.length;
    row[label+'_depth']=mean(armed.map(o=>o.y));
    row[label+'_original']=mean(team.map(o=>o.y));
  }
  for(let k=-warm;k<=Math.round(c.after/DT);k++){
    const t=k*DT;
    if(save&&k%save===0)frames.push(sample(w,t,c));
    if(k===0){
      const B=blockers(w),r=readings(w,B);
      const loss=b=>readings(w,B.filter(o=>o!==b)).map((v,i)=>r[i]-v);
      const targets=live(w).filter(b=>b.rank==='minion');
      q=targets.sort((a,b)=>mean(loss(b))-mean(loss(a)))[0];
      weight=loss(q);
      const total=weight.reduce((z,y)=>z+y,0);
      weight=weight.map(v=>total?v/total:1/weight.length);
      team=live(w).filter(o=>o!==q);
      row.affected=total;row.target=q.id;row.initialX=q.x;row.initialY=q.y;
      score('before');
    }
    const pre=prepare(w,c,(w,crew)=>mind.act(w,crew));
    if(k===0&&!c.intact){
      hurt(w,q,1e4,h);
      if(c.kickWreck)q.vx+=c.kickWreck/q.d.mass;
    }
    step(w);finish(w,pre,c);
    if(tick.has(k))score(tick.get(k));
  }
  return save?{seed,c,row,frames}:row;
}

