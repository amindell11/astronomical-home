import {run} from './trial.mjs';
import {writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const rows=[];
const first=415601;
for(const crew of ['bastion','shoal','veil']){
  for(let seed=first;seed<first+64;seed++){
    const trial=death=>run({crew,death,seed,bot:'kill',same:true,seconds:25,trace:true}).trace;
    const control=trial('drift'),treat=trial('links');
    const marker=treat.events.find(e=>e.e==='drift');
    const row={crew,seed,kill:!!marker};
    if(marker) {
      const t=marker.t;
      const p=control.events.find(e=>e.e==='drift');
      assert.equal(p.t,t);assert.equal(p.source,marker.source);
      const i=treat.frames.findIndex(f=>f.t>=t-1e-7);
      const dead=treat.frames[i].s[marker.id],c=treat.frames[i].s[1];
      const dx=c[0]-dead[0],dy=c[1]-dead[1],r=Math.hypot(dx,dy);
      const attached=treat.events.some(e=>e.e==='hook'&&e.by===marker.id&&e.t<=t+.1)||treat.frames[i].ropes.some(a=>a[0]===marker.id);
      const active=treat.frames[i+1]?.beams?.some(a=>a[0]===marker.id);
      Object.assign(row,{at:t,id:marker.source,r,attached,active:!!active});
      for(const ticks of [1,5,20,50]){
        const a=treat.frames[i+ticks]?.s[1],b=control.frames[i+ticks]?.s[1];
        if(!a||!b)continue;
        row['t'+ticks]={dv:Math.hypot(a[6]-b[6],a[7]-b[7]),
          lateral:(dx*(a[7]-b[7])-dy*(a[6]-b[6]))/r,
          away:(dx*(a[6]-b[6])+dy*(a[7]-b[7]))/r,
          divergence:Math.hypot(a[0]-b[0],a[1]-b[1])};
      }
    }
    rows.push(row);
  }
}
writeFileSync('response.jsonl',rows.map(r=>JSON.stringify(r)).join('\n')+'\n');

