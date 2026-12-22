import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {createWorld,foes,step,rng,over,DT,dist} from '../petri/core.mjs';
import {course} from './dipole.mjs';
import {install,resolve} from './collar.mjs';
import {bottleneck,bridgeField} from './bridge.mjs';
import {runNarrow} from './narrow_run.mjs';
import {runPass} from './pass.mjs';
import {runTow} from './tow_run.mjs';
import {retrieve} from './reclaim.mjs';
import {hold,defaults,yard} from './narrows.mjs';
import make,{variants} from './brains/relic.mjs';

const close=(a,b,eps=1e-8)=>assert.ok(Math.abs(a-b)<eps,String(a)+' != '+b);
const rows=file=>readFileSync(file+'.jsonl','utf8').trim().split('\n').map(JSON.parse);
const trace=file=>JSON.parse(readFileSync(file+'.json','utf8'));
const rand=rng(810001);
const test=(name,fn)=>{fn();console.log('ok',name);};
test('five ships fit, four cannot',()=>{
  for(const count of [4,5]){
    const c=[{x:0,y:0,r:3.2},{x:31.4,y:0,r:3.2}];
    const b=[],gap=(22.6-count*5-.6)/(count+1);
    let x=4.4;
    for(let i=0;i<count;i++){
      const r=i===0?1.6:1.3;
      x+=r+1.2+gap;b.push({x,y:0,r});x+=r+1.2;
    }
    close(bottleneck(c,b,1.2),gap);
  }
});
test('resistors in series',()=>{
  const terminals=[{x:-5,y:0,r:1},{x:5,y:0,r:1}];
  for(const g of ['ships','pathShips']){
    const fn=bridgeField(terminals,1,1,.35,g);
    close(fn({x:0,y:0}),1+.35*Math.log(2));
  }
});
test('pruning preserves the exact cost',()=>{
  const w=yard({seed:24,N:9});w.go=0;w.expiry=12;
  const [s,...peers]=foes(w);
  for(let n=0;n<500;n++){
    const mates=[peers.map(o=>({x:rand()*45-14,y:rand()*60+12,r:o.d.radius}))];
    const ctx={w,s,peers,m:{},p:{x:15,y:rand()*60},heroD:w.hero.d,mates,dt:.17};
    const cfg={...defaults,mode:'mouth',graph:'ships'};
    const a=hold({...ctx,opts:cfg}),b=hold({...ctx,opts:{...cfg,prune:true}});
    for(let j=0;j<8;j++){
      const q={x:rand()*50-18,y:rand()*60+13};
      close(a(q,0),b(q,0));
    }
  }
});
test('bounded field is the normalized gradient',()=>{
  for(const k of ['dipole','bounded']){
    const p={x:3,y:-1,d:{radius:1.6}},g={x:4,y:-1};
    const F=(x,y)=>{const d=Math.hypot(x-3,y+1),c=(3-x)/d;return k==='dipole'?c/d:(1+c)/Math.sqrt(d);};
    for(let j=0;j<80;j++){
      const x=20*rand()-10,y=20*rand()-10,e=.00001,q=course({x,y},p,g,k);
      const a=F(x+e,y)-F(x-e,y),b=F(x,y+e)-F(x,y-e),L=Math.hypot(a,b);
      close(q.vx,a/L,1e-6);close(q.vy,b/L,1e-6);
    }
  }
});
test('isolated bumper impulses conserve linear momentum and dissipate kinetic energy',()=>{
  for(const shape of ['disk','flat','lugs']){
    const cfg={shape,depth:3,mu:.25};
    for(let i=0;i<60;i++){
      const w=createWorld({density:0,team:{faction:'bastion',rivals:1,minions:0}});
      const c=w.cargo=w.ships[1],p=w.hero;install(w,cfg);
      Object.assign(c,{x:0,y:0,vx:1,vy:0,yaw:-Math.PI/2,yawRate:rand()-.5});
      Object.assign(p,{x:shape==='lugs'?5.19:4.19,y:rand()*.06-.03,vx:-2,vy:4*rand()-2,yawRate:rand()-.5});
      const sum=f=>w.ships.reduce((s,b)=>s+f(b),0);
      const energy=()=>sum(b=>b.d.mass*(b.vx**2+b.vy**2)+b.d.inertia*b.yawRate**2);
      const px=sum(b=>b.d.mass*b.vx),py=sum(b=>b.d.mass*b.vy),E=energy();
      resolve(w,cfg);
      assert.ok(w.collar.impulses>0);
      close(px,sum(b=>b.d.mass*b.vx));close(py,sum(b=>b.d.mass*b.vy));assert.ok(energy()<=E+1e-7);
    }
  }
});
test('stored flight pairs match fresh runs',()=>{
  const expected=rows('pass_fresh').find(r=>!r.dry&&r.N===5&&r.style==='middle');
  const r=runPass(expected).row;close(r.taken,expected.taken);close(r.late,expected.late);
  for(const old of rows('cascade').filter(q=>q.seed===501)){
    const result=runNarrow({...old,trace:false,prune:true}).row;
    close(result.yEnd,old.yEnd);
    for(let i=0;i<3;i++)close(result.checkpoints[i].y5,old.checkpoints[i].y5);
  }
  for(const f of ['fight-bounded-shove-0-1839','release-bounded-shove-0-1839','rubber-bounded-brush-0-3030','smooth-bounded-brush-0-3030']){
    const old=trace(f),now=runTow({...old.row,trace:true}).trace;
    assert.equal(old.row.cause,now.row.cause);close(old.row.t,now.row.t);
    assert.deepEqual(old.frames,now.frames);
  }
});
test('the release and save trajectories are identical through 13 s',()=>{
  const a=trace('fight-bounded-shove-0-1839'),b=trace('release-bounded-shove-0-1839');
  const prefix=t=>t.frames.filter(f=>f.t<=13+1e-8);
  assert.deepEqual(prefix(a),prefix(b));assert.equal(a.row.recovered,true);assert.equal(b.row.arrived,true);
});
test('three menu variants, both overlays, finite poses and the save result',()=>{
  const g=new Proxy({canvas:{width:900,height:620}},{get:(obj,k)=>obj[k]??(()=>{})});
  const view={X:x=>400+x*10,Y:y=>300-y*10,s:10};
  for(const v of variants){
    const w=createWorld({seed:1839,team:v.team,density:0});
    const a=make(v.arg,v),state={};
    for(let i=0;i<1700&&!over(w);i++){
      if(i&&v.arg==='haul')retrieve(w,'shove',state);
      a.act(w,foes(w));
      if(!i&&v.arg==='haul')retrieve(w,'shove',state);
      if(over(w))break;
      step(w);if(i%8===0){a.scene(g,w,view);a.draw(g,w,view);}
      for(const s of w.ships)assert.ok(Number.isFinite(s.x+s.y+s.vx+s.vy+s.yaw));
    }
    assert.ok(over(w));
    if(v.arg==='haul'){assert.equal(w.verdict,'Recovered intact');close(w.t,19.44);}
  }
});

