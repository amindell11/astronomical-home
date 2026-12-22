import { DT, SIGHT, clearLine, dist } from '../petri/core.mjs';

// The sight flag lasts five ticks. Drop any intervening sample occluded at capture time.
export function trimSample(w,s) {
  const frame=s.seen.at(-1);
  if(!frame||Math.abs(frame.t-w.t+DT)>1e-6)return;
  if(dist(s,frame)>=SIGHT||!clearLine(w,s,frame)) {
    s.seen.pop();s.seesFoe=false;
  }
}

