// Dev-only diagnostic on seeds 620001..620024 (NEVER used for final scoring!)
// 1) Inspect why 1v4 kite49 finishes or stalls at 90 s on Round 5 shoal (noHelp)
// 2) Quick dev check of deleting theft on steal_wreck vs drop_loot_and_run
import { createWorld, step, foes, dist, tether, dash, clamp } from '../../petri/core.mjs';
import ablate from '../../lead/neon5/shoal_ablate.mjs';
import { getR5Player, flyTo } from '../r5_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 620001 + i);

console.log('=== 1. Diagnosing 1v4 kite49 90s outcomes on dev seeds 620001..620024 ===');
let cleared = 0, bankedOut = 0, stalled = 0, died = 0;
const stallReasons = { unladenOnly: 0, hasLaden: 0, activeHullsLeft: 0, farFromPile: 0 };
const samples = [];

for (const seed of SEEDS) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = ablate('shoal', { noHelp: true });
  const p = getR5Player('kite49', b);
  while (w.t < 90 && w.hero.alive && foes(w).length) {
    p.act(w, w.hero);
    b.act(w, foes(w));
    step(w);
  }
  const left = foes(w);
  const st = b.stats();
  if (!w.hero.alive) { died++; continue; }
  if (!left.length) {
    if (st.bankedShips > 0) bankedOut++; else cleared++;
    continue;
  }
  stalled++;
  const nwList = left.map(s => s.welds?.length ?? 0);
  const hasLaden = nwList.some(n => n > 0);
  const activeHulls = st.hulls.filter(c => c.alive && (c.armed || !c.sorted)).length;
  const minDPile = Math.min(...left.map(s => dist(s, st.pile)));
  const minDHero = Math.min(...left.map(s => dist(s, w.hero)));
  if (hasLaden) stallReasons.hasLaden++; else stallReasons.unladenOnly++;
  if (activeHulls > 0) stallReasons.activeHullsLeft++;
  if (minDPile > 25) stallReasons.farFromPile++;
  if (samples.length < 10) {
    samples.push({
      seed,
      nLeft: left.length,
      welds: nwList,
      hp: left.map(s => +((s.hull + s.shield) / (s.d.hull + s.d.shield)).toFixed(2)),
      dPile: left.map(s => +dist(s, st.pile).toFixed(1)),
      dHero: left.map(s => +dist(s, w.hero).toFixed(1)),
      activeHulls,
      sorted: st.sortedDerelicts,
      banked: st.bankedShips,
      host: st.hostility,
      packHarm: st.packHarm,
    });
  }
}

console.log({ n: SEEDS.length, cleared, bankedOut, stalled, died, stallReasons });
for (const x of samples) console.log(JSON.stringify(x));
