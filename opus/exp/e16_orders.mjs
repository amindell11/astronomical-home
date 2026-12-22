// E16. The next squad's orders are a thing you can find, read and change. Does reading them pay, and does changing them?
// read: wait 14 u behind the spot where the middle one will land. misread (the control): the same trip to the mirror-image spot. shove: ram the marker away and leave the other way. blank: shoot it out. ignore: drift.
// KILL RULE: read must beat misread, and shove must beat ignore, on damage per kill. Interval includes 0 -> it is a toy.
import { appendFileSync, writeFileSync } from 'node:fs'; import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, step, dist, headingOf, aimYaw } from '../../petri/core.mjs'; import messenger, { squadsOf, RING } from '../brains/messenger.mjs'; import { liar, goTo } from './liars.mjs';
const [faction, seeds = 40, base = 506001] = process.argv.slice(2), out = `e16_rows_${faction}.jsonl`; writeFileSync(out, '');
for (let i = 0; i < +seeds; i++) for (const how of ['ignore', 'read', 'misread', 'shove', 'blank']) { const w = createWorld({ seed: +base + i, density: 0.5, team: squadsOf(faction, 4) }), h = w.hero, b = messenger(faction, { experiment: true, orders: true, ahead: true }), fight = liar({}), go = goTo(); h.hull = h.d.hull = 1e6; h.gun.dmg *= 0.35; let hitBack = 0, first = 0, e0 = 0, start = null;
  while (w.t < 420) { const o = b.order; if (o && !b.alive.length) { start ??= { x: o.x, y: o.y };
      if (how === 'ignore') h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      else if (how === 'read' || how === 'misread') { const a = o.a0 + (how === 'read' ? 0 : Math.PI), R = RING + 14; go(w, h, { x: o.x + Math.cos(a) * R, y: o.y + Math.sin(a) * R }, o); }
      else if (how === 'shove') { const D = dist(o, h), moved = Math.hypot(o.x - start.x, o.y - start.y); if (moved > 12 || Math.hypot(o.vx, o.vy) > 12) go(w, h, { x: h.x - o.vx * 5, y: h.y - o.vy * 5 }, o); else go(w, h, { x: o.x + (o.x - h.x) / (D || 1) * 20, y: o.y + (o.y - h.y) / (D || 1) * 20 }, o); }
      else { h.cmd = { thrust: dist(o, h) > 25 ? 1 : 0, strafe: 0, yaw: aimYaw(h, headingOf(o.x - h.x, o.y - h.y)), fire: true }; } }
    else { start = null; fight.act(w, h); }
    b.act(w); step(w); for (; e0 < w.events.length; e0++) { const e = w.events[e0], L = b.log.at(-1); if (e.e === 'hit' && e.by === 0 && b.log.length > 1 && e.t - L.t < 3) first += e.dmg; } if (w.t > 1 && b.done()) break; }
  const a = b.log[1]; appendFileSync(out, JSON.stringify({ faction, how, seed: +base + i, taken: a ? +(h.taken - a.taken).toFixed(1) : 0, kills: a ? b.out.filter(s => s.shot).length - a.killed : 0, early: +first.toFixed(1), errs: b.log.slice(1).map(l => Math.round(l.err)), blanked: b.blanked, t: +w.t.toFixed(1), done: b.done() }) + '\n'); }
