// Exact Lead `tell_apart.mjs` motion-only faction discriminability benchmark on 3 evolved MAP-Elites squads.
// IDENTICAL hulls and guns (`shoal`, 4 minions + 1 rival), seeds 201..214, all 5 Petri bots.
import { readFileSync, writeFileSync } from 'node:fs';
import { createWorld, step, foes, over, dist } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import { calfOf } from '../lead/brains/calf.mjs';
import { makeMpcGenomeBrain } from './common_mpc.mjs';

const noHarp = process.argv.includes('--noharp');
const val42 = JSON.parse(readFileSync(new URL('./val_mpc_42.json', import.meta.url), 'utf8'));
const ev = val42.evaluated;
const byKey = Object.fromEntries(ev.map(c => [c.key, c]));

// Pick 3 maximally separated viable cells across the (Crossfire x Range) map from evoSeed=42!
// (1) Close High-Crossfire Swarm/Pincer (high CF, low R)
// (2) Mid-Range Balanced / Harpoon Ambush
// (3) Far Low-Crossfire Standoff / Wall (low CF, high R, pure guns)
const sortedByCF = ev.slice().sort((a, b) => b.testAllCF - a.testAllCF);
const sortedByR = ev.slice().sort((a, b) => b.testAllRange - a.testAllRange);
const sortedByLowCF = ev.slice().sort((a, b) => a.testAllCF - b.testAllCF);

// Greedily pick 3 cells with maximum pairwise L2 distance in (testAllCF, testAllRange) among cells with meanTaken >= 80
const pool = ev.filter(c => c.meanTaken >= 75);
let bestTrio = [pool[0], pool[1], pool[2]], bestSpread = -1;
for (let i = 0; i < pool.length; i++) {
  for (let j = i + 1; j < pool.length; j++) {
    for (let k = j + 1; k < pool.length; k++) {
      const d = (a, b) => Math.hypot(a.testAllCF - b.testAllCF, a.testAllRange - b.testAllRange);
      const minPair = Math.min(d(pool[i], pool[j]), d(pool[j], pool[k]), d(pool[i], pool[k]));
      // Tie-break by higher average combat effectiveness
      const score = minPair + 0.001 * (pool[i].meanTaken + pool[j].meanTaken + pool[k].meanTaken);
      if (score > bestSpread) { bestSpread = score; bestTrio = [pool[i], pool[j], pool[k]]; }
    }
  }
}

console.log('Selected 3 QD squads on identical Shoal hulls (max spatial separation in player-glass map):');
const names = ['qd_a', 'qd_b', 'qd_c'];
bestTrio.forEach((c, i) => console.log(`  ${names[i]} = Cell (${c.key}) CF=${c.testAllCF} R=${c.testAllRange} harp=${c.hasHarpoon} meanTaken=${c.meanTaken}`));

const N = 14;
const bin = (v, lo, hi, n) => Math.max(0, Math.min(n - 1, Math.floor((v - lo) / (hi - lo) * n)));

const allRows = [];
for (let ti = 0; ti < 3; ti++) {
  const cell = bestTrio[ti];
  const kind = names[ti];
  let line = `qd ${kind}(${cell.key})`.padEnd(18);
  const rows = [];
  for (const b of ['circle', 'rush', 'kite', 'cover', 'slash']) {
    let win = 0;
    for (let i = 201; i < 201 + N; i++) {
      const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 4, rivals: 1 } });
      const brain = makeMpcGenomeBrain(cell.genome, { label: kind, fast: false, ablate: { noHarpoon: noHarp } });
      const bot = BOTS[b]();
      const A = new Float64Array(49), B = new Float64Array(49), C = new Float64Array(8), D = new Float64Array(8);
      let na = 0, nb = 0, nc = 0;
      while (w.t < 90 && !over(w)) {
        bot.act(w, w.hero); brain.act(w, foes(w));
        const h = w.hero, T = foes(w), c = calfOf(T);
        if (w.tick % 5 === 0) {
          const v = Math.hypot(h.vx, h.vy) || 1, ux = h.vx / v, uy = h.vy / v;
          for (const o of T) {
            const x = o.x - h.x, y = o.y - h.y;
            A[bin(x * ux + y * uy, -40, 40, 7) * 7 + bin(Math.abs(x * uy - y * ux), 0, 40, 7)]++; na++;
            C[bin(Math.hypot(x, y), 0, 56, 8)]++;
            let m = 99; for (const q of T) if (q !== o) m = Math.min(m, dist(q, o));
            if (m < 99) { D[bin(m, 0, 32, 8)]++; nc++; }
          }
          if (c.s && T.length > 1) {
            const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1;
            for (const o of T) if (o !== c.s) {
              const x = o.x - h.x, y = o.y - h.y;
              B[bin((x * dx + y * dy) / L / L, -1, 2.5, 7) * 7 + bin(Math.abs(x * dy - y * dx) / L / L, 0, 1.75, 7)]++; nb++;
            }
          }
        }
        step(w);
      }
      if (w.hero.alive && over(w)) win++;
      rows.push({
        kind, cellKey: cell.key, bot: b, seed: i,
        f: [...A].map(x => x / (na || 1)).concat([...B].map(x => x / (nb || 1)), [...C].map(x => x / (na || 1)), [...D].map(x => x / (nc || 1))),
      });
    }
    line += `${b} ${(100 * win / N).toFixed(0).padStart(3)}% | `;
  }
  console.log(line);
  allRows.push(...rows);
}

const outName = noHarp ? './tell_qd_noharp.json' : './tell_qd_all.json';
writeFileSync(new URL(outName, import.meta.url), JSON.stringify({
  noHarp,
  trio: bestTrio.map((c, i) => ({ name: names[i], key: c.key, cf: c.testAllCF, range: c.testAllRange, hasHarpoon: !noHarp && c.hasHarpoon })),
  rows: allRows,
}));
console.log('Saved neon/' + outName.slice(2));
