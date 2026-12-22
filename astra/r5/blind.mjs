import fs from 'node:fs';
import {rng} from '../../petri/core.mjs';
import {straight} from './straight.mjs';

const cases=[],chosen=[0,0],labels=[],c={fan:'tail',along:true,future:1.5,reach:1.5,motion:1.5,hold:true,follow:true,duration:15};
const run=[];
for(let seed=435401;seed<=435528;seed++){
  const {row,frames,angle}=straight(seed,c,5);
  const f=frames[31];
  if(Math.abs(f.t-3.10)>.001)throw Error('sample');
  const [id,x,y]=f.s[0],D=Math.hypot(x,y);
  const possible=(row.first<0||row.first>f.t)&&Math.abs(D-25)<.01;
  const bounce=row.firstBounce>f.t&&row.firstBounce<=f.t+.800001;
  run.push({...row,D,possible:+possible,soon:+bounce});
  if(!possible||chosen[+bounce]>=6)continue;
  const u=Math.cos(angle),v=Math.sin(angle);
  const state=f.s.map(([id,x,y,a,r,vx,vy])=>[id,-u*x-v*y,v*x-u*y,-u*-Math.sin(a)-v*Math.cos(a),v*-Math.sin(a)-u*Math.cos(a),r]);
  cases.push({state,seed,bounce});chosen[+bounce]++;
}
if(Math.min(...chosen)<6)throw Error('Insufficient cases '+chosen);
const r=rng(435401);
for(let i=cases.length-1;i>0;i--){
  const k=Math.floor(r()*(i+1));
  [cases[i],cases[k]]=[cases[k],cases[i]];
}
fs.writeFileSync('blind-still.json',JSON.stringify(cases.map(q=>q.state)));
fs.writeFileSync('blind-key.json',JSON.stringify(cases.map(({seed,bounce})=>({seed,bounce})),null,2));
const header=Object.keys(run[0]);
fs.writeFileSync('opportunity.csv',[header.join(','),...run.map(row=>header.map(k=>row[k]??'').join(','))].join('\n')+'\n');
console.log('eligible',run.filter(z=>z.possible).length,'of',run.length);

