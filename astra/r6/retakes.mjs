import fs from 'node:fs';
import {defend} from './fort.mjs';
import {headingOf,wrap,dist} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {blocked,add} from '../r4/rays.mjs';

const source='lifetime';
const {arms,config}=JSON.parse(fs.readFileSync(source+'.json'));
const archive=[];
function trace(seed,variant,event,freeze){
  const {mode='all',...configB}=arms[variant];
  const start=Math.round(event.start*50),back=Math.round(event.back*50);
  const x=(2*(event.hatch+.5)/10-1)*6;
  const line={x,y:0,nx:0,ny:1,L:26,slope:settings.cloud,skin:settings.skin};
  const sample=(s,x=s.x,y=s.y)=>blocked(line,s,x,y,s.d.radius);
  const d={held:0,missing:0,bare:0,returns:null,maxGap:0,maxTravel:0,died:null,orderedOff:false,
    sameKnown:false,observedTurn:false,orderedOn:false,aimAtExit:null,aimAtReturn:null,heldInRange:true};
  const t0=Math.max(0,start-50);
  const frames=[];
  let hold=0,lost=0,free=0,origin,wasOut=false;
  const bearings=(w,s,contacts)=>{
    if(!freeze||s.id!==event.id||w.tick<=start)return contacts;
    return contacts.map(q=>q.id!==event.by?q:{...q,yaw:headingOf(x-q.x,-q.y)});
  };
  const witness={impact(){},watch(A,sky){
    const w=A.w,k=w.tick;
    if(k<t0)return;
    const actor=w.ships[event.id],gun=w.ships[event.by];
    const aimed=Math.abs(wrap(headingOf(x-gun.x,-gun.y)-gun.yaw));
    const visible=actor.alive&&sky.contacts(actor).find(o=>o.id===gun.id&&o.visible);
    const sawAngle=visible?Math.abs(wrap(headingOf(x-visible.x,-visible.y)-visible.yaw)):null;
    const goal=actor.mark;
    const big=actor.alive&&sample(actor)>.5;
    const on=actor.alive&&goal&&!goal.body&&sample(actor,goal.x,goal.y)>.5;
    const a=A.B.filter(s=>s.alive);
    const shade=a.reduce((v,s)=>add(v,sample(s),line),sample(w.prize));
    if(k<start){hold=big?hold+1:0;if(k>=start-settings.step&&goal&&!goal.body&&!on)d.orderedOff=true;}
    if(k===start){
      d.held=hold*.02;origin={x:actor.x,y:actor.y};
      d.aimAtExit=aimed;d.sameKnown=!!actor.gunSources?.includes(gun.id);
      if(goal&&!goal.body&&!on)d.orderedOff=true;
    }
    if(k===back)d.aimAtReturn=aimed;
    if(k>=start&&d.returns===null){
      if(!actor.alive)d.died??=w.t;
      if(!gun.alive||Math.hypot(gun.x-x,gun.y)>=gun.gun.range)d.heldInRange=false;
      if(actor.alive&&!big){
        lost++;d.missing=Math.max(d.missing,lost*.02);
        d.maxGap=Math.max(d.maxGap,Math.abs(x-actor.x)-actor.d.radius);
        d.maxTravel=Math.max(d.maxTravel,dist(actor,origin));
        if(lost>=25)wasOut=true;
      }else lost=0;
      free=shade<=.5?free+1:0;
      d.bare=Math.max(d.bare,free*.02);
      if(sawAngle!==null&&sawAngle>settings.focus*Math.sqrt(-2*Math.log(.02))){
        d.observedTurn=true;
        if(on)d.orderedOn=true;
      }
      hold=big&&wasOut?hold+1:0;
      if(hold>=25)d.returns=w.t-.48;
    }
    if(k%3===0||k===start||k===back)frames.push({
      t:w.t,own:big,shade,aimed,sawAngle,on:!!on,
      s:w.ships.filter(s=>s.alive).map(s=>[s.id,s.side,s.x,s.y,s.yaw,s.d.radius]),
      shot:w.shots.map(q=>[q.x,q.y,q.by.side])
    });
  }};
  defend(seed,mode,config.rules,{...configB,seconds:(start+426)*.02,bearings,witness});
  if(!freeze&&Math.abs((d.returns??-1)-event.back)>.00001)throw Error('Different flight '+seed);
  return {d,frames};
}
for(const row of fs.readFileSync(source+'.jsonl','utf8').trim().split(/\r?\n/).map(JSON.parse)){
  const {variant,seed}=row;
  for(const event of row.returns.filter(x=>x.both)){
    const actual=trace(seed,variant,event,false),fixed=trace(seed,variant,event,true);
    archive.push({variant,seed,event,actual,fixed});
    console.log(variant,seed,event.hatch,'back',event.back,'fixed',fixed.d.returns,'clear',actual.d.bare,'gap',actual.d.maxGap,
      'read',actual.d.sameKnown,actual.d.observedTurn,actual.d.orderedOn,actual.d.heldInRange);
  }
}
fs.writeFileSync('retakes.json',JSON.stringify(archive,(k,v)=>typeof v==='number'?+v.toFixed(5):v));
