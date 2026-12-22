import fs from 'node:fs';
import {breach} from './breach.mjs';
import {repair} from './fetch.mjs';

function replay(name,variant,seed,simulate,step){
  const {plan,common}=JSON.parse(fs.readFileSync(name+'.json'));
  const c={...common,...plan[variant]};
  const clip=simulate(seed,c,step);
  const [title,...raw]=fs.readFileSync(name+'.csv','utf8').trim().split(/\r?\n/);
  const saved=raw.find(z=>z.startsWith(variant+','+seed+',')).split(',');
  title.split(',').forEach((k,i)=>{
    if(!i)return;
    const a=clip.row[k],s=saved[i];
    if(a==null&&s===''||Number.isNaN(a)&&s==='NaN')return;
    if(!(Math.abs(a-Number(s))<.00000051))throw Error(name+' '+k+' '+s+' '+a);
  });
  for(const f of clip.frames){
    f.s=f.s.map(s=>s.slice(0,6));
    f.rope=f.rope.map(r=>r.slice(0,2));
  }
  return {frames:clip.frames,row:clip.row,seed};
}
const shots={};
for(const k of ['plug','loose','sham','straight','turn','corner','around','noFetch']){
  const name=['plug','loose','noFetch'].includes(k)?'engines':'laser';
  shots[k]=replay(name,'late_'+k,438501,breach,2);
}
const fetch={};
for(const [k,n,kind] of [['original','free40','pilot'],['charged','cost40','pilot'],['shoal','return40','shoal'],['live','return40','live'],['drift','return40','drift'],['never','free40','noHelpThrow']]){
  fetch[k]=replay(n,kind,438401,repair,6);
}
const fmt=(k,v)=>typeof v==='number'?+v.toFixed(3):v;
fs.writeFileSync('routes.json',JSON.stringify({shots,fetch},fmt));
console.log('Every sampled trajectory matches its source row.');
