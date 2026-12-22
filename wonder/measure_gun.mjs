// Gun check in the lead's shape: can an armed pilot just shoot a minding squad?
// Usage: node wonder/measure_gun.mjs <faction> <today|r12|stare> <N> <seed0> [out.json]
import fs from 'node:fs';
import { createWorld, step, foes } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
import ordinaryR12 from './brains/ordinary_r12.mjs';
import today from '../petri/brains/today.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
const [f = 'shoal', arm = 'stare', N = 12, s0 = 610201, outFile] = process.argv.slice(2);
const mk = () => arm === 'today' ? today(f) : arm === 'r12' ? ordinaryR12(f + '-day', { mind: true }) : ordinary(f + '-day', { mind: true });
const result = {};
for (const p of ['kite49', 'flank_behind', 'rush', 'circle']) {
  let c = 0, d = 0, t = 0, dmg = 0, kills = 0;
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +s0 + i, density: 0.35, team: { faction: f, minions: 3, rivals: 1 } });
    const b = mk(), h = getR3Player(p, b), n0 = foes(w).length;
    while (w.t < 90 && w.hero.alive && foes(w).length) { h.act(w, w.hero); b.act(w, foes(w)); step(w); }
    d += !w.hero.alive; c += w.hero.alive && !foes(w).length; t += w.t; dmg += w.hero.taken; kills += n0 - foes(w).length;
  }
  result[p] = { clears: c, dies: d, t: +(t / +N).toFixed(1), dmg: +(dmg / +N).toFixed(0), kills: +(kills / +N).toFixed(2) };
  console.log(f.padEnd(8), arm.padEnd(6), p.padEnd(13), `clears ${Math.round(100 * c / +N)}%  dies ${Math.round(100 * d / +N)}%  ${(t / +N).toFixed(0)} s  damage ${(dmg / +N).toFixed(0)}  kills ${(kills / +N).toFixed(2)}`);
}
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ faction: f, arm, seeds: `${s0}-${+s0 + +N - 1}`, result }, null, 1));
