import assert from 'node:assert/strict';
import {step as deckStep} from '../r6/shot-step.mjs';
import {createWorld,makeShip} from '../../petri/core.mjs';
import sky from '../../petri/sky.mjs';
import {job,strongpoint} from '../r6/job.mjs';
import veil,{flyFlares,inCone} from '../../opus/brains/veil4.mjs';
import {run} from './run.mjs';
import {rule} from './layout.mjs';
for(let seed=448001;seed<=448004;seed++)for(const hands of ['typical','best10'])for(const pilot of ['around','straight']){
  const c={pilot,edge:15,hands,pylon:true,lifetime:false,friends:'game',rockSight:true,cap:26};
  const a=job(seed,c),b=run(seed,{...c,layout:'base'});
  assert.equal(b.out,a.out);
  for(const k of ['time','hits','guardHits','guardKills','damage','t','first','firstShot','done','exit','shots','bLoss','bGunDead','pGunDead','pRockDead']){
    const v=k==='bLoss'?'blost':k;
    assert.equal(a[k],b[v],JSON.stringify({seed,pilot,k,hands}));
  }
}
console.log('16 solo trials match the corrected pylon job.');
function test(start,fire){
  const w=createWorld({seed:448005,team:[],density:0,bump:'game',heals:'all',friends:'game',wrecks:'soft',hullsStopShots:true});
  const h=w.hero;
  h.x=0;h.y=start;h.yaw=0;
  const q=makeShip(w,1,3,'minion','NightshadeMinion','LightRippers',0,h.y-22,0);w.ships.push(q);
  const g=strongpoint(w),brain=veil('veil',{...rule,centre:{x:0,y:start-21}});
  const feed=sky(w,[{brain,team:[q],player:true,sight:(_w,s,q)=>inCone(s,q)}]);
  const rec=[];
  for(let k=0;k<150;k++){
    h.cmd.fire=fire&&k===37;feed.act();
    rec.push([k,brain.doubt(w),brain.net.eyes,w.shots.filter(b=>b.by===h).length]);
    deckStep(w,g);feed.observe();flyFlares(w);
  }
  return {rec,hits:g.hits.length};
}
for(const start of [-20,-10.5])for(const fire of [false,true]){
  const data=test(start,fire);
  console.log(start,fire,'before, next update, peak',data.rec[37],data.rec[38],Math.max(...data.rec.map(q=>q[1])),data.hits);
  assert.equal(data.hits,+fire);
  if(fire&&start===-20)assert(data.rec[38][1]>12&&data.rec[38][3]===1);
  else assert(data.rec[38][1]<12&&data.rec[38][3]===0);
}
