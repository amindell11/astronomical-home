import fs from 'node:fs';
import {sector,plan,settle,report,capture} from './sector.mjs';
import {step} from '../../petri/core.mjs';
const std={seconds:90,hp:1000000};
export function permanent(seed,options,save=0){
  const c={...std,...options},A=sector(seed,c),w=A.w,p=w.prize,frames=[];
  const intervals=[0,0,0,0,0,0,0,0,0];
  let sixty,finish,entered=0,old='none',firstStill=null,stoppedFor=0;
  for(let k=0;k<4500;k++){
    if(save&&k%save===0)frames.push(capture(A));
    plan(A);
    if(c.prevent)for(const s of A.both)s.cmd.fire=false;
    step(w);settle(A);
    if(!p.alive)throw Error('Durable body was lost');
    intervals[Math.floor(k/500)]+=Math.hypot(p.x-A.prior.x,p.y-A.prior.y);
    if(A.current!==old){
      if(A.current!=='none')entered++;
      old=A.current;
    }
    stoppedFor=Math.hypot(p.vx,p.vy)<.32?stoppedFor+.02:0;
    if(stoppedFor>=10&&firstStill==null)firstStill=w.t;
    if(k===2999)sixty={...report(A),visits:entered,still:+(intervals[5]<2*p.d.radius),lastTen:intervals[5]};
  }
  finish=report(A);
  const row={...sixty,end90:finish.end,swaps90:finish.swaps,visits90:entered,died90:finish.dead,travel90:finish.travel,
    still90:+(intervals[8]<2*p.d.radius),lastTen90:intervals[8],firstStill,
    ...Object.fromEntries(intervals.map((d,i)=>['segment'+i,d]))};
  if(save)frames.push(capture(A));
  return save?{seed,c,row,frames,losses:A.losses,changes:A.changes,rock:A.rock,pile:A.pile}:row;
}
if(process.argv[1]?.endsWith('durable.mjs')){
  const [name,start,N,raw]=process.argv.slice(2);
  const base=Number(start),count=Number(N),arms=JSON.parse(raw);
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,plan:arms,common:std},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');let head;
  for(const [variant,c] of Object.entries(arms)){
    const rows=[];
    for(let i=0;i<count;i++){
      const z={variant,...permanent(base+i,c)},fields=Object.keys(z).join(',');
      if(!head){head=fields;fs.writeSync(file,head+'\n');}
      if(fields!==head)throw Error('Field sequence changed');
      fs.writeSync(file,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');rows.push(z);
    }
    console.log(variant,rows.map(r=>r.end[0]).join(''),'handoffs',rows.reduce((t,r)=>t+r.swaps,0),'still',rows.filter(r=>r.still).length,'by90',rows.filter(r=>r.still90).length);
  }
  fs.closeSync(file);
}

