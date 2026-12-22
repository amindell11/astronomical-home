// Someone turns up behind Bastion and the guards come round the back. Is there an answer? stay: keep shooting from behind. switch: go round to the front once a guard shows on screen at the back. bites: leave when a guard shows at the back, wait 8 s out to the side, come back in. hush: the same, but it burns for 1.2 s and then drifts with the engine off and the gun quiet.
import fs from 'node:fs'; import os from 'node:os'; try{os.setPriority(process.pid,10);}catch{}
import {run} from './run.mjs';
const [base,n,tag]=process.argv.slice(2),F=`door_${tag}_${base}.jsonl`;
if(fs.existsSync(F))throw Error('exists '+F);
const who={alone:{layout:'base'},both:{},ghost:{truce:true,mute:true}},P={stay:['around'],bites8:['bites',8],bites15:['bites',15],spark20:['spark',20],spark40:['spark',40]};
for(let i=0;i<+n;i++)for(const hands of ['typical','best10'])for(const hp of [720])for(const [w,o] of Object.entries(who))for(const [p,pilot] of Object.entries(P)){
  const r=run(+base+i,{hands,hp,pilot:pilot[0],rested:pilot[1]??8,layout:'rear',distance:85,cap:120,...o});
  fs.appendFileSync(F,JSON.stringify({arm:w+' '+p,hands,hp,...r})+'\n');
}
