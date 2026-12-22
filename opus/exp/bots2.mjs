// Petri's five player policies in one pilot that can change its mind, so "variety" can be tested with exactly the same moves.
import { makePlanner, safety, rocksNear, foes, dist, lead, headingOf, aimYaw, wrap, clearLine, clamp, rng } from '../../petri/core.mjs';
const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
const weakest = (w, h) => foes(w).reduce((b, f) => { const v = (f.hull + f.shield) + dist(f, h) * 1.5; return !b || v < b.v ? { f, v } : b; }, null)?.f;
const ring = (q, T, R) => ((Math.hypot(q.x - T.x, q.y - T.y) - R) / 8) ** 2;
const tang = (q, T) => { const rx = q.x - T.x, ry = q.y - T.y, r = Math.hypot(rx, ry) || 1; return ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r; };
export const MOVES = {
  circle: { pick: nearest, cost: (q, t, T, all, rocks, side) => 2 * ring(q, T, 18) + 2 * ((side * tang(q, T) - 17) / 17) ** 2 },
  rush:   { pick: weakest, cost: (q, t, T) => 2 * ring(q, T, 7) },
  kite:   { pick: nearest, calm: true, cost: (q, t, T, all) => { let c = 1.5 * ring(q, T, 38); for (const f of all) c += 1.5 * Math.max(0, 26 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 26; return c; } },
  cover:  { pick: nearest, calm: true, cost: (q, t, T, all, rocks) => { let seen = 0; for (const f of all) { let hid = false; for (const r of rocks) { const dx = f.x - q.x, dy = f.y - q.y, LL = dx * dx + dy * dy || 1, u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1); if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) { hid = true; break; } } if (!hid) seen++; } return ring(q, T, 22) + 1.6 * Math.max(0, seen - 1); } },
  slash:  { pick: weakest, cost: (q, t, T, all) => { let cx = 0, cy = 0; for (const f of all) { cx += f.x; cy += f.y; } cx /= all.length; cy /= all.length; return 1.5 * (1 - Math.min(1, Math.hypot(q.vx, q.vy) / 24)) + 0.6 * Math.max(0, Math.hypot(q.x - cx, q.y - cy) - 30) / 10; } },
};
/** schedule(t, w, h, r) -> [move name, side], asked every half second. */
export function pilot(schedule, seed = 1, trigger = null) {
  const plan = makePlanner({ samples: 40 }), r = rng(seed * 31 + 7); let out = { thrust: 0, strafe: 0 }, T = null, mv = 'circle', side = 1; const said = [];
  return { said, act(w, h) {
    if (w.tick % 25 === 0) { const [a, b] = schedule(w.t, w, h, r); if (a !== mv || b !== side) said.push([w.t, a, b]); mv = a; side = b; }
    const M = MOVES[mv]; if (w.tick % 25 === 0 || !T?.alive) T = M.pick(w, h);
    if (!T) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) { const rocks = rocksNear(w, h, 40), all = foes(w); out = plan.solve(w, h, (q, k, t) => M.cost(q, t, { x: T.x + T.vx * t, y: T.y + T.vy * t, vx: T.vx, vy: T.vy }, all, rocks, side) + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y)); }
    h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
    if (trigger) { const v = trigger(w, h, T, Math.abs(wrap(head - h.yaw)), r); if (v !== null) { h.cmd.fire = v; return; } }
    h.cmd.fire = (M.calm ? g.kind !== 'heat' || g.heatNow < 80 : true) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const hold = (pickNext, lo, hi) => { let until = -1, cur = null; return (t, w, h, r) => { if (t >= until) { cur = pickNext(cur, r); until = t + lo + (hi - lo) * r(); } return cur; }; };
const names = Object.keys(MOVES);
export const PLAYERS = {
  ...Object.fromEntries(names.map(n => [n, s => pilot(() => [n, 1], s)])),
  /** The same five moves, changed every 4 to 8 seconds, never the same one twice. */
  mix: s => pilot(hold((c, r) => { let n; do n = names[Math.floor(r() * 5)]; while (c && n === c[0]); return [n, r() < 0.5 ? 1 : -1]; }, 4, 8), s),
  /** Circles only, but turns the other way at irregular times. */
  weave: s => pilot(hold((c, r) => ['circle', c ? -c[1] : 1], 2, 7), s),
  /** Lets them get used to a circle for 12 s, then breaks it with a rush the other way for 4. */
  con: s => pilot(t => t % 16 < 12 ? ['circle', 1] : ['rush', -1], s),
  // Trigger fingers, all on the owner's circle. Same flight, only the gun rhythm differs.
  /** Holds the trigger down whenever the target is roughly ahead: the autopilot, overheating and all. */
  mash: s => pilot(() => ['circle', 1], s, (w, h, T, off) => dist(h, T) < h.gun.range * 0.8 && off < 0.3),
  /** Never overheats: short of the limit it waits a beat. */
  steady: s => pilot(() => ['circle', 1], s, (w, h, T, off) => h.gun.heatNow < 75 && dist(h, T) < h.gun.range * 0.8 && off < 0.3),
  /** Holds fire at random for up to 2.5 s, for no reason. */
  fitful: s => { let until = 0, on = true; return pilot(() => ['circle', 1], s, (w, h, T, off, r) => { if (w.t > until) { on = !on; until = w.t + (on ? 1 + 3 * r() : 0.8 + 1.7 * r()); } return on && h.gun.heatNow < 85 && dist(h, T) < h.gun.range * 0.8 && off < 0.3; }); },
  /** The bluff: four or five shots, then silence with a cool gun until somebody comes close, then turns on them. */
  bluff: s => { let shots = 0, mode = 'talk', since = 0, last = 0; const need = 11; return pilot((t, w, h) => { const near = foes(w).some(f => dist(f, h) < need + 3); return mode === 'spring' && near ? ['rush', 1] : ['circle', 1]; }, s, (w, h, T, off) => {
    const close = foes(w).some(f => dist(f, h) < need), can = dist(h, T) < h.gun.range * 0.8 && off < 0.3; if (h.gun.sinceShot < last) shots++; last = h.gun.sinceShot;
    if (mode === 'talk' && shots >= 5) { mode = 'hush'; since = w.t; } if (mode === 'hush' && (close || w.t - since > 3)) { mode = 'spring'; since = w.t; } if (mode === 'spring' && (h.gun.heatNow > 85 || w.t - since > 3.5)) { mode = 'rest'; since = w.t; } if (mode === 'rest' && h.gun.heatNow < 20) { mode = 'talk'; shots = 0; }
    return can && (mode === 'talk' || mode === 'spring'); }); },
};
