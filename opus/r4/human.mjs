// Human hands for any pilot that shoots. Wrap it, and it sees every enemy 0.3 s late (led from there), with its aim off by a slow wander that is worst just after it picks somebody new, and no shots for 0.7 s after it loses its target off the screen or behind it.
//   import { human } from '../opus/r4/human.mjs';     const p = human(pilot, 'best10');     p.act(w, h)
// Put your own 0.3 s key delay outside it (`late` in opus/r3/pilots.mjs), as the table does. Keys get brushed every 5 s here; pass { brush: 0 } to turn that off.
// 'best10' lands about as many laser hits a minute as the best tenth of real runs, 'typical' about the middle one (r4/real_aim.txt: 23 and 12). Use the game's own gun damage with these. Halving the gun was there to make up for perfect aim.
// The match is on hits a minute, nothing finer. Real minutes include time spent far from anybody, so these hands are, if anything, a little too clumsy.
import { foes, dist, wrap, headingOf, rng } from '../../petri/core.mjs';
export const LEVEL = { best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 }, typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 } };
export function human(pilot, level = 'best10', { brush = 5, seed = 9 } = {}) { const L = typeof level === 'string' ? LEVEL[level] : level, past = new Map(); let r = null, wx = 0, on = 0, lost = 0, who = null;
  return { act(w, h) { r ??= rng(w.seed * 5381 + seed); wx += -wx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * r.gauss(); const F = foes(w), keep = []; let T = null, top = 9;
      for (const f of F) { let q = past.get(f.id); if (!q) past.set(f.id, q = []); q.push([w.t, f.x, f.y, f.vx, f.vy]); while (q.length > 1 && w.t - q[1][0] >= L.see) q.shift(); const a = Math.abs(wrap(headingOf(f.x - h.x, f.y - h.y) - h.yaw)) + dist(f, h) / 200; if (dist(f, h) < 48 && a < Math.min(top, 1.571)) { top = a; T = f; } }
      if (!T) { if (on > 0) lost = L.lose; on = 0; } else if (T.id !== who) { who = T.id; on = 0; lost = Math.max(lost, L.see); } if (lost > 0) lost -= 0.02; else on += 0.02;
      const e = wx * Math.PI / 180 * (L.start + (L.wander - L.start) * Math.min(1, on / L.tighten)), c = Math.cos(e), s = Math.sin(e);
      for (const f of F) { const [t, x, y, vx, vy] = past.get(f.id)[0], a = w.t - t, dx = x + vx * a - h.x, dy = y + vy * a - h.y; keep.push([f, f.x, f.y, f.vx, f.vy]); f.x = h.x + dx * c - dy * s; f.y = h.y + dx * s + dy * c; f.vx = vx; f.vy = vy; }
      try { pilot.act(w, h); } finally { for (const [f, x, y, vx, vy] of keep) { f.x = x; f.y = y; f.vx = vx; f.vy = vy; } }
      if (lost > 0) h.cmd.fire = false; if (brush && w.t % brush < 0.16) h.cmd.strafe = Math.floor(w.t / brush) % 2 ? 1 : -1; } }; }
