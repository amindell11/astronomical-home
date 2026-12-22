import assert from 'node:assert/strict';
import {createWorld,makeShip,step} from '../../petri/core.mjs';
import {countShots} from './breach.mjs';

function check(y,lateral,body,expected){
  const w=createWorld({seed:434298,density:0,team:[],hullsStopShots:true});
  const h=w.hero;
  h.x=lateral;h.y=y;h.yaw=Math.PI;h.gun.dmg=0;h.cmd.fire=true;
  if(body!==null){
    const s=makeShip(w,1,2,'salvage','BulwarkRival','LightLasers',0,body,0);
    s.d={...s.d,radius:1.6};w.ships.push(s);
  }
  const z={hits:0,fired:0,fromNorth:0,fromSouth:0,hitRange:0,blocked:0,first:null};
  for(let j=0;j<65;j++){
    const prior={flight:w.shots,seq:w.shotId};
    step(w);
    countShots({w,prior},z,{size:1.2,need:3});
    if(z.fired>=3)h.cmd.fire=false;
  }
  assert.equal(z.fired,3);
  assert.equal(z.hits,expected);
  assert.equal(w.events.filter(e=>e.e==='hit').length,0);
  if(expected===3)assert(z.done<1.3&&z.fromNorth===3);
}
check(18,0,null,3);
check(18,0,4,0);
check(18,0,-2.7,3);
check(18,0,.6,0);
check(18,1.23,null,0);
check(70,0,null,0);
console.log('All six fixed laser and blocker cases agree.');
