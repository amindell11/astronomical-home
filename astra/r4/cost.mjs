import fs from 'node:fs';
import {step,headingOf} from '../../petri/core.mjs';
import {create,live,prepare,finish,blockers} from './yard.mjs';
import {settings} from './shared.mjs';
import {make} from './shield.mjs';
import {cast,sunlight} from './sky.mjs';

const raw=['mode,seed,tick,ships,control_us,host_us,settle_us,light_us'];
for(const mode of ['line','push']){
  const plan=[],display=[];
  for(let seed=425831;seed<=425834;seed++){
    const c={...settings,N:9,heroX:-15,heroY:-6,podY:-10,podM:800,podR:1.6,trawl:true};
    const w=create(seed,c),brain=make(c);
    if(mode==='push'){w.boat.x=2;w.boat.y=-7;}
    w.hero.yaw=mode==='push'?Math.PI:headingOf(15,6);
    for(let i=0;i<400;i++){
      const a=process.hrtime.bigint();
      const pre=prepare(w,c,(v,q)=>brain.act(v,q)),b=process.hrtime.bigint();
      step(w);const p=process.hrtime.bigint();finish(w,pre,c);
      const d=process.hrtime.bigint(),n=live(w).length;
      let paint=0;
      if(i%40===0){
        const rows=cast([...blockers(w),w.hero]);
        const t=process.hrtime.bigint();
        sunlight(rows,-30,24,3,180,144,w.t,c.skin,true);
        paint=Number(process.hrtime.bigint()-t)/1000;
      }
      if(seed===425831||i<40)continue;
      const flight=Number(b-a)/1000,host=Number(p-b)/1000,add=Number(d-p)/1000;
      if(n===9)plan.push(flight+add);if(paint)display.push(paint);
      raw.push([mode,seed,i,n,flight,host,add,paint].join(','));
    }
  }
  function quantile(a,p){return a.sort((x,y)=>x-y)[Math.floor(a.length*p)].toFixed(2);}
  console.log(mode,plan.length,'control+settle p50/p95 us',quantile(plan,.5),quantile(plan,.95),'sky p50/p95 us',quantile(display,.5),quantile(display,.95));
}
fs.writeFileSync('cost.csv',raw.join('\n')+'\n');

