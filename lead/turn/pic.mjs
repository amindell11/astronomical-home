// Where are the guards, with nobody noticed behind them and with someone noticed? Same 48 maps, same pilot, Veil never fire in either.
import fs from 'node:fs'; import {run} from './run.mjs';
const out=[];
for(let s=460001;s<=460048;s++)for(const [arm,o] of Object.entries({ghost:{truce:true,mute:true},mute:{mute:true}})){
  const r=run(s,{hands:'typical',hp:720,pilot:'around',layout:'rear',distance:85,cap:90,...o},50);
  out.push({s,arm,side:r.row.side,out:r.row.out,frames:r.frames});
}
fs.writeFileSync('pic_frames.json',JSON.stringify(out));
const f=out[0].frames; console.log(out.length,f.length,JSON.stringify(f[8]).slice(0,900));
