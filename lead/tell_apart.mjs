// Can you tell factions apart by motion alone? Same hulls and guns for all, so only the flying differs. Writes one feature vector per fight.
import { createWorld, step, foes, over, dist } from '../petri/core.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import today from '../petri/brains/today.mjs'; import moments from './brains/moments.mjs'; import { calfOf } from './brains/calf.mjs'; import { writeFileSync } from 'node:fs';
const [set, kind, N = 14] = process.argv.slice(2), rows = [], bin = (v, lo, hi, n) => Math.max(0, Math.min(n - 1, Math.floor((v - lo) / (hi - lo) * n))); let line = `${set} ${kind}`.padEnd(17);
for (const b of ['circle', 'rush', 'kite', 'cover', 'slash']) { let win = 0;
  for (let i = 201; i < 201 + +N; i++) { const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 4, rivals: 1 } }), brain = set === 'today' ? today(kind) : set === 'both' ? moments(kind, { base: kind }) : moments(kind, { only: set === 'moments' ? undefined : set }), bot = BOTS[b]();
    const A = new Float64Array(49), B = new Float64Array(49), C = new Float64Array(8), D = new Float64Array(8); let na = 0, nb = 0, nc = 0;
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); const h = w.hero, T = foes(w), c = calfOf(T);
      if (w.tick % 5 === 0) { const v = Math.hypot(h.vx, h.vy) || 1, ux = h.vx / v, uy = h.vy / v;
        for (const o of T) { const x = o.x - h.x, y = o.y - h.y; A[bin(x * ux + y * uy, -40, 40, 7) * 7 + bin(Math.abs(x * uy - y * ux), 0, 40, 7)]++; na++; C[bin(Math.hypot(x, y), 0, 56, 8)]++; let m = 99; for (const q of T) if (q !== o) m = Math.min(m, dist(q, o)); if (m < 99) { D[bin(m, 0, 32, 8)]++; nc++; } }
        if (c.s && T.length > 1) { const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1; for (const o of T) if (o !== c.s) { const x = o.x - h.x, y = o.y - h.y; B[bin((x * dx + y * dy) / L / L, -1, 2.5, 7) * 7 + bin(Math.abs(x * dy - y * dx) / L / L, 0, 1.75, 7)]++; nb++; } } }
      step(w); }
    if (w.hero.alive && over(w)) win++;
    rows.push({ kind, bot: b, seed: i, f: [...A].map(x => x / (na || 1)).concat([...B].map(x => x / (nb || 1)), [...C].map(x => x / (na || 1)), [...D].map(x => x / (nc || 1))) }); }
  line += `${b} ${(100 * win / N).toFixed(0).padStart(3)}% | `; }
console.log(line); writeFileSync(`out/tell_${set}_${kind}.json`, JSON.stringify(rows));
