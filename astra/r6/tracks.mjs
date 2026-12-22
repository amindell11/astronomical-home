import assert from 'node:assert/strict';
import {createWorld,makeShip,step,perceive,clearLine,dist,DT,tether} from '../../petri/core.mjs';
import {createSky} from '../../petri/sky.mjs';

const w=createWorld({seed:440021,density:0,team:[]}),h=w.hero;
h.x=-21;
function ship(side,x,y,rank='minion'){
  const s=makeShip(w,w.ships.length,side,rank,'Vanguard','Lasers',x,y,0);
  w.ships.push(s);
  return s;
}
const a=ship(7,0,0),b=ship(7,5,4,'rival'),r=ship(1,10,0),j=ship(3,-8,11),k=ship(2,17,-9);
const outside=ship(10,100,0),wreck=ship(2,3,-12,'salvage');wreck.fixture=true;
const actors=[a,b,r,j,k,outside,h], records=new Map(), first=new Map(), switched=new Set();
const cable=tether(w,j,wreck,{len:50,reel:0,seconds:9});
const sides=w.ships.map(o=>o.side);
let targetCount=0,echo=false,commands=0;
const teams=[a,b,r,j,k,outside].map(s=>({
  team:[s],brain:{act(v,u){
    commands++;
    assert.equal(u[0],s);assert.equal(s.side,1);
    const seen=v.contacts(s);
    assert.equal(seen.length,new Set(seen.map(p=>p.id)).size);
    for(const c of seen){
      assert.notEqual(c.side,sides[s.id]);
      assert(c.age+1e-9>=s.aim.delay);
      assert.notEqual(c.id,wreck.id);
      assert.equal(c.side,sides[c.id]);
      if(!first.has(s.id))first.set(s.id,w.tick);
    }
    if(s===a&&w.tick===35){
      assert.equal(seen.length,4);
      assert.equal(v.hero.id,r.id);
      const images=v.ships.filter(q=>q.worldSide!=null);
      assert.equal(new Set(images.map(o=>o.side)).size,4);
      assert.equal(v.tethers.find(t=>t.b===wreck).a,images.find(o=>o.id===j.id));
      echo=true;
    }
    if(s===a&&seen.some(c=>c.visible))switched.add(v.hero.id);
  }}
}));
const sky=createSky(w,teams);
for(let t=0;t<110;t++){
  if(t===37)r.cloaked=true;
  if(t===59)r.cloaked=false;
  if(t===73)j.alive=false;
  if(t===81){outside.x=33;outside.y=4;}
  sky.act();
  assert.deepEqual(w.ships.map(o=>o.side),sides);
  assert.equal(w.hero,h);assert.equal(cable.a,j);assert.equal(cable.b,wreck);
  assert(!('contacts' in w));
  const stamp=w.t;
  if(t%2)sky.step();else{step(w);sky.observe();}
  for(const s of actors.filter(q=>q.alive&&q!==h)){
    const peers=actors.filter(q=>q.alive&&q.side!==s.side);
    for(const q of peers){
      const key=s.id+'-'+q.id;
      if(!records.has(key))records.set(key,{seen:[],known:null,seesFoe:false,aim:s.aim});
      const p=records.get(key);
      if((t+s.id)%5===0)p.seesFoe=!q.cloaked&&dist(s,q)<70&&clearLine(w,s,q);
      if(p.seesFoe)p.seen.push({t:stamp,x:q.x,y:q.y,vx:q.vx,vy:q.vy,yaw:q.yaw,yawRate:q.yawRate});
      const expected=perceive(w,p),actual=sky.contacts(s).find(v=>v.id===q.id);
      if(!p.known){assert(!actual);continue;}
      assert(actual);assert.equal(actual.visible,p.seesFoe);
      for(const k of Object.keys(expected))assert.equal(actual[k],expected[k]);
      targetCount++;
    }
    for(const p of sky.contacts(s))assert(peers.some(q=>q.id===p.id));
  }
}
assert(echo&&switched.size>=2);
assert.equal(first.get(a.id),25);
assert.equal(first.get(b.id),17);
assert.equal(commands,6*110-37);
assert(w.t>109*DT);
const bad=teams[0].brain;
bad.act=()=>{throw Error('test throw')};
assert.throws(()=>sky.act(),/test throw/);
assert.equal(w.hero,h);assert.deepEqual(w.ships.map(o=>o.side),sides);
assert.equal(w.ships[0],h);
console.log(targetCount,'projected sightings matched the core. Side 2 combatant, neutral wreck, allied crews, cloak, death, cable, handover and restoration passed.');
