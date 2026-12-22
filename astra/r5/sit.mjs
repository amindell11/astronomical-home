import fs from 'node:fs';
import {step,foes,nose,dist,clearLine,wrap,headingOf,DT} from '../../petri/core.mjs';
import {PILOTS,scene} from '../../lead/table_jobs.mjs';
import {scene as mainScene} from '../../lead/table.mjs';
import {late,worker} from '../../opus/r3/pilots.mjs';
import {ring26} from '../../opus/r4/hands.mjs';
import {shoulder} from './backs.mjs';

function pilot(S,name,c){
  const side=['front','back'].includes(name)?name:null;
  const hands=c.hands==='typical'?{see:.3,wander:18,start:36,tighten:2,lose:.7}
    :c.hands==='best10'?{see:.3,wander:4,start:8,tighten:2,lose:.7}:null;
  let driver;
  if((side||hands)&&name!=='noseaway'){
    const p=ring26(S.w,{side,hands}),go=worker(S.J.goal,{});
    driver={act(w,h){(foes(w).some(f=>dist(f,h)<60)?p:go).act(w,h);}};
  }else driver=PILOTS[name==='flank'||name==='mirror'?'behind':name](S);
  const models=new WeakMap(),delayed=late({act(w,h){
    if(name!=='flank'&&name!=='mirror')return driver.act(w,h);
    const ships=w.ships.map(q=>{
      if(q.side!==1)return q;
      if(!models.has(q)){
        const image=Object.assign(Object.create(q),{welds:[{}]});
        if(name==='mirror')Object.defineProperty(image,'yaw',{get:()=>q.yaw+Math.PI});
        models.set(q,image);
      }
      return models.get(q);
    });
    driver.act({...w,ships},h);
  }});
  return hands?{act(w,h){
    delayed.act(w,h);
    if(w.t%5<.16)h.cmd.strafe=Math.floor(w.t/5)%2?1:-1;
  }}:delayed;
}

function screen(h,T,team){
  const D=dist(h,T)||1,nx=(T.x-h.x)/D,ny=(T.y-h.y)/D;
  const crosses=(s,p)=>{
    const x=p.x-h.x,y=p.y-h.y,along=x*nx+y*ny;
    return along>0&&along<D&&Math.abs(x*ny-y*nx)<s.d.radius;
  };
  let moving=false;
  for(const o of team){
    if(o===T)continue;
    if(crosses(o,o))return 2;
    if(o.mark&&!o.mark.body&&crosses(o,o.mark))moving=true;
  }
  return moving?1:0;
}

export function sit(seed,c={},stride=0,observe=null){
  process.env.JOB='sit';
  const S=scene(seed,'bastion','new'),{w,J}=S,h=w.hero;
  if(c.fullGun)h.gun.dmg*=2;
  const targets=mainScene(seed,'bastion','new').J.stops.map(({x,y})=>({x,y}));
  const b=c.stock?S.b:shoulder({hatches:targets,edge:c.edge??0,fast:c.fast,split:c.split});
  S.b=b;
  const player=pilot(S,c.pilot??'behind',c),frames=[];
  const m={seed,fire:0,fireBack:0,fireFront:0,armed:0,armedBack:0,armedFront:0,oa:0,ov:0,go:0,ar:0,rv:0,rg:0,
    guns:0,gunDistance:0,firstFire:null,firstHit:null,firstDeath:null,rearHits:0,frontHits:0,hits:0,toward:0,opener:0};
  const ranges=[],actual=[];
  let targeted=null;
  while(w.t<(c.limit??150)&&h.alive){
    S.land();
    const team=foes(w);
    if(w.tick%15===0||!targeted?.alive)targeted=team.reduce((a,z)=>!a||dist(z,h)<dist(a,h)?z:a,null);
    player.act(w,h);
    b.act(w,team);
    if(c.mute)for(const s of team)s.cmd.fire=false;
    if(observe)observe(w,team);
    const fire=w.shots,id=w.shotId,events=w.events.length;
    if(w.tick%5===0){
      for(const T of team){
        const D=dist(h,T)||1;
        if(D>55||Math.abs(wrap(h.yaw-headingOf(T.x-h.x,T.y-h.y)))>.21||!clearLine(w,h,T))continue;
        const q=nose(T),front=(q.x*(h.x-T.x)+q.y*(h.y-T.y))/D;
        const covered=screen(h,T,team);
        m.oa++;if(covered===2)m.ov++;if(covered)m.go++;
        if(front<0){m.ar++;if(covered===2)m.rv++;if(covered)m.rg++;}
      }
      if(stride&&w.tick%stride===0)frames.push({t:w.t,s:w.ships.filter(s=>s.alive).map(s=>[s.id,s.x,s.y,s.yaw,s.side])});
    }
    step(w);
    const closest=foes(w).sort((a,b)=>dist(a,h)-dist(b,h))[0];
    const angle=T=>{const n=nose(T);return ((h.x-T.x)*n.x+(h.y-T.y)*n.y)/(dist(h,T)||1);};
    if(h.cmd.fire&&closest){
      const front=angle(closest);m.fire++;m.fireBack+=+(front<0);m.fireFront+=+(front>Math.SQRT1_2);ranges.push(dist(h,closest));
    }
    for(const q of fire)if(q.id>=id){
      if(q.by===h&&targeted){
        const x=angle(targeted);m.armed++;m.armedBack+=+(x<0);m.armedFront+=+(x>Math.SQRT1_2);actual.push(dist(h,targeted));
      }else if(q.by!==h){m.guns++;m.gunDistance+=dist(h,q.by);m.firstFire??=w.t;}
    }
    for(let j=events;j<w.events.length;j++){
      const e=w.events[j];
      if(e.e==='hit'&&e.id===0)m.firstHit??=w.t;
      if(e.e==='kill'&&e.id>0)m.firstDeath??=w.t;
      if(e.e==='hit'&&e.by===0&&e.dmg===h.gun.dmg){
        const q=w.ships.find(q=>q.id===e.id);
        if(q.side!==1)continue;
        const dir=angle(q);m.hits++;m.rearHits+=+(dir<0);m.frontHits+=+(dir>Math.SQRT1_2);
      }
    }
    if(J.tick())break;
  }
  const med=a=>a.sort((x,y)=>x-y)[a.length>>1]??null;
  const row={...m,gunDamage:h.gun.dmg,range:med(ranges),round:med(actual),ok:+!!J.done,died:+!h.alive,t:w.t,taken:h.taken,hull:h.hull,got:J.stops[0].got,landed:S.landed,
    kills:w.ships.filter(s=>s.side===1&&!s.alive).length};
  return stride?{row,frames}:row;
}
if(process.argv[1]?.endsWith('sit.mjs')){
  const [name,start,n,params,extra='{}']=process.argv.slice(2);
  const base=+start,count=+n,plan=JSON.parse(params),common=JSON.parse(extra);
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,plan,common},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');
  let header;
  for(const [variant,pc] of Object.entries(plan)){
    const rows=[];
    for(let i=0;i<count;i++){
      const z={variant,...sit(base+i,{...common,...pc})},keys=Object.keys(z).join(',');
      if(!header){fs.writeSync(file,keys+'\n');header=keys;}
      if(keys!==header)throw Error('Changed fields');
      fs.writeSync(file,Object.values(z).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');
      rows.push(z);
    }
    const sum=k=>rows.reduce((s,v)=>s+v[k],0);
    console.log(variant,'done',sum('ok'),'dead',sum('died'),'hurt',(sum('taken')/count).toFixed(1),'behind',(sum('armedBack')/sum('armed')).toFixed(2),'screen',(sum('rv')/sum('ar')).toFixed(2),'shots',sum('guns'),'hits/min',(60*sum('hits')/sum('t')).toFixed(1),'kills/min',(60*sum('kills')/sum('t')).toFixed(2));
  }
  fs.closeSync(file);
}

