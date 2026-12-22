import assert from 'node:assert/strict';
import fs from 'node:fs';
import {DT,rng,step,createWorld,foes,dash,nose} from '../../petri/core.mjs';
import {hinge,advance,contact,intercept,bolt,plates} from './hinge.mjs';
import {carrier,launchPair} from './port.mjs';
import {defaults,world,beforeStep,afterStep} from './world.mjs';
import {repeat} from './repeat.mjs';
import {test} from './test.mjs';
import brain,{variants} from '../brains/carrier.mjs';
const equal=(a,b,eps=1e-7)=>assert(Math.abs(a-b)<eps,a+' differs from '+b);
const energy=(s,d)=>.5*(s.d.mass*(s.vx*s.vx+s.vy*s.vy)+d.I*d.v*d.v);
const moment=(s,d)=>s.d.mass*(s.x*s.vy-s.y*s.vx)+d.I*d.v;
const cfg={...defaults,...carrier},rand=rng(420801);
for(const shape of [null,'open','box','taper']){
  const c={...cfg,shape},d=hinge(c);
  d.v=.73;
  const coast=d.a+d.v/d.drag;
  for(let i=0;i<1000;i++)advance(d);
  equal(coast,d.a+d.v/d.drag);
  let hits=0;
  for(let i=0;i<3000;i++){
    const v=rand()*2-1,x=5+13*rand(),y=-6+12*rand();
    d.a=0;d.v=v;d.p=plates(d);
    const s={x,y,vx:-40*rand(),vy:80*rand()-40,d:{mass:215,radius:1.2}};
    const prev={...s},e=energy(s,d);
    if(!contact(d,s,d.p[0]))continue;
    hits++;
    equal(moment(s,d),moment({...prev,x:s.x,y:s.y},{...d,v}));
    assert(energy(s,d)<=e+1e-7);
  }
  assert(hits>150);
  d.a=0;d.v=0;d.p=plates(d);
  let b={x:10,y:1,vx:0,vy:65};
  assert.equal(intercept(b,d.p,d),0);
  equal(bolt(d,b,711)*d.I,7110);
  b={x:1,y:1,vx:0,vy:65};assert.equal(intercept(b,d.p,d),-1);
  const w=world(420802,c);
  w.drum.v=.42;const p0=w.drum.I*w.drum.v;
  const q=w.ships.slice(1,3);
  launchPair(w,q,c);
  equal(w.drum.I*w.drum.v+q.reduce((z,s)=>z+s.d.mass*(s.x*s.vy-s.y*s.vx),0),p0);
  console.log('mechanics',shape??'round',hits,'contacts');
}
for(const v of variants){
  const w=createWorld({seed:420803,team:v.team,density:.5}),b=brain(v.arg,{...v,lethal:false});
  let paint=0;
  const noop=()=>{paint++;};
  const g={canvas:{width:1024,height:632},save:noop,restore:noop,setLineDash:noop,arc:noop,beginPath:noop,stroke:noop,
    moveTo:noop,lineTo:noop,fill:noop,closePath:noop};
  const view={X:x=>512+6*x,Y:y=>316-6*y,s:6};
  b.init(w);
  for(let j=0;j<900&&w.hero.alive;j++){
    if(j===16){const n=nose(w.hero);dash(w,w.hero,n.x+n.y,n.y-n.x);}
    w.hero.cmd={thrust:+(j>15&&j<32),strafe:+(j>15&&j<32),yaw:0,fire:false};
    b.act(w,foes(w));step(w);
    if(j%10===0){b.scene(g,w,view);b.draw(g,w,view);}
  }
  assert(Number.isFinite(w.drum.a)&&paint>100);
  if(v.arg==='berth'||v.arg==='spin')assert(w.freight?.id>0);
  console.log(v.arg,'ticks',w.tick,'paint operations',paint,'launches',w.departures.length);
}
const all=process.argv.includes('--all');
for(const name of process.argv.slice(2).filter(arg=>arg!=='--all')){
  const {base,count,plan,common}=JSON.parse(fs.readFileSync(name+'.json','utf8'));
  const [head,...rows]=fs.readFileSync(name+'.csv','utf8').trim().split(/\r?\n/);
  const keys=head.split(',');
  let n=0;
  const sample=base+Math.floor((count-1)*.41);
  const selected=all?rows:Object.keys(plan).map(v=>rows.find(s=>s.startsWith(v+','+sample+',')));
  for(const line of selected){
    const raw=line.split(','),variant=raw[0],seed=+raw[1],p=plan[variant];
    const z=(keys.includes('tries')?repeat:test)(seed,{...common,...p,sign:+raw[2]});
    keys.forEach((k,i)=>{
      if(k==='variant'||!raw[i])return;
      if(k==='collisions'&&['port','firstpair'].includes(name)){
        assert.equal(raw[i],'0');return;
      }
      assert(Math.abs(z[k]-Number(raw[i]))<.00000051,name+' '+variant+' '+k+' '+z[k]+' vs '+raw[i]);
    });
    n++;
  }
  console.log(name,n,all?'rows matched':'sampled variants matched');
}

