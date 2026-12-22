// Attack probes: oblivious one-verb pilots against the whole-life builds that have landed.
// Usage: node wonder/measure_attack.mjs <neon|opus> <N> <seed0> [out.json]
import fs from 'node:fs';
import { createWorld, step, foes } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
import neonShoal from '../neon/brains/shoal.mjs';
import scrapWeld from '../neon/brains/scrap_weld.mjs';
import doubt from '../opus/brains/doubt.mjs';
import today from '../petri/brains/today.mjs';

const [who = 'neon', N = 8, seed0 = 610801, outFile] = process.argv.slice(2);
const arms = who === 'neon'
  ? [['shoal-mk5', () => neonShoal('shoal')], ['r4-weld', () => scrapWeld('weld')], ['today', () => today('shoal')]]
  : [['doubt-gaze-ahead', () => doubt('veil', { share: 'gaze', eyes: 'ahead' })], ['doubt-live-round', () => doubt('veil', { share: 'live', eyes: 'round' })], ['today', () => today('veil')]];
const pilots = who === 'neon' ? ['kite49', 'circle', 'rush'] : ['circle', 'rush', 'kite'];
const faction = who === 'neon' ? 'shoal' : 'veil';
const result = {};
for (const [aname, mk] of arms) for (const p of pilots) {
  let c = 0, d = 0, t = 0, dmg = 0, kills = 0;
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: who === 'opus' ? 0.6 : 0.35, aimLoose: 1.8, team: { faction, minions: 3, rivals: 1 } });
    const b = mk(), pilot = who === 'neon' ? getR3Player(p, b) : BOTS[p](), n0 = foes(w).length;
    while (w.t < 90 && w.hero.alive && foes(w).length) { pilot.act(w, w.hero); b.act(w, foes(w)); step(w); }
    d += !w.hero.alive; c += w.hero.alive && !foes(w).length; t += w.t; dmg += w.hero.taken; kills += n0 - foes(w).length;
  }
  result[aname + ':' + p] = { clears: c, dies: d, t: +(t / +N).toFixed(1), dmg: +(dmg / +N).toFixed(0), kills: +(kills / +N).toFixed(2) };
  console.log(`${who} ${aname.padEnd(17)} ${p.padEnd(8)} clears ${Math.round(100 * c / +N)}% dies ${Math.round(100 * d / +N)}% ${(t / +N).toFixed(0)}s dmg ${(dmg / +N).toFixed(0)} kills ${(kills / +N).toFixed(2)}`);
}
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ who, seeds: `${seed0}-${+seed0 + +N - 1}`, result }, null, 1));
