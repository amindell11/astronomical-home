// Round 7 Dev Probe 1 (DEV SEEDS ONLY 630001..630016, n=16, NEVER SCORED):
// Explores pure-want mechanisms for Question 2 ("What would make them keep wearing instead of leaving?
// Whatever you try, the 49 u stalemate mustn't come back.") under friends=game, bump=game, heals=all, soft.
import { createWorld, step, foes, dist } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { getR5Player } from '../r5_harness.mjs';
import { pct, mean } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 630001 + i);
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runEndless(seeds, cfg, pilName, maxT = 180) {
  let w1_90 = 0, w2_90 = 0, w3_90 = 0, w2_180 = 0, w3_180 = 0, alive90 = 0, alive180 = 0, totBank = 0, farN = 0, totN = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalDev('shoal', cfg), h = w.hero;
    const p = pilName === 'kite49' ? brush(late(getR5Player('kite49', b)), 5) : brush(late(ring26(w, { hands: HANDS[pilName] })), 5);
    let m90 = 0, m180 = 0, a90 = false;
    while (w.t < maxT && h.alive) {
      more(); p.act(w, h); b.act(w, foes(w)); step(w);
      for (const s of foes(w)) {
        const nw = s.welds?.length ?? 0;
        if (w.t <= 90 && nw > m90) m90 = nw;
        if (nw > m180) m180 = nw;
      }
      if (!a90 && w.t >= 90) a90 = true;
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
    }
    if (m90 >= 1) w1_90++; if (m90 >= 2) w2_90++; if (m90 >= 3) w3_90++;
    if (m180 >= 2) w2_180++; if (m180 >= 3) w3_180++;
    if (a90 || (h.alive && w.t >= 90)) alive90++;
    if (h.alive) alive180++;
    totBank += b.stats().bankedHulls;
  }
  const n = seeds.length;
  return { w1_90: pct(w1_90, n), w2_90: pct(w2_90, n), w3_90: pct(w3_90, n), w2_180: pct(w2_180, n), w3_180: pct(w3_180, n), alive90: pct(alive90, n), alive180: pct(alive180, n), bnk: +(totBank / n).toFixed(1), far: +(100 * farN / Math.max(1, totN)).toFixed(1) };
}

function run1v4Kite(seeds, cfg) {
  let clr = 0, bank = 0, unf = 0, alive = 0, farN = 0, totN = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalDev('shoal', cfg), h = w.hero;
    const p = brush(late(getR5Player('kite49', b)), 5);
    while (w.t < 90 && h.alive && foes(w).length) {
      p.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
    }
    const st = b.stats();
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) bank++; else clr++; } else if (h.alive) unf++;
  }
  const n = seeds.length;
  return { clr: pct(clr, n), bank: pct(bank, n), unf: pct(unf, n), alive: pct(alive, n), far: +(100 * farN / Math.max(1, totN)).toFixed(1) };
}

console.log('=== DEV PROBE Q2 (630001..630016, n=16, friends+bump+heals+soft) ===');
for (const [name, cfg] of [
  ['baseline',       { stayMode: 'baseline' }],
  ['home_safe_48',   { stayMode: 'home_safe', rHome: 48 }],
  ['home_safe_58',   { stayMode: 'home_safe_58', rHome: 58 }],
  ['greed_only',     { stayMode: 'greed_only' }],
  ['home_and_greed', { stayMode: 'home_and_greed', rHome: 48 }],
  ['no_bank',        { allowBank: false }],
]) {
  const k4 = run1v4Kite(SEEDS, cfg);
  const eB = runEndless(SEEDS, cfg, 'best10', 180);
  const eK = runEndless(SEEDS, cfg, 'kite49', 180);
  console.log(`${name.padEnd(15)} | 1v4_k49 unf=${String(k4.unf).padStart(5)}% bnk=${String(k4.bank).padStart(5)}% clr=${String(k4.clr).padStart(5)}% >60u=${k4.far}% | end_b10 1/2/3@90=${eB.w1_90}/${eB.w2_90}/${eB.w3_90}% 2/3@180=${eB.w2_180}/${eB.w3_180}% | end_k49 1/2/3@90=${eK.w1_90}/${eK.w2_90}/${eK.w3_90}% 2/3@180=${eK.w2_180}/${eK.w3_180}% bnk=${eK.bnk}`);
}
