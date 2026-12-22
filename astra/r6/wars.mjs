import {step,dist,DT} from '../../petri/core.mjs';
import {flyFlares} from '../../opus/brains/veil.mjs';
import {arena} from './arena.mjs';
import {open} from './writers.mjs';
import {costs,countDamage,verify,cause,physics} from './damage.mjs';
import {pathToFileURL} from 'node:url';

const names={1:'v',3:'b',4:'s'};
const opposing=(a,b)=>names[a]&&names[b]&&a!==b;
export function battle(seed,mid,use=null,seconds=180,stride=0,kind='old'){
  const A=arena(seed,mid),{w,B,S,V}=A;
  physics(w,kind);
  const sky=use?.(A),frames=[];
  const z={seed,hit:0,first:null,source:null,victim:null,sv:0,bs:0,bv:0,svGun:0,bsGun:0,bvGun:0,
    gun:0,gunFirst:null,gunSource:null,ram:0,hits:0,gunHits:0,damage:0,meetings:0,last:null,span:0,
    bLoss:0,sLoss:0,vLoss:0,bShots:0,sShots:0,vShots:0,late:0,home:0,peakContacts:0,until:null,crewKill:0,...costs(['s','v','b'])};
  const ends=[];
  for(let k=0;k<Math.round(seconds/DT);k++){
    const e0=w.events.length,seq=w.shotId,bullets=w.shots;
    if(sky)sky.act();else A.oldAct();
    if(sky&&k%5===0)for(const s of w.ships)if(s.alive&&names[s.side]){
      const size=sky.contacts(s).filter(p=>p.visible).length;
      if(size>z.peakContacts)z.peakContacts=size;
    }
    w.hero.cmd={thrust:0,strafe:0,yaw:0,fire:false};
    if(sky)sky.step();else step(w);
    flyFlares(w);
    for(const b of bullets)if(b.id>=seq&&names[b.by.side])z[names[b.by.side]+'Shots']++;
    for(let j=e0;j<w.events.length;j++){
      countDamage(w,j,z,names);
      const e=w.events[j],a=w.ships[e.by],b=w.ships[e.id];
      if(e.e==='beam'&&b&&names[b.side])z[names[b.side]+'Shots']++;
      if(!a||!b||!opposing(a.side,b.side))continue;
      if(e.e==='kill')z.crewKill++;
      if(e.e!=='hit')continue;
      const pair=[names[a.side],names[b.side]].sort().join('');
      if(!z.hit){z.hit=1;z.first=w.t;z.source=a.side;z.victim=b.side;}
      if(z.last===null||w.t-z.last>10+1e-8)z.meetings++;
      z[pair]=1;z.hits++;z.last=w.t;z.damage+=e.dmg;
      if(w.t>90+1e-8)z.late=1;
      if(cause(w,e)==='Gun'){
        z[pair+'Gun']=1;z.gun=1;z.gunHits++;z.gunFirst??=w.t;z.gunSource??=a.side;
      }else z.ram++;
    }
    if(stride&&k%stride===0)frames.push({t:w.t,ships:w.ships.filter(o=>o.alive).map(o=>[o.id,o.side,o.x,o.y,o.yaw,o.d.radius]),shots:w.shots.map(q=>[q.x,q.y,q.by.side]),tow:w.tethers.map(r=>[r.a.id,r.b.id])});
    if(k%50===49)ends.push([w.t,z.hits,z.crewKill]);
  }
  z.span=z.hit?z.last-z.first:0;
  z.home=A.midHulks.filter(o=>dist(o,A.C.shoal)<12).length;
  z.bLoss=B.filter(o=>!o.alive).length;z.sLoss=S.filter(o=>!o.alive).length;z.vLoss=V.filter(o=>!o.alive).length;
  for(const k of ['b','s','v'])verify(z,k,z[k+'Loss']);
  z.until=ends.length;
  return stride?{seed,mid,frames,row:z,corners:A.C}:z;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const [name,b,n,mode='old',raw='1,0,2',length='180',kind='old']=process.argv.slice(2),base=+b,count=+n;
  const create=mode==='old'?null:(await import('./crews.mjs')).wire;
  const modes=raw.split(',').map(Number);
  const file=open(name,base,count,modes,{mode,seconds:+length,kind});
  for(let i=0;i<count;i++){
    const summaries=[];
    for(const mid of modes){
      const r=battle(base+i,mid,create?A=>create(A,mode):null,+length,0,kind);
      file.append({variant:['empty','wanted','unwanted'][mid],...r});summaries.push([r.hit,r.sv,r.gun,r.bLoss,r.sLoss,r.vLoss].join('/'));
    }
    console.log(base+i,...summaries);
  }
  file.close();
}
