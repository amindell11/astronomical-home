import assert from 'node:assert/strict';
import fs from 'node:fs';
import {createWorld,makeShip,foes,step,aimYaw,headingOf,DT} from '../../petri/core.mjs';
import createSky from '../../petri/sky.mjs';
import today from '../../petri/brains/today.mjs';
import bastion from '../r4/shared.mjs';
import shoal from '../../neon/brains/shoal_shared.mjs';
import veil from '../../opus/brains/veil.mjs';

function scene(seed,type,side){
  const faction=type.replace('today-','');
  const w=createWorld({seed,heals:side===1?true:'all',team:{faction,minions:3,rivals:1},range:28,density:.4,hullsStopShots:true});
  const team=foes(w);for(const s of team)s.side=side;
  let brain;
  if(type.startsWith('today'))brain=today(faction);
  else if(type==='bastion')brain=bastion({hatches:[{x:-5,y:2},{x:5,y:2}]});
  else if(type==='veil')brain=veil();
  else{
    const b=makeShip(w,w.ships.length,2,'salvage','Vanguard','Lasers',team[0].x+6,team[0].y,0);
    b.fixture=b.loose=true;w.ships.push(b);
    brain=shoal({pile:{x:0,y:24,r:10.5},hulls:[b]});
  }
  const h=w.hero;
  h.hull=1e6;h.d={...h.d,hull:1e6};
  return {w,team,brain};
}
function pilot(w){
  const h=w.hero;h.cloaked=w.tick>=120&&w.tick<172;
  const q=w.ships.find(b=>b.alive&&b!==h&&!b.fixture);
  const a=q?headingOf(q.x-h.x,q.y-h.y):0;
  h.cmd={thrust:Math.sin(w.t*1.17)*.5,strafe:Math.cos(w.t*.89),yaw:aimYaw(h,a),fire:!!q&&!h.cloaked&&w.tick%90<42};
}
function snapshot(w){
  return {
    t:w.t,tick:w.tick,
    positions:w.ships.map(s=>[s.id,s.alive,s.x,s.y,s.vx,s.vy,s.yaw,s.yawRate,s.shield,s.hull,s.cmd,s.aim,s.gun,s.known,s.seen,s.seesFoe,s.dealt,s.taken,s.threat,
      s.mark?[s.mark.x,s.mark.y,s.mark.body?.id,s.mark.rate]:null]),
    shots:w.shots.map(q=>[q.id,q.by.id,q.x,q.y,q.vx,q.vy,q.left,q.dmg]),seq:w.shotId,
    tethers:w.tethers.map(q=>[q.a.id,q.b.id,q.len,q.left,q.pull]),events:w.events,verdict:w.verdict
  };
}
function compare(seed,type,side,manual,frames){
  const a=scene(seed,type,1), b=scene(seed,type,side);
  const sky=createSky(b.w,[{...b,team:b.team,player:type==='veil'}]);
  for(let i=0;i<frames;i++){
    pilot(a.w);pilot(b.w);
    const active=foes(a.w);
    if(active.length)a.brain.act(a.w,active);
    sky.act();
    try{
      assert.deepEqual(b.w.ships.map(s=>s.cmd),a.w.ships.map(s=>s.cmd));
      step(a.w);
      if(manual){step(b.w);sky.observe();}else sky.step();
      assert.deepEqual(snapshot(b.w),snapshot(a.w));
      assert(b.team.every(s=>s.side===side));
    }catch(error){console.error(type,seed,side,i);throw error;}
  }
  return [seed,type,side,+manual,frames,a.w.shotId,a.w.events.filter(e=>e.e==='hit').length,a.w.events.filter(e=>e.e==='hook').length];
}
const [name='parity',start='440001',n='3',ticks='400']=process.argv.slice(2);
const out=fs.openSync(name+'.csv','wx');
fs.writeSync(out,'seed,brain,side,manual,ticks,shots,hits,hooks\n');
let count=0;
for(let i=0;i<+n;i++)for(const type of ['today-shoal','today-bastion','today-veil','bastion','shoal','veil'])for(const side of [1,9]){
  fs.writeSync(out,compare(+start+i,type,side,!!(i%2),+ticks).join(',')+'\n');count++;
}
fs.closeSync(out);
console.log(count,'paired battles matched at every one of',+ticks*count,'steps');
