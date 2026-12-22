import assert from 'node:assert/strict';
import {createWorld,step,foes,makeShip,headingOf,tether,rng} from '../../petri/core.mjs';
import {ring26} from '../../opus/r4/hands.mjs';
import {HANDS} from '../../opus/r4/why.mjs';
import {step as withGoal} from './shot-step.mjs';
import {aimHatch,strongpoint} from './job.mjs';

function snapshot(w){
  const {t,tick,shotId,events}=w;
  return {t,tick,shotId,events,shots:w.shots.map(b=>[b.id,b.by.id,b.x,b.y,b.left,b.dmg]),
    ships:w.ships.map(s=>[s.x,s.y,s.vx,s.vy,s.yaw,s.yawRate,s.hull,s.shield,s.taken,s.dealt,s.gun,s.seen.length,s.seesFoe]),
    tow:w.tethers.map(r=>[r.a.id,r.b.id,r.len,r.pull,r.left])};
}
for(const seed of [440501,440502,440503]){
  const run=()=>createWorld({seed,range:15,team:{faction:'veil',rivals:1,minions:2},bump:'game',heals:'all',friends:'game'});
  const a=run(),b=run(),rand=rng(seed*123);
  for(const w of [a,b]){tether(w,w.ships[1],w.ships[3]);w.hero.hull=500;}
  for(let i=0;i<500;i++){
    for(const u of a.ships){
      const cmd={fire:i%5!==0,strafe:2*rand()-1,thrust:rand(),yaw:2*rand()-1};
      u.cmd={...cmd};b.ships[u.id].cmd={...cmd};
    }
    step(a);withGoal(b,{x:1000,y:1000,r:1,hits:[]});
    assert.deepEqual(snapshot(a),snapshot(b));
  }
}
for(const y of [null,-3.5,0,5]){
  const w=createWorld({seed:440504,team:[],heals:'all',bump:'game',friends:'game',density:0});
  const h=w.hero;
  h.x=0;h.y=12;h.yaw=Math.PI;h.cmd.fire=true;
  if(y!==null)w.ships.push(makeShip(w,1,1,'minion','BulwarkMinion','LightLasers',0,y,0));
  const target={x:0,y:0,r:1.2,hits:[]};
  for(let k=0;k<18;k++)withGoal(w,target);
  assert.equal(target.hits.length,y===null||y<0?1:0);
  assert.equal(h.dealt,y===null||y<0?0:24);
}
for(const hands of Object.values(HANDS)){
  const w=createWorld({seed:440505,team:[],density:0});
  const h=w.hero,f=makeShip(w,1,1,'minion','BulwarkMinion','LightLasers',4,24,0);
  w.ships.push(f);
  const exact=ring26(w,{hands}),aim=aimHatch(w,f,hands);
  for(let i=0;i<320;i++){
    w.tick=i;w.t=i*.02;
    h.yaw=headingOf(f.x-h.x,f.y-h.y)+Math.sin(i*.1)*.05;
    if(i===170||i===220)h.yaw+=Math.PI;
    h.vx=Math.cos(i*.3)*4;h.vy=Math.sin(i*.11)*7;
    exact.act(w,h);
    const {fire,yaw}=h.cmd;
    aim(h);
    assert.equal(h.cmd.fire,fire);assert(Math.abs(h.cmd.yaw-yaw)<1e-12);
  }
}
console.log('1,500 exact core ticks, four blocker orders, 640 matching aim and trigger decisions.');

for(const friendly of [false,true]){
  const w=createWorld({seed:440506,team:[],density:0,bump:'game',heals:'all',friends:'game'});
  const h=w.hero;h.hull=50;h.x=friendly?50:0;h.y=12;
  const shooter=friendly?makeShip(w,1,1,'minion','Vanguard','Lasers',0,12,Math.PI):h;
  if(friendly)w.ships.push(shooter);
  const target=strongpoint(w);
  shooter.yaw=Math.PI;shooter.cmd.fire=true;
  for(let i=0;i<230;i++)withGoal(w,target);
  assert.equal(target.hits.length,friendly?0:10);
  assert.equal(target.body.hull,friendly?240:0);
  assert.equal(target.body.alive,friendly);
  assert.equal(h.hull,50);
}
console.log('Shield pylon takes ten shots, ignores friendly fire and grants no heal.');

for(const integrate of [step,withGoal]){
  const w=createWorld({seed:440507,team:[],bump:'game',friends:'game',heals:'all',density:0,hullsStopShots:true});
  w.hero.x=60;
  const a=makeShip(w,1,1,'minion','Vanguard','Lasers',0,13,Math.PI);
  const friend=makeShip(w,2,1,'minion','BulwarkMinion','LightLasers',0,5,0);
  w.ships.push(a,friend);a.cmd.fire=true;
  for(let i=0;i<15;i++)integrate(w);
  assert.equal(friend.taken,24);
}
console.log('Interposed ally takes full damage in core and deck steps.');
