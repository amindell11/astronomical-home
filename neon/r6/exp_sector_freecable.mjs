// Supplement to Block E (same seeds 625001..625048, n=48): Astra's freeCable:true arm
// (lets Bastion shove w.prize even while a Shoal tether is attached!) + war control (today vs today).
import fs from 'node:fs';
import { run } from '../../astra/r5/sector.mjs';
import { pct, mean } from './stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 625001 + i);
const summarize = rows => {
  const n = rows.length, cnt = fn => rows.filter(fn).length;
  return {
    n, endPile: cnt(r => r.end === 'pile'), endShade: cnt(r => r.end === 'shade'),
    endLost: cnt(r => r.end === 'lost'), endNone: cnt(r => r.end === 'none'),
    firstPile: cnt(r => r.first === 'pile'), firstShade: cnt(r => r.first === 'shade'),
    pilePct: pct(cnt(r => r.end === 'pile'), n), shadePct: pct(cnt(r => r.end === 'shade'), n),
    lostPct: pct(cnt(r => r.end === 'lost'), n),
    meanSwaps: mean(rows.map(r => r.swaps)), meanPullS: mean(rows.map(r => r.pull)),
    meanPushS: mean(rows.map(r => r.push)), meanOverlapS: mean(rows.map(r => r.overlap)),
    meanPileT: mean(rows.map(r => r.sT)), meanShadeT: mean(rows.map(r => r.bT)),
    meanBDead: mean(rows.map(r => r.bDead)), meanSDead: mean(rows.map(r => r.sDead)),
  };
};
const out = {};
for (const [name, opts] of [
  ['both_quiet_freeCable', { mode: 'both', quiet: true, freeCable: true, seconds: 60 }],
  ['both_live_freeCable', { mode: 'both', quiet: false, freeCable: true, seconds: 60 }],
  ['ctrl_war_today', { mode: 'war', quiet: false, seconds: 60 }],
]) {
  out[name] = summarize(SEEDS.map(sd => run(sd, opts)));
  console.log(name.padEnd(22), JSON.stringify(out[name]));
}
fs.writeFileSync(new URL('./blockE_supp.json', import.meta.url), JSON.stringify({ seeds: '625001..625048', ...out }, null, 2));
