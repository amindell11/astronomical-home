import {DT,step,dist,clamp,aimYaw} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {light} from '../r4/rays.mjs';
import {plan,settle,capture} from './sector.mjs';
import {wall} from './wall.mjs';
import {rig,controls} from './raid.mjs';
import {batch} from './batch.mjs';

const deck={x:0,y:0,d:{radius:1.6}};
const distance=s=>Math.hypot(s.x-clamp(s.x,-6,6),s.y);
export function repair(seed,options={},stride=0){
  const c={move:'throw',half:false,noS:true,seconds:40,...options};
  const A=c.player?rig(seed,c):wall(seed,c),w=A.w,p=w.prize,h=w.hero;
  const act=c.player?controls(A,c):null;
  const patches=A.deck.map(q=>({...q,d:{radius:0}}));
  const frames=[];
  p.vx=c.drift??0;p.vy=c.outward??0;
  const z={seed,lost:null,left:0,retaken:0,first:null,delay:null,releases:0,returns:0,everStill:0,firstStill:null,
    shadeEnd:0,endSecond:0,stable:0,atPeg:0,other:0,anyStable:0,anyAgain:0,past:0,path:0,path10:0,x:0,y:0,speed:0,offset:0,
    dark:0,low:0,rest:0,crewEarly:0,crewLate:0,lateShade:0,pursuers:0,maxFar:0,far10:0,depart:null,back:null,delayHome:null,
    gotThere:0,followed:0,plan:0,homePlan:0,shove:0,bring:0,pushedBack:0,pile:0,ropes:0,dead:0,shooters:0,livePilot:0,
    threw:0,wrong:0,playerOut:0,pilotDied:0,seconds:0,damage:0,shots:0,everClose:0,closed:0,originalGap:0,anyMate:0};
  let loss=0,cover=0,quiet=0,still=0,absent=0,back=0,off=false;
  let cast=false,contact=false;
  const starts=1-light(w,deck,[p]);
  if(starts<.5)throw Error('No initial plug');
  const n=Math.round(c.seconds/DT);
  for(let k=0;k<n;k++){
    if(act&&h.alive){
      if(c.flee&&w.t>=(c.clean?1.1:1.4)-1e-8){
        drive(h,0,19);
        h.cmd={thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe),yaw:aimYaw(h,0),fire:false};
      }else act(k,z.seconds>=8);
    }
    if(stride&&k%stride===0)frames.push({...capture(A),shade:1-light(w,deck,[p])});
    const prev=Math.hypot(p.x,p.y-4);
    plan(A);
    if(c.silence)for(const s of A.both)s.cmd.fire=false;
    step(w);settle(A);
    if(act&&h.alive){
      if(dist(h,deck)<7&&z.seconds<8)z.seconds+=DT;
      const away=c.flee?h.y>50:h.y<=-35&&z.seconds>=8;
      if(away||w.tick===1300){z.playerOut=+away;h.alive=false;h.cloaked=true;}
    }
    if(act&&w.events.slice(A.prior.n).some(e=>e.e==='kill'&&e.id===h.id))z.pilotDied=1;
    if(w.trawl.reason==='throw')cast=true;
    const group=A.B.filter(s=>s.alive),far=group.filter(o=>distance(o)>10),near=group.filter(o=>distance(o)<=8);
    const speed=Math.hypot(p.vx,p.vy),offset=Math.hypot(p.x,p.y-4),path=Math.hypot(p.x-A.prior.x,p.y-A.prior.y);
    const aim=group.filter(s=>s.mark?.body===p),touch=aim.filter(s=>dist(s,p)<s.d.radius+p.d.radius+.055);
    const shade=1-light(w,deck,[p]),inPlace=shade>=.5;
    const any=patches.some(r=>1-light(w,r,[p])>=.5);
    if(k<500){
      z.crewEarly+=near.length*DT/10;z.maxFar=Math.max(z.maxFar,far.length);
      z.far10+=far.length*DT;
      z.pursuers+=far.filter(o=>o.mark?.body===p).length*DT;
    }
    z.offset=Math.max(z.offset,offset);z.path+=path;
    if(k>=n-500){
      z.crewLate+=near.length*DT/10;z.path10+=path;
      z.lateShade+=(1-light(w,deck,[p,...group,...A.S.filter(o=>o.alive)]))*DT/10;
    }
    if(inPlace)z.dark+=DT;
    if(speed<1)z.rest+=DT;
    if(shade<.1)z.low+=DT;
    if(w.tethers.some(r=>r.b===p&&r.a.side===3))z.ropes+=DT;
    if(far.length&&aim.some(q=>distance(q)>10))z.followed=1;
    z.plan+=aim.length*DT;
    z.homePlan+=aim.filter(o=>Math.abs(o.mark.x)<=6&&o.mark.y>0&&o.mark.y<=26).length*DT;
    if(z.depart===null){
      absent=far.length>=2?absent+1:0;
      if(absent>=25)z.depart=w.t-.5;
    }else if(z.back===null){
      back=near.length>=3?back+1:0;
      if(back>=50){z.back=w.t-1;z.delayHome=z.back-z.depart;}
    }
    if(!inPlace){
      loss++;cover=0;quiet=0;
      if(!off&&loss>=25){
        off=true;z.left=1;z.lost??=w.t-.5;z.releases++;
      }
    }else{
      cover++;loss=0;
      quiet=speed<1?quiet+1:0;
      if(off&&cover>=50){
        off=false;z.retaken=1;z.returns++;
        if(z.first===null){z.first=w.t-1;z.delay=z.first-z.lost;}
        if(contact)z.pushedBack=1;
      }
      if(z.left&&quiet>=150){z.everStill=1;z.firstStill??=w.t-3;}
    }
    if(z.left){
      if(any)z.anyAgain=1;
      if(inPlace&&Math.abs(p.y-4)<1.6)z.everClose=1;
      if(touch.length){
        contact=true;z.gotThere=1;z.shove+=DT;
        if(prev>offset)z.bring+=prev-offset;
      }
      if(group.some(o=>Math.abs(o.x)<o.d.radius&&o.y>0&&o.y<12))z.anyMate+=DT;
    }
    still=any&&speed<1?still+1:0;
    if(k===n-1){
      z.shadeEnd=shade;z.closed=+inPlace;z.endSecond=+(cover>=50);
      z.stable=+(quiet>=150);z.anyStable=+(still>=150);
      z.other=+(still>=150&&quiet<150);
      z.atPeg=+(offset<1.6);z.past=+(p.y<=0||p.y>=26);
      z.originalGap=+(p.y>0&&p.y<9&&Math.abs(p.x)<p.d.radius);
    }
  }
  z.dead=A.B.filter(s=>!s.alive).length;z.shooters=A.stats.sShots;
  z.pile=+(A.current==='pile');z.x=p.x;z.y=p.y;z.speed=Math.hypot(p.vx,p.vy);
  z.livePilot=+(c.player&&!z.pilotDied);z.threw=+(cast&&w.trawl.id===p.id);
  z.wrong=+(w.trawl.id!=null&&w.trawl.id!==p.id);z.damage=h.taken;z.shots=A.stats.hShots;
  if(z.shots||z.retaken>z.left||z.stable>z.endSecond)throw Error('Repair measurement');
  return stride?{seed,c,row:z,frames,deck:A.deck,losses:A.losses}:z;
}
if(process.argv[1]?.endsWith('fetch.mjs'))batch(repair,['left','retaken','stable','anyStable','path10','dead']);
