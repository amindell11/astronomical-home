// Exact Harpoons.cs Trawl physics helper for Round 6 experiments & play.html E-key wiring.
// Matches shipped game constants verified on BOARD.md & astra/r4/trawl.mjs:
//   stiffness 5000, damping 1800, maxForce 14000, reel 3.5 u/s, min 9 u (or initial d if <9),
//   snap stretch 10 u, timeout 6.5 s, second-press throw at 30 u/s toward cursor capped at 24000/mass,
//   50% thrust applies to hooked body (optional halfShooter control).
import { DT, dist, clamp, tether, clearLine } from '../../petri/core.mjs';

export const TRAWL = {
  stiffness: 5000,
  damping: 1800,
  maxForce: 14000,
  reel: 3.5,
  min: 9,
  snap: 10,
  seconds: 6.5,
  throwSpeed: 30,
  throwImpulse: 24000,
  range: 35,
  ammoMax: 3,
  reloadSec: 6.0,
  castCd: 0.6,
};

export function trawlHook(w, shooter, target) {
  const d0 = dist(shooter, target);
  const r = tether(w, shooter, target, {
    len: d0,
    min: Math.min(TRAWL.min, d0),
    reel: TRAWL.reel,
    stiffness: TRAWL.stiffness,
    damping: TRAWL.damping,
    maxForce: TRAWL.maxForce,
    snap: TRAWL.snap,
    seconds: TRAWL.seconds,
  });
  r.isTrawl = true;
  if ('ward' in target) target.loose = false;
  return r;
}

export function trawlThrow(w, tow, cursor) {
  const b = tow.b;
  let dx = cursor.x - b.x, dy = cursor.y - b.y;
  if (dx * dx + dy * dy < 1e-6) { dx = b.x - tow.a.x; dy = b.y - tow.a.y; }
  const L = Math.hypot(dx, dy) || 1;
  let dvx = (dx / L) * TRAWL.throwSpeed - b.vx;
  let dvy = (dy / L) * TRAWL.throwSpeed - b.vy;
  const dv = Math.hypot(dvx, dvy);
  const cap = TRAWL.throwImpulse / (b.d?.mass || 215);
  if (dv > cap && dv > 1e-6) { dvx *= cap / dv; dvy *= cap / dv; }
  b.vx += dvx;
  b.vy += dvy;
  if ('ward' in b) b.loose = true;
  w.tethers = w.tethers.filter(r => r !== tow);
  w.events.push({ t: w.t, e: 'throw', id: b.id, by: tow.a.id });
  return { dv: Math.min(dv, cap), speed: Math.hypot(b.vx, b.vy) };
}

// Apply 50% thrust drag to hooked living ship (or optionally shooter for control)
export function applyTrawlDrag(w, { halfShooter = false } = {}) {
  for (const r of w.tethers) {
    if (!r.isTrawl) continue;
    if (r.b.cmd) { r.b.cmd.thrust *= 0.5; r.b.cmd.strafe *= 0.5; }
    if (halfShooter && r.a.cmd) { r.a.cmd.thrust *= 0.5; r.a.cmd.strafe *= 0.5; }
  }
}

// Find best hookable target near cursor ray (for play.html E-key and human-miss scoring)
export function pickTrawlTarget(w, h, cursor, extraBodies = [], pad = 4.5) {
  const dx = cursor.x - h.x, dy = cursor.y - h.y, L = Math.hypot(dx, dy) || 1;
  const nx = dx / L, ny = dy / L;
  let best = null, bestScore = Infinity;
  const cands = [...extraBodies, ...w.ships.filter(s => s !== h && s.alive && s.side !== 0)];
  for (const b of cands) {
    if (!b.alive) continue;
    const bx = b.x - h.x, by = b.y - h.y, d = Math.hypot(bx, by);
    if (d > TRAWL.range || d < 1e-3) continue;
    const along = bx * nx + by * ny;
    if (along <= 0) continue;
    const perp = Math.abs(bx * ny - by * nx);
    if (perp > (b.d?.radius ?? 1.2) + pad) continue;
    if (!clearLine(w, h, b)) continue;
    const score = perp * 2.5 + d * 0.25 + (b.rank === 'salvage' ? -2 : 0);
    if (score < bestScore) { bestScore = score; best = b; }
  }
  return best;
}
