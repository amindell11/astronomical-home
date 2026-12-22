import fs from 'node:fs';
import {step,foes} from '../../petri/core.mjs';
import {defaults,world,beforeStep,afterStep} from './world.mjs';
import {carrier} from './port.mjs';
import {pilot} from './pilot.mjs';

const mirror={...defaults,...carrier,N:9,max:0,roam:'gone',off:34};
const modes={round:{},notch:{shape:'open',m:244.17889620948773},
  opposed:{even:true,mix:[['quiet',.08],['power',.55]]}};
const out=['mode,seed,tick,alive,controlUS,petriUS,finishUS'];
for(const [mode,option] of Object.entries(modes)){
  const a=[];
  for(let seed=420820;seed<=420827;seed++){
    const c={...mirror,...option},w=world(seed,c),act=pilot(w,c);
    for(let j=0;j<550;j++){
      act();
      const start=process.hrtime.bigint();
      const pre=beforeStep(w,c);
      const plan=process.hrtime.bigint();
      step(w);
      const host=process.hrtime.bigint();
      afterStep(w,pre,c);
      const end=process.hrtime.bigint(),live=foes(w).length-1;
      if(seed===420820||j<50)continue;
      const times=[plan-start,host-plan,end-host].map(v=>Number(v)/1000);
      if(live===9)a.push(times[0]+times[2]);
      out.push([mode,seed,j,live,...times].join(','));
    }
  }
  a.sort((a,b)=>a-b);
  console.log(mode,'9 active ticks',a.length,'median/p95/p99 microseconds',...[.50,.95,.99].map(p=>a[Math.floor(p*a.length)].toFixed(1)));
}
fs.writeFileSync('cost.csv',out.join('\n')+'\n');

