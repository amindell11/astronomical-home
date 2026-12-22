import {createWorld,makeShip,dist,step,rocksNear,headingOf,rng,DT} from '../../petri/core.mjs';
import {defaults,live,prepare,finish} from './yard.mjs';
import {make} from './shield.mjs';
import {light} from './rays.mjs';
import {sample} from './run.mjs';

function field(seed,c){
  const w=createWorld({seed,density:c.density,team:{faction:'bastion',minions:c.N-1,rivals:1},aimLoose:c.aimLoose,hullsStopShots:true});
  if(!c.center){
    const offset={x:154,y:182},near=rocksNear(w,offset,155);
    const cells=new Map();
    for(let x=-7;x<=7;x++)for(let y=-7;y<=7;y++)cells.set(x+','+y,[]);
    for(const k of near){
      const q={x:k.x-offset.x,y:k.y-offset.y,r:k.r};
      cells.get(Math.floor(q.x/14)+','+Math.floor(q.y/14))?.push(q);
    }
    w.cells=cells;
  }
  w.piers=rocksNear(w,{x:0,y:0},42);
  w.config=c;w.hatches=[];w.captain=w.ships[1];
  const h=w.hero;h.cloaked=true;h.x=-68;h.y=-66;
  w.briefing={...w.briefing,t:-1e4};
  const b=w.captain,rand=rng(seed*659+1);
  b.x=0;b.y=0;
  for(let i=1;rocksNear(w,b,b.d.radius+.02).length;i++){
    const a=2.4*i;b.x=.36*Math.sqrt(i)*Math.cos(a);b.y=.36*Math.sqrt(i)*Math.sin(a);
    if(i>4000)throw Error('No berth');
  }
  b.ward=true;b.loose=true;b.fixture=true;b.rank='disabled';b.side=2;
  b.d={...b.d,shield:0,hull:160};b.hull=160;b.shield=0;
  const placed=[b];
  for(const s of w.ships.slice(2)){
    let tries=0;
    do{
      const a=2*Math.PI*rand(),r=6+8*rand();
      s.x=b.x+r*Math.cos(a);s.y=b.y+r*Math.sin(a);
      if(++tries>200)throw Error('No clear formation');
    }while(rocksNear(w,s,s.d.radius+.1).length||placed.some(o=>dist(o,s)<s.d.radius+o.d.radius+.2));
    s.yaw=headingOf(b.x-s.x,b.y-s.y);placed.push(s);
  }
  w.cargo={seen:[]};w.more=()=>{};
  w.log={falls:0,wards:0,kills:0,arrivals:0,shotsOnTow:0};w.losses=[];
  w.metrics={blue:{shots:0,hullShots:0,gunX:0,gunY:0}};
  return w;
}

function route(o,q,k,r){
  const dx=q.x-o.x,dy=q.y-o.y,t=Math.max(0,Math.min(1,((k.x-o.x)*dx+(k.y-o.y)*dy)/(dx*dx+dy*dy||1)));
  return Math.hypot(k.x-o.x-dx*t,k.y-o.y-dy*t)>k.r+r;
}
function spots(w,c){
  const b=w.captain,R=b.d.radius,P=w.piers,grid=c.grid??.5;
  const result=[];
  for(const [i,p] of P.entries()){
    if(p.r<2.55)continue;
    let best=Infinity,point=null;
    for(let y=p.y-26+grid;y<p.y;y+=grid){
      if(Math.abs(y-b.y)>Math.min(28,best))continue;
      for(let x=p.x-p.r;x<=p.x+p.r;x+=grid){
        const q={x,y,d:b.d},distance=dist(b,q);
        if(distance>=best||distance>28||dist(p,q)<R+p.r)continue;
        if(light(w,q,[p])>=.1||P.some(k=>dist(q,k)<R+k.r))continue;
        best=distance;point=q;
      }
    }
    if(point)result.push({i,x:point.x,y:point.y,d:best,clear:P.every(o=>route(b,point,o,R))});
  }
  return result.sort((x,y)=>x.d-y.d);
}
function darkest(w,b){
  let D=1,index=-1;
  for(const [i,p] of w.piers.entries()){
    const f=light(w,b,[p]);
    if(f<D){D=f;index=i;}
  }
  return {D,index};
}
export function natural(seed,options={},save=0){
  const c={...defaults,after:24,...options},w=field(seed,c),b=w.captain,mind=make(c);
  const points=spots(w,c),q0={x:b.x,y:b.y},frames=[];
  const start=light(w,b,w.piers),first=points[0],row={seed,start,lit:+(start>=.1),rockCount:w.piers.length,
    possible:+!!first,near:first?.d,route:+!!first?.clear,closest:first?.i,x0:b.x,y0:b.y};
  let obs=0,covered=0,solar=0,shield=0,touch=0,firstArrival=-1,push=0;
  for(let k=0;k<Math.round(c.after/DT)&&b.alive;k++){
    if(save&&k%save===0)frames.push(sample(w,k*DT,c));
    const pre=prepare(w,c,(w,team)=>mind.act(w,team));
    step(w);finish(w,pre,c);
    const lightNow=light(w,b,w.piers),all=live(w);
    if(firstArrival<0&&lightNow<.1)firstArrival=w.t;
    if(w.t>=c.after-3){obs++;covered+=+(lightNow<.1);solar+=lightNow;shield+=light(w,b,[...w.piers,...all]);}
    if(all.some(s=>dist(b,s)<s.d.radius+b.d.radius+.04))touch+=DT;
    if(all.some(s=>s.mark?.body===b))push+=DT;
  }
  const end=darkest(w,b);
  const stable=obs>=149&&covered/obs>.95&&b.alive;
  Object.assign(row,{alive:+b.alive,stable:+stable,firstArrival,closestEnd:end.index,
    same:+(stable&&end.index===first?.i&&end.D<.1),one:+(stable&&end.D<.1),
    shield:obs?shield/obs:1,solar:obs?solar/obs:1,x:b.x,y:b.y,moved:dist(q0,b),touch,push});
  return save?{seed,c,row,frames,rocks:w.piers,points}:row;
}

