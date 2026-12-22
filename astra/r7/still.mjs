import {DT,dist,clearLine} from '../../petri/core.mjs';
import {inCone,flyFlares} from '../../opus/brains/veil4.mjs';
import {step} from '../r6/shot-step.mjs';
import {costs,countDamage,verify} from '../r6/damage.mjs';
import {open} from '../r6/writers.mjs';
import {arrange} from './layout.mjs';

const mapping={1:'b',3:'e'};
function watch(seed,d,cap){
  const a=arrange(seed,{empty:true,distance:d}),{w,B,E,g,sky}=a;
  const z={seed,first:null,firstCross:null,firstExternal:null,at40:0,cross40:0,gun40:0,trigger40:0,
    firstB:0,firstV:0,beforeV:0,beforeB:0,fire:0,other:0,rock:0,external:0,war:0,
    ...costs(['b','e'])};
  const places={spot:[0,g.y-7],exit:[0,-35],way:[0,-23],left:[-12,-15],right:[12,-15],pylon:[0,g.y]};
  const clocks={};
  for(const [k,[x,y]]of Object.entries(places)){
    clocks[k]={p:{x,y},streak:0};z[k]=0;z[k+'Seen']=0;z[k+'Start']=null;z[k+'Early']=0;z[k+'Reach']=0;z[k+'Weapon']=0;z[k+'WeaponFirst']=null;z[k+'EarlyWeapon']=0;
  }
  for(const k of [10,20,40,90])for(const key of ['b','v','hp','pair','external'])z[key+k]=null;
  for(let k=0;k<Math.round(cap/DT);k++){
    sky.act();
    const seq=w.shotId,bullets=w.shots,start=w.events.length;
    if(k<2000){
      const active=E.filter(s=>s.alive);
      for(const [tag,m]of Object.entries(clocks)){
        const visible=active.filter(s=>dist(m.p,s)<70&&clearLine(w,s,m.p));
        if(visible.length)z[tag+'Reach']+=DT;
        const seen=visible.some(s=>inCone(s,m.p));
        if(visible.some(s=>inCone(s,m.p)&&dist(s,m.p)<.95*s.gun.range)){
          z[tag+'Weapon']+=DT;z[tag+'WeaponFirst']??=w.t;
          if(w.t>=2&&w.t<8)z[tag+'EarlyWeapon']+=DT;
        }
        m.streak=seen?m.streak+1:0;
        if(seen){
          z[tag]+=DT;
          if(m.streak>=15){
            z[tag+'Seen']=1;
            z[tag+'Start']??=Math.max(0,w.t-.28);
            if(w.t>=2.28-1e-7&&w.t<8)z[tag+'Early']=1;
          }
        }
      }
    }
    step(w,g);sky.observe();flyFlares(w);
    for(const b of bullets)if(b.id>=seq&&k<2000)z.trigger40++;
    for(let j=start;j<w.events.length;j++){
      const e=w.events[j],q=w.ships[e.id],s=w.ships[e.by];
      countDamage(w,j,z,mapping);
      if(e.e==='beam'&&k<2000)z.trigger40++;
      if(e.e!=='hit')continue;
      if(!s){z.rock+=e.dmg;continue;}
      if(k<2000)z.gun40++;
      if(q===g.body){
        z.external+=e.dmg;z.firstExternal??=w.t;
        if(k<2000)z.at40=1;
        z.first??=w.t;
      }else if(!q.fixture&&q.side!==s.side){
        if(!z.war){z.firstCross=w.t;z[s.side===1?'firstB':'firstV']=1;}
        z.war=1;z.first??=w.t;
        if(k<2000){z.cross40=1;z.at40=1;z[s.side===1?'beforeB':'beforeV']+=e.dmg;}
        z.fire+=e.dmg;
      }else z.other+=e.dmg;
    }
    const at=w.tick/50;
    if([10,20,40,90].includes(at)){
      z['b'+at]=B.filter(s=>s.alive).length;z['v'+at]=E.filter(s=>s.alive).length;
      z['hp'+at]=Math.max(0,g.body.hull);z['pair'+at]=z.war;z['external'+at]=z.external;
    }
  }
  verify(z,'b',B.filter(s=>!s.alive).length);verify(z,'e',E.filter(s=>!s.alive).length);
  return z;
}
const [name,b,n,dd,lim='40']=process.argv.slice(2),base=+b,count=+n,cap=+lim;
const ds=dd.split(',').map(Number);const file=open(name,base,count,ds,{cap});
for(let i=0;i<count;i++){
  for(const d of ds)file.append({variant:'d'+d,...watch(base+i,d,cap)});
  console.log(base+i);
}
file.close();
