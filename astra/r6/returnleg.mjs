import {DT,aimYaw,clamp,dist,rng} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {scene} from './point.mjs';
import {capture} from '../r5/sector.mjs';
import {costs,countDamage,verify} from './damage.mjs';
import {open} from './writers.mjs';
import {pathToFileURL} from 'node:url';

const sides={1:'b',0:'p'};
function lane(q,x,r){
  return Math.hypot(q.x-x,q.y-clamp(q.y,0,9))<q.d.radius+r;
}
export function boomerang(seed,options={},stride=0){
  const c={range:24,lifetime:'flight',...options};
  const {A,sky}=scene(seed,c),{w,B}=A,h=w.hero;
  const aim=rng(seed*3967+317),X=c.center?0:seed%2===0?5.4:-5.4;
  const cleared=[...B];
  h.x=X+(rng(seed*9973+425)()-.5)*1.5;h.y=24;h.yaw=Math.PI;
  if(c.free)for(const b of B)b.alive=false;
  if(c.empty)w.prize.alive=false;
  const z={seed,inside:0,cross:null,x:null,wentThrough:0,entry:null,turn:null,outside:0,exit:null,exitTime:null,
    arrivedX:null,turnedSpeed:null,turnedAt:null,insideToOut:0,blockedAtTurn:0,unblocked:0,closed:0,closeAt:null,held:0,
    bumpIn:0,bumpBack:0,inSpeed:null,outSpeed:null,goBack:null,inbound:null,outbound:null,throughIn:null,
    outCap:null,overall:0,inDamage:0,holdDamage:0,outDamage:0,diedIn:0,diedHold:0,diedOut:0,
    shellMoved:0,guardLost:0,died:0,harm:0,shots:0,...costs(['p','b'])};
  let order={yaw:Math.PI,thrust:0,strafe:0},pending=[],streak=0,clear=0,phase=0;
  const frames=[];
  if(c.station){
    h.y=0;z.cross=0;z.entry=0;z.inside=1;z.turn=2;z.x=h.x;z.wentThrough=1;z.arrivedX=h.x;
  }
  for(let k=0;k<2000&&h.alive;k++){
    const returning=z.turn!==null&&w.t>=z.turn-1e-8;
    if(returning&&z.turnedAt===null){z.turnedAt=h.y;z.turnedSpeed=h.vy;}
    if(k%5===0){
      const v=returning?(c.slow?8:19):c.station?clamp(-h.y,-6,6):c.slow?clamp(.85*(-2.5-h.y),-8,8):
        z.inside?clamp(1.2*(-12-h.y),-16,16):clamp(1.25*(-12-h.y),-19,0);
      drive(h,clamp(1.6*(X-h.x),-15,15),v);
      pending.push({yaw:(returning?0:Math.PI)+aim.gauss()*Math.PI/36,due:k+15,
        thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe)});
    }
    if(pending[0]?.due<=k)order=pending.shift();
    h.cmd={thrust:order.thrust,strafe:k%250<8?(Math.floor(k/250)%2?1:-1):order.strafe,yaw:aimYaw(h,order.yaw),fire:false};
    sky.act();
    if(z.cross!==null&&c.remove)for(const q of B)q.alive=false;
    const crew=B.filter(q=>q.alive);
    for(const s of crew){
      if(c.mute)s.cmd.fire=false;
      if(z.cross!==null&&c.coast){s.cmd.thrust=0;s.cmd.strafe=0;}
    }
    if(stride&&k%stride===0)frames.push(capture(A));
    const py=h.y,px=h.x,pre=h.taken,first=w.events.length,shots=w.shots,seq=w.shotId;
    sky.step();
    for(const s of shots)if(s.by===h&&s.id>=seq)z.shots++;
    for(let j=first;j<w.events.length;j++)countDamage(w,j,z,sides);
    phase=returning?2:z.inside?1:0;
    z[['inDamage','holdDamage','outDamage'][phase]]+=h.taken-pre;
    if(!h.alive)z[['diedIn','diedHold','diedOut'][phase]]=1;
    if(crew.some(q=>dist(q,h)<q.d.radius+h.d.radius+.03)){
      if(returning)z.bumpBack=1;else if(!z.inside)z.bumpIn=1;
    }
    if(z.inbound===null&&py>8&&h.y<=8){z.inbound=w.t;z.inSpeed=-h.vy;}
    if(z.cross===null&&py>0&&h.y<=0){
      z.cross=w.t;z.x=px+(h.x-px)*py/(py-h.y);
      z.wentThrough=+(Math.abs(z.x-X)<=h.d.radius);
    }
    if(!z.inside&&h.alive&&h.y<=(c.slow?-1:-8)){
      z.inside=1;z.entry=w.t;z.arrivedX=h.x;z.turn=w.t+2;z.throughIn=w.t-z.inbound;
    }
    if(z.cross!==null&&!returning){
      const guard=crew.some(s=>lane(s,z.x,h.d.radius));
      const wreck=w.prize.alive&&lane(w.prize,z.x,h.d.radius);
      if(!guard&&!wreck)clear++;else clear=0;
      if(clear>=25)z.unblocked=1;
      if(z.unblocked&&guard){streak++;z.held+=DT;}else streak=0;
      if(streak>=25){z.closed=1;z.closeAt??=w.t-.5;}
      z.blockedAtTurn=+guard;
    }
    if(returning&&z.goBack===null&&py<-8&&h.y>=-8){z.goBack=w.t;z.outSpeed=h.vy;}
    if(returning&&z.outbound===null&&h.y>=8&&z.goBack!==null)z.outbound=w.t-z.goBack;
    if(returning&&h.alive&&h.y>=24){
      z.exit=w.t;z.exitTime=w.t-z.turn;z.outside=1;z.insideToOut=w.t-z.entry;break;
    }
  }
  z.overall=w.t;z.outCap=z.inside?Math.min(12,z.exitTime??12):null;
  z.guardLost=z.bGunDead+z.bHullDead+z.bRockDead+z.bWreckDead;
  z.died=+!h.alive;z.harm=h.taken;z.shellMoved=Math.hypot(w.prize.x,w.prize.y-4);
  if(z.shots)throw Error('Pilot fired');
  verify(z,'p',z.died);
  if(!c.remove&&!c.free)verify(z,'b',cleared.filter(q=>!q.alive).length);
  return stride?{seed,c,row:z,frames}:z;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name='returnLeg',base='446101',n='48',condition='fast']=process.argv.slice(2),count=+n;
  const variants={live:{},coast:{coast:true},removed:{remove:true},mute:{mute:true},drift:{mute:true,coast:true},
    gone:{mute:true,remove:true},empty:{free:true,empty:true},unpriced:{lifetime:false},bare:{free:true}};
  const arms={};
  for(const center of [false,true])for(const [mode,opt]of Object.entries(variants))arms[(center?'mid_':'end_')+mode]={center,station:condition==='station',slow:condition==='slow',...opt};
  const f=open(name,+base,count,arms);
  for(let i=0;i<count;i++){
    const start={};
    for(const [variant,c]of Object.entries(arms)){
      const z=boomerang(+base+i,c);
      const [area,mode]=variant.split('_');
      if(mode==='live')start[area]=z;
      if(['coast','removed','mute','drift','gone'].includes(mode)&&
         (z.cross!==start[area].cross||z.x!==start[area].x)&&!start[area].diedIn)
        throw Error('Approach diverged '+variant+' '+z.seed);
      f.append({variant,...z});
    }
    if(i%8===7)console.log(+base+i);
  }
  f.close();
}
