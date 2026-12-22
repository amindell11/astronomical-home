// Third switch: a guard may only raise its gun because of the enemy it's aiming at.
import fs from 'node:fs'; import os from 'node:os'; try{os.setPriority(process.pid,10);}catch{}
import {run} from './run.mjs';
const [base,n,tag]=process.argv.slice(2),F=`own_${tag}_${base}.jsonl`;
if(fs.existsSync(F))throw Error('exists '+F);
const arms=tag==='parity'?{both:{},alone:{layout:'base'}}:{own:{own:true},ownmute:{own:true,mute:true},both:{},mute:{mute:true},ghost:{truce:true,mute:true}};
for(let i=0;i<+n;i++)for(const hands of ['typical','best10'])for(const hp of tag==='score'?[720]:[480,720])for(const [arm,o] of Object.entries(arms)){
  const r=run(+base+i,{hands,hp,pilot:'around',layout:'rear',distance:85,cap:90,...o});
  fs.appendFileSync(F,JSON.stringify({arm,hands,hp,...r})+'\n');
}
