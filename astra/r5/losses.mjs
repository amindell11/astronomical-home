import fs from 'node:fs';
import {step,DT} from '../../petri/core.mjs';
import {wall} from './wall.mjs';
import {plan,settle} from './sector.mjs';

export function account(seed,c){
  const A=wall(seed,c),w=A.w;
  const row={seed,total:0,rock:0,shots:0,ram:0,mate:0,wreck:0,shoalDeaths:0,first:null,last:null,dead10:0,dead40:0,contact:0,missile:0,impacts:0};
  for(let k=0;k<Math.round(60/DT);k++){
    plan(A);
    if(c.silence)for(const s of A.both)s.cmd.fire=false;
    if(c.disarmS)for(const s of A.S)s.cmd.fire=false;
    step(w);settle(A);
    for(let j=A.prior.n;j<w.events.length;j++){
      const e=w.events[j],s=w.ships[e.id];
      if(e.e!=='hit'||s.side!==1)continue;
      const a=w.ships[e.by];
      const cause=!a?'rock':a.side===1?'mate':a.side===2?'wreck':e.dmg===a.gun.dmg?'shots':'ram';
      row[cause==='shots'?'missile':cause==='ram'?'contact':'impacts']+=e.dmg;
      if(w.events[j+1]?.e!=='kill')continue;
      if(w.events[j+1].id!==s.id)throw Error('Kill attribution');
      row.total++;row[cause]++;row.first??=w.t;row.last=w.t;
    }
    if(k===499)row.dead10=row.total;
    if(k===1999)row.dead40=row.total;
  }
  row.shoalDeaths=A.S.filter(s=>!s.alive&&A.initial>4).length;
  if(A.B.filter(s=>!s.alive).length!==row.total)throw Error('Lost death event');
  return row;
}
if(process.argv[1]?.endsWith('losses.mjs')){
  const base=438201,count=32,arms={live:{},quiet:{quiet:true},silent:{silence:true},unarmed:{disarmS:true},alone:{noS:true}};
  fs.writeFileSync('causes.json',JSON.stringify({base,count,arms},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync('causes.csv','wx');let head;
  for(const [variant,c] of Object.entries(arms)){
    const total={};
    for(let i=0;i<count;i++){
      const q={variant,...account(base+i,c)};
      if(!head){head=Object.keys(q).join(',');fs.writeSync(file,head+'\n');}
      fs.writeSync(file,Object.values(q).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');
      for(const k of ['total','rock','shots','ram','mate','wreck','dead10','dead40'])total[k]=(total[k]||0)+q[k];
    }
    console.log(variant,total);
  }
  fs.closeSync(file);
}
