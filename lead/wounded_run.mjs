import { createWorld, step, foes, over, dist, wrap, headingOf } from '../petri/core.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import wounded from './brains/wounded.mjs'; import { calfOf } from './brains/calf.mjs'; import { writeFileSync } from 'node:fs';
const [arg, N = 16] = process.argv.slice(2), ships = arg.split('-')[1], P = []; let line = arg.padEnd(16);
for (const b of ['circle', 'rush', 'kite', 'cover', 'slash']) { let win = 0, back = 0, hits = 0;
  for (let i = 101; i < 101 + +N; i++) { const w = createWorld({ seed: i, team: { faction: ships, minions: 4, rivals: 1 } }), brain = wounded(arg), bot = BOTS[b](); let ev = 0;
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); const h = w.hero, T = foes(w), c = calfOf(T);
      if (w.tick % 5 === 0 && c.s && T.length > 1) { const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1, ux = dx / L, uy = dy / L; if (L > 8) for (const o of T) if (o !== c.s) { const x = o.x - h.x, y = o.y - h.y; P.push([+((x * uy - y * ux) / L).toFixed(2), +((x * ux + y * uy) / L).toFixed(2)]); } }
      step(w); for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hit' && e.id === 0 && e.by > 0) { hits++; const s = w.ships[e.by]; if (Math.abs(wrap(headingOf(s.x - h.x, s.y - h.y) - h.yaw)) > Math.PI / 2) back++; } } }
    if (w.hero.alive && over(w)) win++; }
  line += `${b} ${(100 * win / N).toFixed(0).padStart(3)}% behind ${(100 * back / (hits || 1)).toFixed(0).padStart(2)}%  | `; }
console.log(line); writeFileSync(`out/w_${arg}.json`, JSON.stringify(P));
