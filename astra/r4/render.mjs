import fs from 'node:fs';
const data=JSON.parse(fs.readFileSync('records.json'));
delete data.pasture;
for(const r of Object.values(data)){
  r.frames=r.frames.filter(f=>f.t>=-3);
  for(const f of r.frames)f.s=f.s.map(q=>q.map((v,i)=>[5,6,7,8,9,10,11,13,15,16].includes(i)?0:v).slice(0,15));
}
const sky=fs.readFileSync('sky.mjs','utf8').split('export function cast')[0].replace('export function','function');
const html=fs.readFileSync('replay.template','utf8').replace('__LIGHT__',()=>sky).replace('__DATA__',()=>JSON.stringify(data));
fs.writeFileSync('replay.html',html);

