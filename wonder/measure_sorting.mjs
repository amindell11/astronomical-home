// Sorting measure: player absent, perceived hero pinned to self (as in the pre-notice sheets).
// Usage: node wonder/measure_sorting.mjs <r11|new|new:mind|new:help> <N> <seed0> [out.json]
import fs from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import ordinaryR11 from './brains/ordinary_r11.mjs';
import ordinary from './brains/ordinary.mjs';
const [which = 'new', N = 8, seed0 = 36501, outFile] = process.argv.slice(2);
const mk = () => which === 'r11' ? ordinaryR11('shoal-day') : ordinary('shoal-day', { mind: which.includes('mind') || which.includes('help'), help: which.includes('help') });
const rows = [];
for (let i = 0; i < +N; i++) {
  const w = createWorld({ seed: +seed0 + i, density: 0.35, team: { faction: 'shoal', minions: 4, rivals: 0 }, range: 30 });
  const brain = mk();
  w.hero.x = 400; w.hero.y = 400; w.hero.hull = 1e6;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  brain.act(w, foes(w));
  const S = brain.state, d0 = S.wrecks.map(v => dist(v, S.pile));
  let d20 = null; const maxD = [...d0];
  while (w.t < 30) {
    for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
    w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    S.wrecks.forEach((v, j) => { maxD[j] = Math.max(maxD[j], dist(v, S.pile)); });
    if (d20 === null && w.t >= 20) d20 = S.wrecks.map(v => dist(v, S.pile));
  }
  const d30 = S.wrecks.map(v => dist(v, S.pile));
  const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
  rows.push({ seed: +seed0 + i, closed30: +(mean(d0) - mean(d30)).toFixed(2), closed20to30: +(mean(d20) - mean(d30)).toFixed(2), sorted: d30.filter(d => d < 7).length, escaped: maxD.filter((m, j) => m - d0[j] > 10).length, d0: d0.map(x => +x.toFixed(1)), d30: d30.map(x => +x.toFixed(1)) });
  console.log(`${which} seed ${+seed0 + i} closed30 ${rows.at(-1).closed30} closed20-30 ${rows.at(-1).closed20to30} sorted ${rows.at(-1).sorted}/3 escaped ${rows.at(-1).escaped}`);
}
const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
console.log(`${which} MEAN closed30 ${mean(rows.map(r => r.closed30)).toFixed(2)} closed20-30 ${mean(rows.map(r => r.closed20to30)).toFixed(2)} sorted ${mean(rows.map(r => r.sorted)).toFixed(2)} escaped ${mean(rows.map(r => r.escaped)).toFixed(2)}`);
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ which, seeds: `${seed0}-${+seed0 + +N - 1}`, rows }, null, 1));
