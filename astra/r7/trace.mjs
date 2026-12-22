import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {DT,dist,headingOf,lead,wrap} from '../../petri/core.mjs';
import {rays} from '../r4/rays.mjs';
import {settings} from '../r4/shared.mjs';
import {run} from './run.mjs';

const read=f=>fs.readFileSync(f,'utf8').trim();
export function load(name){
  const {base,count,arms,config}=JSON.parse(read(name+'.json'));
  const [header,...raw]=read(name+'.csv').split(/\r?\n/),keys=header.split(',');
  const rows=new Map(raw.map(s=>{const v=s.split(',');return [v[0]+','+v[1],v];}));
  return {base,count,arms,config,check(variant,out){
    const row=rows.get(variant+','+out.seed);
    keys.forEach((k,j)=>{
      if(!j)return;
      const a=row[j],b=out[k];
      if(a===''&&b==null||a===b||typeof b==='number'&&a!==''&&Math.abs(+a-b)<.00000051)return;
      throw Error('Replay mismatch '+[name,out.seed,variant,k,a,b].join(' '));
    });
  }};
}
function intersect(s,b){
  const x=b.x-s.x,y=b.y-s.y,u=-b.vx*DT,v=-b.vy*DT;
  const t=Math.max(0,Math.min(1,-(x*u+y*v)/(u*u+v*v)));
  return Math.hypot(x+t*u,y+t*v)<s.d.radius;
}
function observer(){
  const grants=new Map(),states=new Map(),origins=new WeakMap(),logs=[];
  const z={firstBehind:null,firstExtraSeen:null,firstExtraLine:null,
    rearTime:0,bRearTime:0,hasRear:0,hasSpare:0,bAmong:0,bFirstHit:null,
    bFirstRearHit:null,bFiredAtPilot:0,bFiredAtVeil:0,bFromRear:0,bPermittedByVeil:0,bDirected:0,
    bUnintended:0,bHidden:0,bByVeil:0,bAfterFall:0,bBeforeTurn:0,
    bAimedDamage:0,bUnintendedDamage:0,bByVeilDamage:0,
    vDirected:0,vUnintended:0,firstRearGuard:null,firstShotBack:null,
    firstNewMark:null,orderedRear:0,postActive:0,firstTwo:null};
  function hit(A,e,record,kill){
    const {w,h,g}=A,s=w.ships[e.by];
    if(!record)throw Error('No launch data');
    const actualTarget=record.aimID===0;
    if(s.side===1){
      z.bFirstHit??=w.t;
      if(actualTarget){z.bDirected++;z.bAimedDamage+=e.dmg;}
      else{z.bUnintended++;z.bUnintendedDamage+=e.dmg;}
      if(!record.sees)z.bHidden++;
      if(record.extraOnly){z.bByVeil++;z.bByVeilDamage+=e.dmg;}
      if(record.past)z.bFirstRearHit??=w.t;
      if(!g.body.alive)z.bAfterFall++;
      if(!record.pilotBehind)z.bBeforeTurn++;
    }else{
      if(actualTarget)z.vDirected++;else z.vUnintended++;
    }
    logs.push({...record,impact:w.t,dmg:e.dmg,fatal:+kill,playerX:h.x,playerY:h.y,livePylon:+g.body.alive});
  }
  return {z,logs,
    before(A){
      const {w,h,g,B,E,sky,observer}=A;
      const behind=h.y<g.y;
      if(behind)z.firstBehind??=w.t;
      const guards=B.filter(s=>s.alive),back=guards.filter(s=>s.y<g.y);
      if(behind&&g.body.alive){
        z.rearTime+=DT;z.bRearTime+=back.length*DT;
        if(back.length){z.hasRear+=DT;z.firstRearGuard??=w.t;}
        if(back.length>=2)z.firstTwo??=w.t;
      }
      for(const s of guards){
        const known=sky.contacts(s);
        if(known.some(q=>q.id!==0&&q.visible))z.firstExtraSeen??=w.t;
        if((w.tick+s.id*2)%settings.step===0){
          const view={hatches:[],ships:[g.body]};
          let own=0,extra=0;
          for(const p of known){
            const v=rays(view,settings,p).threat;
            if(p.id===0)own=Math.max(own,v);else extra=Math.max(extra,v);
          }
          if(Math.abs(Math.max(own,extra)-s.threat)>1e-8)throw Error('Threat did not reconcile');
          if(extra>=settings.fireRisk)z.firstExtraLine??=w.t;
          grants.set(s,{own,extra,extraOnly:+(own<settings.fireRisk&&extra>=settings.fireRisk)});
        }
        if(behind&&g.body.alive){
          z.postActive+=DT;
          if(s.mark?.body)z.hasSpare+=DT;
          if(s.mark&&s.mark.y<g.y){z.orderedRear+=DT;z.firstNewMark??=w.t;}
          if(s.y<g.y&&dist(h,s)<25)z.bAmong+=DT;
        }
        const target=sky.target(s);
        if(s.cmd.fire){
          const aimID=target?.id??-1;
          const plan=grants.get(s);
          if(!plan||!target||!s.seesFoe)throw Error('Unsupported Bastion trigger');
          const p=lead(s,target,s.gun.speed);
          states.set(s,{time:w.t+DT,who:'b',id:s.id,aimID,aimX:p.x,aimY:p.y,x:s.x,y:s.y,
            sees:+s.seesFoe,past:+(s.y<g.y),pilotBehind:+behind,...plan});
        }
      }
      if(observer)for(const s of E)if(s.alive){
        const t=observer.minds.get(s.id)?.on;
        const aimID=t?.kind==='you'?0:t?.kind==='wreck'?t.T.id:-1;
        states.set(s,{time:w.t+DT,who:'v',id:s.id,aimID,x:s.x,y:s.y,past:+(s.y<g.y),pilotBehind:+behind,kind:t?.kind});
      }
    },
    after(A,shots,seq,start){
      const {w,h}=A;
      for(const b of shots)if(b.id>=seq&&b.by!==h){
        const born=states.get(b.by);
        if(!born||Math.abs(born.time-w.t)>1e-7)throw Error('No matching frame');
        const alignment=born.aimID===0&&born.who==='b'?Math.abs(wrap(headingOf(born.aimX-born.x,born.aimY-born.y)-b.by.yaw)):null;
        origins.set(b,{...born,alignment});
        if(born.who==='b'){
          if(born.aimID===0)z.bFiredAtPilot++;else z.bFiredAtVeil++;
          if(born.past){z.bFromRear++;z.firstShotBack??=w.t;}
          if(born.extraOnly)z.bPermittedByVeil++;
        }
      }
      for(let j=start;j<w.events.length;j++){
        const e=w.events[j],q=w.ships[e.by];
        if(e.e!=='hit'||e.id!==h.id||!q)continue;
        const rail=q.gun.kind==='rail';
        let entry;
        if(rail)entry=states.get(q);
        else{
          const bullets=shots.filter(b=>b.by===q&&b.left>0&&!w.shots.includes(b)&&intersect(h,b));
          if(bullets.length!==1)throw Error('Ambiguous projectile '+w.seed+' '+w.t+' '+bullets.length);
          entry=origins.get(bullets[0]);
        }
        hit(A,e,entry,w.events[j+1]?.e==='kill');
      }
    }
  };
}

if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
const [name,out,pattern='.*']=process.argv.slice(2);
const source=load(name),keep=new RegExp(pattern);
const csv=fs.openSync(out+'.csv','wx'),json=fs.openSync(out+'.jsonl','wx');
let head=null;
for(let i=0;i<source.count;i++){
  const seed=source.base+i;
  for(const [variant,c]of Object.entries(source.arms))if(keep.test(variant)){
    const tap=observer();
    const q=run(seed,{...source.config,...c},0,tap);
    source.check(variant,q);
    const row={variant,seed,...tap.z},z=tap.z;
    if(z.bDirected+z.bUnintended+z.vDirected+z.vUnintended!==q.pGunHits||Math.abs(z.bAimedDamage+z.bUnintendedDamage-q.frontDamage)>1e-6)
      throw Error('Shot totals differed');
    if(!head){head=Object.keys(row).join(',');fs.writeSync(csv,head+'\n');}
    fs.writeSync(csv,Object.values(row).map(x=>typeof x==='number'?+x.toFixed(6):x??'').join(',')+'\n');
    fs.writeSync(json,JSON.stringify({variant,seed,death:q.killer,bullets:tap.logs},(k,v)=>typeof v==='number'?+v.toFixed(5):v)+'\n');
  }
  if(i%8===7)console.log(seed);
}
fs.closeSync(csv);fs.closeSync(json);
}
