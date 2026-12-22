import fs from 'node:fs';
import {raid} from '../r5/raid.mjs';
import {breach} from '../r5/breach.mjs';
import {costs,countDamage,verify,cause} from './damage.mjs';

const sides={0:'p',1:'b'};
function source(name){
  const file=k=>fs.readFileSync(new URL('../r5/'+name+'.'+k,import.meta.url),'utf8');
  const manifest=JSON.parse(file('json'));
  const [header,...records]=file('csv').trim().split(/\r?\n/);
  const keys=header.split(',');
  const rows=new Map(records.map(s=>{
    const values=s.split(',');
    return [values[0]+','+values[1],Object.fromEntries(keys.map((k,i)=>[k,values[i]]))];
  }));
  return {...manifest,rows};
}
const original={heist:source('heist'),laser:source('laser'),engines:source('engines')};
const stationary=['plug','loose','fake','straight','reverse','reverseStraight'];
const target=['plug','loose','sham','straight','turn','corner','around','noFetch','hold'];
function replay(job,variant,seed,rule){
  const key='late_'+variant;
  const {plan,common,rows}=job==='stay'?original.heist:
    original.engines.plan[key]?original.engines:original.laser;
  const totals={...costs(['p','b']),pilotKills:0,thrownHits:0,thrownHarm:0,thrownKills:0};
  const c={...common,...plan[key],half:false,heals:rule==='old'?true:'all',
    bump:rule==='old'?'old':'game',wrecks:rule==='rock'?'rock':'soft',
    observeDamage(A){
      const w=A.w;
      for(let j=A.prior.n;j<w.events.length;j++){
        const e=w.events[j];
        countDamage(w,j,totals,sides);
        if(e.e!=='hit'||w.ships[e.id].side!==1)continue;
        const dies=w.events[j+1]?.e==='kill';
        if(dies&&e.by===w.hero.id)totals.pilotKills++;
        if(cause(w,e)==='Wreck'&&e.by===w.trawl.id&&w.trawl.reason==='throw'){
          totals.thrownHits++;totals.thrownHarm+=e.dmg;
          if(dies)totals.thrownKills++;
        }
      }
    }};
  const q=(job==='stay'?raid:breach)(seed,c);
  if(rule==='old'){
    const saved=rows.get(key+','+seed);
    for(const [k,x] of Object.entries(q)){
      const v=saved[k];
      if(v===''&&x==null)continue;
      if(!(Math.abs(+v-x)<.00000052))throw Error([job,variant,seed,k,x,v].join(' '));
    }
  }
  verify(totals,'p',q.died);verify(totals,'b',q.guardKills??q.guardDeaths);
  const sum=totals.pGunHarm+totals.pRockHarm+totals.pWreckHarm+totals.pHullHarm;
  if(Math.abs(sum-q.damage)>1e-7)throw Error('Incomplete player damage');
  return {variant:job+'_'+variant+'_'+rule,seed,out:q.out,died:q.died,time:q.time,hits:q.hits??0,
    threw:q.threw,wrong:q.wrong,damage:q.damage,...totals};
}
const [name,n='64',raw='old,game,rock']=process.argv.slice(2);
const count=+n,rules=raw.split(',');
if(!count||count>64)throw Error('Replay requires known R5 maps');
fs.writeFileSync(name+'.json',JSON.stringify({count,rules,stationary,target,stay:438301,hit:438501},null,2)+'\n',{flag:'wx'});
const file=fs.openSync(name+'.csv','wx');let header;
for(const rule of rules)for(const [job,base,arms] of [['stay',438301,stationary],['hit',438501,target]]){
  for(const variant of arms){
    let out=0,damage=0,gun=0,rock=0,wreck=0,hull=0;
    for(let i=0;i<count;i++){
      const q=replay(job,variant,base+i,rule);
      if(!header){header=Object.keys(q).join(',');fs.writeSync(file,header+'\n');}
      fs.writeSync(file,Object.values(q).map(v=>typeof v==='number'?+v.toFixed(6):v).join(',')+'\n');
      out+=q.out;damage+=q.damage;gun+=q.pGunHits;rock+=q.pRockHits;wreck+=q.pWreckHits;hull+=q.pHullHits;
    }
    console.log(rule,job,variant,'out',out,'damage',+(damage/count).toFixed(2),'hits g/r/w/h',gun,rock,wreck,hull);
  }
}
fs.closeSync(file);
