import fs from 'node:fs';
import {sector,report,capture,tick,ownership} from './sector.mjs';
import {helm} from './helm.mjs';
import {DT} from '../../petri/core.mjs';

export function test(seed,options={},stride=0){
  const c={seconds:35,player:true,x:0,y:-15,...options};
  const A=sector(seed,c),w=A.w,play=helm(seed,c),samples=[];
  let late=0,well=0,arrival=-1;
  let at35=null;
  for(let k=0;k<Math.round(c.seconds/DT);k++){
    if(stride&&k%stride===0)samples.push(capture(A));
    tick(A,play);
    if(w.prize.alive&&ownership(A)==='pile'){
      if(w.t>=c.seconds-4)late+=DT;
      if(w.prize.sun<.1)well+=DT;
      if(arrival<0)arrival=w.t;
    }
    if(c.check&&k===1749)at35=report(A);
    if(!w.prize.alive)break;
  }
  const r=report(A),t=w.trawl;
  const row={...r,late,well,arrival,got:+(r.end==='pile'&&!r.died),intact:+(r.end!=='lost'),
    win:+(r.end==='shade'&&!r.died),safe:+(r.end==='pile'&&late>=3&&!r.died),
    hooked:+(t.id===w.prize.id),wrong:+(t.id!=null&&t.id!==w.prize.id),tossed:+(t.reason==='throw'),expired:+(t.reason==='time')};
  if(c.check){
    at35??=r;
    Object.assign(row,{got35:+(at35.end==='pile'&&!at35.died),shade35:+(at35.end==='shade'&&!at35.died),
      alive35:+(at35.end!=='lost'),dead35:at35.died,hurt35:at35.hurt,owner35:at35.end,deadCrew35:at35.dead});
  }
  return stride?{row,frames:samples,rock:A.rock,pile:A.pile}:row;
}
if(process.argv[1]?.endsWith('steal.mjs')){
  const [name,start,n,options,raw]=process.argv.slice(2);
  const base=+start,count=+n,common=JSON.parse(options),plan=JSON.parse(raw);
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({name,base,count,plan,common},null,2)+'\n',{flag:'wx'});
  const f=fs.openSync(name+'.csv','wx');
  let header;
  for(const [variant,o] of Object.entries(plan)){
    const rows=[];
    for(let i=0;i<count;i++){
      const z={variant,...test(base+i,{...common,...o})},keys=Object.keys(z).join(',');
      if(!header){header=keys;fs.writeSync(f,keys+'\n');}
      if(keys!==header)throw Error('Mismatch');
      fs.writeSync(f,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v).join(',')+'\n');rows.push(z);
    }
    const avg=k=>+(rows.reduce((s,z)=>s+z[k],0)/count).toFixed(2);
    console.log(variant,'pile',avg('got'),'shade',avg('win'),'alive hull',avg('intact'),'hook',avg('hooked'),'loss',avg('died'),'dead',avg('dead'));
  }
  fs.closeSync(f);
}

