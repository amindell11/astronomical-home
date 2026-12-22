// node measure_calf.mjs seeds arg weight bots minions
import { createWorld, step, foes, over, DT, dist } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import calf, { calfOf } from './brains/calf.mjs';
const [N = 12, arg = 'calf', weight = 0.5, bots = 'circle,kite,slash,rush', minions = 4] = process.argv.slice(2);
for (const b of bots.split(',')) {
  let win = 0, t = 0, on = 0, tot = 0, d = 0, before = 0, bn = 0, stolen = 0, aimed = 0, life = 0, ln = 0, taken = 0, clump = 0;
  for (let i = 1; i <= +N; i++) {
    const ships = arg.endsWith('bastion') || arg === 'control-bastion' ? 'bastion' : 'shoal';
    const w = createWorld({ seed: i, team: { faction: ships, minions: +minions, rivals: 1 } }), brain = calf(arg, { weight: +weight }), bot = BOTS[b](); let ev = 0; const since = new Map();
    while (w.t < 90 && !over(w)) {
      bot.act(w, w.hero); brain.act(w, foes(w)); const h = w.hero, T = foes(w), c = calfOf(T);
      const rest = T.filter(s => s !== c.s);
      if (c.s && rest.length) { tot++; const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1; let s = 0; for (const o of rest) { const al = ((o.x - h.x) * dx + (o.y - h.y) * dy) / L, off = Math.abs((o.x - h.x) * dy - (o.y - h.y) * dx) / L; if (al > 0 && al < L && off < 2) s = 1; } on += s;
        d += Math.hypot(rest.reduce((a, o) => a + o.x, 0) / rest.length - c.s.x, rest.reduce((a, o) => a + o.y, 0) / rest.length - c.s.y); if (!since.has(c.s.id)) since.set(c.s.id, w.t); }
      step(w);
      for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hit' && e.by === 0 && e.id) { if (c.s && rest.length) { aimed++; if (e.id !== c.s.id) stolen++; } } if (e.e === 'kill' && since.has(e.id)) { life += w.t - since.get(e.id); ln++; } }
    }
    if (w.hero.alive && over(w)) win++; t += w.t; taken += w.hero.taken;
  }
  console.log(`${arg.padEnd(16)} w${weight} ${b.padEnd(7)} win ${(100 * win / N).toFixed(0).padStart(3)}% t ${(t / N).toFixed(0)}s taken ${(taken / N).toFixed(0)} | screened ${(100 * on / tot).toFixed(1)}% of wounded time | mates' centre to wounded ${(d / tot).toFixed(1)}u | your hits that land on someone else ${(100 * stolen / aimed).toFixed(0)}% | wounded lives ${(life / ln).toFixed(1)}s`);
}
