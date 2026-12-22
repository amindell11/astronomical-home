import { createWorld, step, foes, over } from '../petri/core.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import calf, { calfOf } from './brains/calf.mjs'; import { writeFileSync } from 'node:fs';
const [arg, weight, out] = process.argv.slice(2), P = [], strip = [];
for (const b of ['circle', 'slash', 'kite']) for (let i = 101; i <= 116; i++) {
  const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 4, rivals: 1 } }), brain = calf(arg, { weight: +weight }), bot = BOTS[b]();
  while (w.t < 60 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); const h = w.hero, T = foes(w), c = calfOf(T);
    if (w.tick % 5 === 0 && c.s && T.length > 1) { const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1, ux = dx / L, uy = dy / L;
      for (const o of T) if (o !== c.s) { const x = o.x - h.x, y = o.y - h.y; P.push([+(x * uy - y * ux).toFixed(1), +(x * ux + y * uy).toFixed(1), +L.toFixed(1)]); } }
    step(w); } }
writeFileSync(out, JSON.stringify(P)); console.log(arg, weight, P.length);
