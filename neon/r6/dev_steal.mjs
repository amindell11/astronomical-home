import { createWorld, step, foes } from '../../petri/core.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';
import { getR5Player } from '../r5_harness.mjs';
const SEEDS = Array.from({ length: 16 }, (_, i) => 620001 + i);
for (const pil of ['steal_wreck', 'drop_loot_and_run']) {
  let alive = 0, dmg = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {}), p = getR5Player(pil, b);
    while (w.t < 45 && w.hero.alive && foes(w).length) { p.act(w, w.hero); b.act(w, foes(w)); step(w); }
    if (w.hero.alive) alive++;
    dmg += w.hero.taken;
  }
  console.log(pil.padEnd(18), `alive=${alive}/16 (${(100 * alive / 16).toFixed(1)}%) dmg=${(dmg / 16).toFixed(1)}`);
}
