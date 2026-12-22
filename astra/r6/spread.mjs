import {DT,clamp,dist} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {blocked,add} from '../r4/rays.mjs';
import {scene} from './point.mjs';
import {visible} from './job.mjs';
import {open} from './writers.mjs';
import {costs,countDamage,verify} from './damage.mjs';

const names={0:'p',1:'b'};
const ranges=['early','first','later'];
const measures=['L','R','Lc','Rc','Ln','Rn','Lpath','Rpath','Llane','Rlane','center','span','x','depth','centralBodies','away','pushing'];
function inspect(A){
  const {w,B,deck}=A,p=w.prize,h=w.hero,crew=B.filter(s=>s.alive);
  const shade=deck.map(pt=>{
    const l={x:pt.x,y:0,nx:0,ny:1,L:26,slope:settings.cloud,skin:settings.skin};
    const a=p.alive?blocked(l,p):0,b=crew.reduce((v,q)=>add(v,blocked(l,q),l),a);
    const total=Math.min(.9,b);
    return {total,extra:total-Math.min(.9,a)};
  });
  const m=(a,b,k)=>shade.slice(a,b).reduce((v,u)=>v+u[k],0)/(b-a);
  const group=(u,s)=>s.y>0&&s.y<26&&Math.min(Math.abs(s.x-5.4*u),Math.abs(s.x-4.2*u))<s.d.radius;
  const width=crew.map(q=>q.x);
  const lane=sign=>+[...crew,...(p.alive?[p]:[])].some(q=>Math.hypot(q.x-sign*5.4,q.y-clamp(q.y,0,26))<q.d.radius+1.2);
  const screen=sign=>+!visible(w,h,{x:sign*5.4,y:0,r:1.2});
  return [m(0,2,'total'),m(8,10,'total'),m(0,2,'extra'),m(8,10,'extra'),
    crew.filter(q=>group(-1,q)).length,crew.filter(q=>group(1,q)).length,screen(-1),screen(1),lane(-1),lane(1),
    m(2,8,'total'),Math.max(...width)-Math.min(...width),width.reduce((a,b)=>a+b,0)/4,
    crew.reduce((a,b)=>a+b.y,0)/4,crew.filter(s=>Math.abs(s.x)<=3.6&&s.y>0&&s.y<26).length,
    crew.filter(s=>s.y<=0||s.y>=26).length,crew.filter(s=>s.mark?.body===p).length];
}
function one(seed,c){
  const {A,sky,act}=scene(seed,{range:24,fixed:true,hold:5,lifetime:'flight',...c});
  const {w,B}=A,z={seed,alive5:0,damage:0,...costs(['b','p'])};
  if(c.fixed)w.prize.loose=false;
  if(c.gone)w.prize.alive=false;
  const sums=ranges.map(()=>new Float64Array(measures.length)),n=[0,0,0];
  for(let k=0;k<450&&w.hero.alive;k++){
    act(k);sky.act();
    if(!c.live)for(const s of B)s.cmd.fire=false;
    const i=k<125?0:k<250?1:2,metrics=inspect(A);
    metrics.forEach((v,j)=>sums[i][j]+=v);n[i]++;
    const before=w.events.length;
    sky.step();
    for(let j=before;j<w.events.length;j++)countDamage(w,j,z,names);
    if(w.tick===250)z.alive5=+w.hero.alive;
  }
  verify(z,'p',+!w.hero.alive);verify(z,'b',B.filter(s=>!s.alive).length);
  ranges.forEach((name,i)=>{z[name+'Time']=n[i]*DT;measures.forEach((q,j)=>z[name+q]=n[i]?sums[i][j]/n[i]:null);});
  z.damage=w.hero.taken;
  return z;
}
const [name='wings',start='446001',n='48',probe='normal']=process.argv.slice(2),base=+start,count=+n;
const arms=probe==='prop'?{fixedLeft:{fixed:true},fixedRight:{fixed:true,mirror:true},fixedAway:{fixed:true,away:true},goneLeft:{gone:true},goneRight:{gone:true,mirror:true},goneAway:{gone:true,away:true}}:{left:{},right:{mirror:true},away:{away:true},oldLeft:{lifetime:false},oldRight:{lifetime:false,mirror:true},
  oldAway:{lifetime:false,away:true},wrongLeft:{wrong:true},wrongRight:{wrong:true,mirror:true},liveLeft:{live:true},liveRight:{live:true,mirror:true}};
const file=open(name,base,count,arms);
for(let i=0;i<count;i++){
  for(const [variant,c]of Object.entries(arms))file.append({variant,...one(base+i,c)});
  if(i%8===7)console.log(base+i);
}
file.close();
