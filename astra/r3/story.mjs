import fs from 'node:fs';
import {rocksNear,createWorld} from '../../petri/core.mjs';
import {test} from './test.mjs';
import {repeat} from './repeat.mjs';
import {profile} from './shape.mjs';

function run(name,variant,seed,sign,retry){
  const {plan,common}=JSON.parse(fs.readFileSync(name+'.json'));
  const options={...common,...plan[variant],sign};
  const {c,row,frames,events,died}=(retry?repeat:test)(seed,options,retry?1:2);
  const [header,...rest]=fs.readFileSync(name+'.csv','utf8').trim().split(/\r?\n/);
  const raw=rest.find(x=>x.startsWith([variant,seed,sign,''].join(','))).split(',');
  header.split(',').forEach((k,i)=>{
    if(k==='variant'||!raw[i])return;
    if(!(Math.abs(row[k]-Number(raw[i]))<.00000051))throw Error(name+' '+variant+' '+k+' differs');
  });
  const rocks=rocksNear(createWorld({seed,density:c.density}),{x:0,y:0},65);
  const trace=frames.filter((f,i)=>{
    if(retry)return f.t<4||f.t<8&&i%5===0||i%20===0||i===frames.length-1;
    if(name==='berth')return f.t<2||f.t>18.8&&f.t<23||i%6===0||i===frames.length-1;
    if(name==='sling')return f.t<2||f.t>row.time-1&&f.t<row.time+3.5||i%10===0||i===frames.length-1;
    return f.t<4||f.t>60&&f.t<65||i%6===0||i===frames.length-1;
  });
  let sections;
  if(c.shape){const p=profile(c.shape);sections=(p.parts??[p]).map(x=>x.v);}
  return {seed,sign,port:c.port,row,frames:trace,rocks,died,sections,
    events:events.filter(e=>e.e!=='rim'||e.t<7||e.t>60&&e.t<67)};
}
const story={
  safe:run('berth','gold',429240,1,false),
  swept:run('berth','gold',429240,-1,false),
  away:run('read','late',423032,1,false),
  close:run('read','late',423032,-1,false),
  round:run('retries','headOnce',424041,-1,true),
  notch:run('retries','shapeOnce',424041,-1,true),
  north:run('sling','spin',429017,1,false),
  south:run('sling','spin',429017,-1,false)
};
fs.writeFileSync('story.json',JSON.stringify(story)+'\n');
const html=fs.readFileSync('replay.template','utf8').replace('__TRACE__',()=>JSON.stringify(story));
fs.writeFileSync('replay.html',html);
for(const [key,x] of Object.entries(story)){
  console.log(key,'matched',x.seed,x.frames.length,'frames',x.row.firstHit??x.row.firstAt,x.row.toHero??x.row.firstTurn);

}

