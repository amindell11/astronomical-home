// "Got out" was counted 30 u past the pylon, on the Veil's side. Are you alive 10 and 20 s after the pylon falls? The game's own 240 pylon. Every way but hush sees rocks (Opus's planner). quiet: sideways, not burning while watched. Ways to leave: on (straight past), side, home (back round and away), hush (sideways 1.2 s, then engine off and drift).
import fs from 'node:fs'; import os from 'node:os'; try{os.setPriority(process.pid,10);}catch{}
import {run} from './run.mjs';
const [base,n,tag]=process.argv.slice(2),F=`after_${tag}_${base}.jsonl`;
if(fs.existsSync(F))throw Error('exists '+F);
for(let i=0;i<+n;i++)for(const hands of ['typical','best10'])for(const [arm,o] of Object.entries({alone:{layout:'base'},both:{}}))for(const leave of ['on','side','home','quiet','hush']){
  const r=run(+base+i,{hands,hp:240,pilot:'around',layout:'rear',distance:85,cap:60,leave,...o});
  fs.appendFileSync(F,JSON.stringify({arm,leave,hands,...r})+'\n');
}
