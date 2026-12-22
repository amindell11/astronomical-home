// Bonus Round 5 check (fresh seeds 49601..49632, 32 seeds, 45 s):
// "Let them have it and get away": on shoal_trophy (your drifting cyan ship on the field),
// what happens if you do NOT fight for your old hull (quiet_pass vs slow_approach vs deny_tow)?
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 32 }, (_, i) => 49601 + i);
const POLICIES = ['quiet_pass', 'leave_on_warn', 'quiet_intrude'];
const out = { block: 'R5-bonus_trophy_peace', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, results: {} };

for (const pol of POLICIES) {
  let hit = 0, alive = 0, boltedTrophy = 0, bankedTrophy = 0, dmgSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoal('shoal_trophy');
    const p = getR5Player(pol, b);
    let evIdx = 0, foeShotDmg = 0;
    while (w.t < 45 && w.hero.alive) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      for (; evIdx < w.events.length; evIdx++) {
        const ev = w.events[evIdx];
        if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
      }
    }
    const st = b.stats();
    if (foeShotDmg > 1) hit++;
    if (w.hero.alive) alive++;
    if (st.playerCorpseWelded) boltedTrophy++;
    if (st.playerCorpseBanked) bankedTrophy++;
    dmgSum += foeShotDmg;
  }
  const N = SEEDS.length;
  out.results[pol] = {
    n: N,
    hitPct: +(100 * hit / N).toFixed(1),
    alivePct: +(100 * alive / N).toFixed(1),
    boltedTrophyPct: +(100 * boltedTrophy / N).toFixed(1),
    bankedTrophyPct: +(100 * bankedTrophy / N).toFixed(1),
    meanDmg: +(dmgSum / N).toFixed(1),
  };
  console.log(`shoal_trophy | ${pol.padEnd(14)} | hit=${out.results[pol].hitPct}% alive=${out.results[pol].alivePct}% dmg=${out.results[pol].meanDmg} | boltedTrophy=${out.results[pol].boltedTrophyPct}% bankedTrophy=${out.results[pol].bankedTrophyPct}%`);
}
writeFileSync('neon/r5_trophy_peace.json', JSON.stringify(out, null, 2));
