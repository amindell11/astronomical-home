// Compute exact two-proportion 95% Newcombe-Wilson intervals for key Round 5 paired comparisons
import { readFileSync } from 'node:fs';

function wilson(k, n, z = 1.96) {
  const p = k / n;
  const d = 1 + (z * z) / n;
  const c = (p + (z * z) / (2 * n)) / d;
  const h = (z * Math.sqrt((p * (1 - p) + (z * z) / (4 * n)) / n)) / d;
  return [c - h, c + h];
}

function diffCI(k1, n1, k2, n2) {
  const p1 = k1 / n1, p2 = k2 / n2;
  const [l1, u1] = wilson(k1, n1);
  const [l2, u2] = wilson(k2, n2);
  const d = p1 - p2;
  const lo = d - Math.sqrt((p1 - l1) ** 2 + (u2 - p2) ** 2);
  const hi = d + Math.sqrt((u1 - p1) ** 2 + (p2 - l2) ** 2);
  return {
    p1: +(100 * p1).toFixed(1),
    p2: +(100 * p2).toFixed(1),
    diff: +(100 * d).toFixed(1),
    lo: +(100 * lo).toFixed(1),
    hi: +(100 * hi).toFixed(1),
  };
}

const b1 = JSON.parse(readFileSync('neon/r5_block1_endless.json', 'utf8'));
const b2 = JSON.parse(readFileSync('neon/r5_block2_nonwipe.json', 'utf8'));
const b3 = JSON.parse(readFileSync('neon/r5_block3_wholelife.json', 'utf8'));

const k = (pct, n) => Math.round((pct / 100) * n);
const n1 = b1.n, n2 = b2.n, n3c = 32;

console.log('=== KEY 95% NEWCOMBE-WILSON CIs ===');
const pairs = [
  ['B1 Endless 180s boss3 kite49: shoal vs r4_weld', k(b1.results.shoal.kite49.boss3_180Pct, n1), n1, k(b1.results.r4_weld.kite49.boss3_180Pct, n1), n1],
  ['B1 Endless 180s boss3 kite49: shoal vs shoal_nodock', k(b1.results.shoal.kite49.boss3_180Pct, n1), n1, k(b1.results.shoal_nodock.kite49.boss3_180Pct, n1), n1],
  ['B1 Endless 90s quiet_pass 0-dmg: shoal vs today', k(b1.results.shoal.quiet_pass.zeroDmg90Pct, n1), n1, k(b1.results.today.quiet_pass.zeroDmg90Pct, n1), n1],
  ['B2 Non-wipe quiet_pass hit%: shoal vs today', k(b2.results.shoal.quiet_pass.hitPct, n2), n2, k(b2.results.today.quiet_pass.hitPct, n2), n2],
  ['B2 Non-wipe leave_on_warn hit%: shoal vs today', k(b2.results.shoal.leave_on_warn.hitPct, n2), n2, k(b2.results.today.leave_on_warn.hitPct, n2), n2],
  ['B2 Non-wipe trade_help alive%: shoal vs quiet_intrude', k(b2.results.shoal.trade_help.alivePct, n2), n2, k(b2.results.shoal.quiet_intrude.alivePct, n2), n2],
  ['B2 Non-wipe shove_help alive%: shoal vs quiet_intrude', k(b2.results.shoal.shove_help.alivePct, n2), n2, k(b2.results.shoal.quiet_intrude.alivePct, n2), n2],
  ['B2 Non-wipe drop_loot_and_run esc%: shoal vs steal_wreck', k(b2.results.shoal.drop_loot_and_run.esc65Pct, n2), n2, k(b2.results.shoal.steal_wreck.esc65Pct, n2), n2],
  ['B2 Non-wipe drop_loot_and_run esc%: shoal vs today', k(b2.results.shoal.drop_loot_and_run.esc65Pct, n2), n2, k(b2.results.today.drop_loot_and_run.esc65Pct, n2), n2],
  ['B2 Break feed_and_run esc%: shoal vs just_run', k(b2.results.shoal.feed_and_run.esc65Pct, n2), n2, k(b2.results.shoal.just_run.esc65Pct, n2), n2],
  ['B3 1v4 kite49 died%: shoal_trophy vs shoal', k(b3.combat.shoal_trophy.kite49.diedPct, n3c), n3c, k(b3.combat.shoal.kite49.diedPct, n3c), n3c],
  ['B3 1v4 kite49 cleared%: shoal_trophy vs today', k(b3.combat.shoal_trophy.kite49.clearedPct, n3c), n3c, k(b3.combat.today.kite49.clearedPct, n3c), n3c],
  ['B3 1v4 kite49 bankExit%: shoal vs shoal_nodock', k(b3.combat.shoal.kite49.bankExitPct, n3c), n3c, k(b3.combat.shoal_nodock.kite49.bankExitPct, n3c), n3c],
];
for (const [label, k1, m1, k2, m2] of pairs) {
  const r = diffCI(k1, m1, k2, m2);
  console.log(`${label.padEnd(56)} | ${r.p1}% vs ${r.p2}% | diff ${r.diff >= 0 ? '+' : ''}${r.diff} [${r.lo}, ${r.hi}]`);
}
