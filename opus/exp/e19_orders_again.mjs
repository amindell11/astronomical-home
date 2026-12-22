// E19. E16 said something nobody predicted: against Bastion it pays to wait behind their landing spot, against Veil it pays to shove the marker away. Found by looking, so here it is again on fresh seeds.
// fake: the shove pilot, but the squad ignores the edit and lands where the marker first hung. Same intentions, only the edit is taken away.
// KILL RULES, written before the run, log damage per kill, 95% interval must exclude 0:
//  (a) Veil: shove beats fake.  (b) Bastion: read beats misread.  (c) the swap: (shove over read) in Veil minus (shove over read) in Bastion is above 0. If (c) fails, the best way to use their orders is not different per faction.
import { appendFileSync, writeFileSync } from 'node:fs'; import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, step, dist } from '../../petri/core.mjs'; import messenger, { squadsOf, RING } from '../brains/messenger.mjs'; import { liar, goTo } from './liars.mjs';
const [faction, seeds = 96, base = 512001, dry] = process.argv.slice(2), out = `e19_rows_${faction}_${base}.jsonl`; if (!dry) writeFileSync(out, '');
for (let i = 0; i < +seeds; i++) for (const how of ['read', 'misread', 'shove', 'fake']) { const w = createWorld({ seed: +base + i, density: 0.5, team: squadsOf(faction, 4) }), h = w.hero, b = messenger(faction, { experiment: true, orders: true, ahead: true, deaf: how === 'fake' }), fight = liar({}), go = goTo(); h.hull = h.d.hull = 1e6; h.gun.dmg *= 0.35; let first = 0, e0 = 0, start = null;
  while (w.t < 420) { const o = b.order; if (o && !b.alive.length) { start ??= { x: o.x, y: o.y };
      if (how === 'read' || how === 'misread') { const a = o.a0 + (how === 'read' ? 0 : Math.PI), R = RING + 14; go(w, h, { x: o.x + Math.cos(a) * R, y: o.y + Math.sin(a) * R }, o); }
      else { const D = dist(o, h), moved = Math.hypot(o.x - start.x, o.y - start.y); if (moved > 12 || Math.hypot(o.vx, o.vy) > 12) go(w, h, { x: h.x - o.vx * 5, y: h.y - o.vy * 5 }, o); else go(w, h, { x: o.x + (o.x - h.x) / (D || 1) * 20, y: o.y + (o.y - h.y) / (D || 1) * 20 }, o); } }
    else { start = null; fight.act(w, h); }
    b.act(w); step(w); for (; e0 < w.events.length; e0++) { const e = w.events[e0], L = b.log.at(-1); if (e.e === 'hit' && e.by === 0 && b.log.length > 1 && e.t - L.t < 3) first += e.dmg; } if (w.t > 1 && b.done()) break; }
  const a = b.log[1], row = JSON.stringify({ faction, how, seed: +base + i, taken: a ? +(h.taken - a.taken).toFixed(1) : 0, kills: a ? b.out.filter(s => s.shot).length - a.killed : 0, early: +first.toFixed(1), errs: b.log.slice(1).map(l => Math.round(l.err)), t: +w.t.toFixed(1), done: b.done() }); if (dry) console.log(row); else appendFileSync(out, row + '\n'); }
