// Round 7 Dev Probe 4 (DEV SEEDS ONLY 630001..630016, n=16, NEVER SCORED):
// Checks Question 2 candidates on unconfounded plain26 (best10 + typical) endless 180 s!
import { createWorld, step, foes, dist } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { pct } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 630001 + i);
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runEndlessPlain(seeds, cfg, handName, maxT = 180) {
  let w1_90 = 0, w2_90 = 0, w3_90 = 0, w2_180 = 0, w3_180 = 0, a90 = 0, a180 = 0, bnk = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalDev('shoal', cfg), h = w.hero;
    const p = brush(late(ring26(w, { hands: HANDS[handName], side: 'plain', pull: 0 })), 5);
    let m90 = 0, m180 = 0, ok90 = false;
    while (w.t < maxT && h.alive) {
      more(); p.act(w, h); b.act(w, foes(w)); step(w);
      for (const s of foes(w)) {
        const nw = s.welds?.length ?? 0;
        if (w.t <= 90 && nw > m90) m90 = nw;
        if (nw > m180) m180 = nw;
      }
      if (!ok90 && w.t >= 90) ok90 = true;
    }
    if (m90 >= 1) w1_90++; if (m90 >= 2) w2_90++; if (m90 >= 3) w3_90++;
    if (m180 >= 2) w2_180++; if (m180 >= 3) w3_180++;
    if (ok90 || (h.alive && w.t >= 90)) a90++;
    if (h.alive) a180++;
    bnk += b.stats().bankedHulls;
  }
  const n = seeds.length;
  return { w1_90: pct(w1_90, n), w2_90: pct(w2_90, n), w3_90: pct(w3_90, n), w2_180: pct(w2_180, n), w3_180: pct(w3_180, n), a90: pct(a90, n), a180: pct(a180, n), bnk: +(bnk / n).toFixed(1) };
}

console.log('=== DEV PROBE Q2-PLAIN26 (630001..630016, n=16, friends+bump+heals+soft) ===');
for (const [name, cfg] of [
  ['baseline',       { stayMode: 'baseline' }],
  ['home_and_greed', { stayMode: 'home_and_greed', rHome: 48 }],
  ['hag_bank035',    { stayMode: 'home_and_greed', rHome: 48, bankScale: 0.35 }],
  ['no_bank',        { allowBank: false }],
]) {
  const b10 = runEndlessPlain(SEEDS, cfg, 'best10', 180);
  const typ = runEndlessPlain(SEEDS, cfg, 'typical', 180);
  console.log(`${name.padEnd(15)} | plain_b10 a90/180=${b10.a90}/${b10.a180}% 1/2/3@90=${b10.w1_90}/${b10.w2_90}/${b10.w3_90}% 2/3@180=${b10.w2_180}/${b10.w3_180}% bnk=${b10.bnk} | plain_typ a90=${typ.a90}% 1/2/3@90=${typ.w1_90}/${typ.w2_90}/${typ.w3_90}% 2/3@180=${typ.w2_180}/${typ.w3_180}%`);
}
