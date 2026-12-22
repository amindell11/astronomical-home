import fs from 'node:fs';
import {run} from './sector.mjs';
import {straight} from './straight.mjs';

function archive(key){
  const manifest=JSON.parse(fs.readFileSync(key+'.json','utf8'));
  const [header,...raw]=fs.readFileSync(key+'.csv','utf8').trim().split(/\r?\n/);
  const names=header.split(',');
  const rows=raw.map(line=>Object.fromEntries(line.split(',').map((v,i)=>[names[i],v===''?null:Number.isFinite(+v)?+v:v])));
  return {manifest,rows};
}
function check(g,arm,row){
  const z=g.rows.find(r=>r.variant===arm&&r.seed===row.seed&&(r.reverse==null||r.reverse===row.reverse));
  if(!z)throw Error(arm+' not recorded');
  for(const [k,v] of Object.entries(z)){
    if(k==='variant'||v==null)continue;
    if(typeof v==='number'?!(Math.abs(v-row[k])<.00000051):v!==row[k])throw Error(arm+' '+k+' '+v+' '+row[k]);
  }
}
const g=archive('direct'),h=archive('rivals'),story={gates:{},sector:{}};
for(const [key,o] of Object.entries(g.manifest.plan)){
  if(!['old','lens','blind','power'].includes(key))continue;
  const clips=[];
  for(const reverse of [false,true]){
    const {frames,angle,row}=straight(435002,{...g.manifest.common,...o,reverse},5);
    check(g,key,row);
    const a=Math.cos(angle),b=Math.sin(angle);
    clips.push({row,frames:frames.map(f=>({t:f.t,s:f.s.map(([id,x,y,hd,r])=>[id,-a*x-b*y,b*x-a*y,a*Math.sin(hd)-b*Math.cos(hd),-b*Math.sin(hd)-a*Math.cos(hd),r])})),
      near:g.rows.filter(r=>r.reverse===+reverse&&r.variant===key).map(r=>r.closest)});
  }
  story.gates[key]=clips;
}
for(const [key,o] of Object.entries(h.manifest.plan)){
  const {seed,row,frames,losses,changes,rock,pile}=run(436003,{...h.manifest.common,...o},5);
  check(h,key,row);
  story.sector[key]={seed,row,rock,pile,losses,changes,frames:frames.map(f=>({t:f.t,owner:f.owner,
    s:f.s.map(q=>q.slice(0,6)),rope:f.rope.map(q=>q.slice(0,2)),hp:f.hp,shot:f.shot.map(q=>q.slice(0,2))}))};
}
fs.writeFileSync('story.json',JSON.stringify(story,(k,v)=>typeof v==='number'?+v.toFixed(4):v));
console.log('Verified both directions and every crew arm');

