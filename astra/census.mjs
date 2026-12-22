import {natural,census} from './fieldcuts.mjs';
import { writeFileSync } from 'node:fs';
const [file='census',n=1000,first=2001]=process.argv.slice(2);
const all=[];
for(const density of [.2,.35,.55]) {
  const rows=[];
  for(let i=0;i<+n;i++){
    const seed=+first+i,w=natural({seed,density});
    const b=census(w),y=b.map(p=>p.y),d=y.slice(1).map((v,i)=>v-y[i]);
    const result={seed,density,cuts:w.cuts.length,home:w.dropY,b,
      any:+(b[0].i>=0),visible1:+(d[0]>8),nextRock:+(d[0]>8&&b[1].i>=0),
      visible2:+(d[0]>8&&d[1]>8),twoRock:+(d[0]>8&&d[1]>8&&b[2].i>=0),
      visibleAll:+(d[0]>8&&d[1]>8&&d[2]>8),
      later:+d.slice(0,3).some(x=>x>8),derelict:+(b[3].i===-1)};
    rows.push(result);all.push(result);
  }
  console.log(density,Object.fromEntries(['any','visible1','nextRock','visible2','twoRock','visibleAll','later','derelict'].map(k=>[k,rows.reduce((a,r)=>a+r[k],0)])));
}
writeFileSync(file+'.jsonl',all.map(r=>JSON.stringify(r)).join('\n')+'\n');

