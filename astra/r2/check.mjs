import assert from 'node:assert/strict';
import {step,foes,dist} from '../../petri/core.mjs';
import {setup,create,defaults,common,roster} from './game.mjs';
import {before,transfer} from './pulse.mjs';
import {repel} from './field.mjs';
import {run} from './trial.mjs';
const near=(a,b)=>assert.ok(Math.abs(a-b)<1e-8,[a,b]);
const cfg={...defaults,...common,seed:410036,density:0};
function paired(f) {
  const w=create({...cfg,crew:f});
  return w.ships.map(s=>[s.x,s.y,s.yaw,s.d.mass,s.d.inertia,s.d.radius,s.hull,s.shield,s.gun.name]);
}
assert.deepEqual(paired('shoal'),paired('bastion'));
assert.deepEqual(paired('veil'),paired('bastion'));
console.log('identical spawn and hardware');
for(const fromCrew of [false,true])for(const range of [3.1,9])for(const miss of [false,true]){
  const w=create({...cfg,crew:'bastion'}),s=fromCrew?w.ships[2]:w.hero,b=w.cargo;
  Object.assign(s,{x:-range,y:miss?3:0,yaw:-Math.PI/2});s.cmd.fire=true;
  const J=s.gun.dmg*cfg.kick;
  for(let tick=0;tick<12;tick++){
    const snap=before(w);
    step(w);
    const ps=s.vx*s.d.mass,pb=b.vx*b.d.mass;
    transfer(w,snap,cfg);
    if(!tick)near(s.vx*s.d.mass-ps,-J);
    if(b.vx*b.d.mass!==pb){
      near(b.vx*b.d.mass-pb,J);
      if(range===3.1)assert.equal(tick,0);
      break;
    }
    s.cmd.fire=false;
  }
  const q=w.metrics[fromCrew?'bastion':'blue'];
  assert.equal(q.shots,1);assert.equal(q.hullShots,miss?0:1);
}
console.log('same-tick and later hits on either side, misses still cost recoil');
{
  const w=create({...cfg,crew:'veil'}),a=w.ships[2],b=w.cargo;
  Object.assign(a,{x:10,y:0});repel(w,[a],cfg);
  near(a.vx*a.d.mass+b.vx*b.d.mass,0);
  assert.ok(a.vx>0&&b.vx<0);
}
{
  const w=create({...cfg,crew:'shoal'}),a=w.ships[2],b=w.cargo;
  w.tethers=[a.line];Object.assign(a,{x:10,y:0});a.line.len=9.5;
  step(w);near(a.vx*a.d.mass+b.vx*b.d.mass,0);
  assert.ok(a.vx<0&&b.vx>0);
}
console.log('equal and opposite rope and field impulses');

