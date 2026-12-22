// Simple player policies. Each is one idea a player might settle into. They aim better than minions and never tire.
import { makePlanner, safety, rocksNear, foes, dist, lead, headingOf, aimYaw, wrap, clearLine, dash, clamp } from '../core.mjs';
const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
const weakest = (w, h) => foes(w).reduce((b, f) => { const v = (f.hull + f.shield) + dist(f, h) * 1.5; return !b || v < b.v ? { f, v } : b; }, null)?.f;
function pilot(name, pick, cost, opts = {}) {
  const plan = makePlanner({ samples: 40 }); let out = { thrust: 0, strafe: 0 }, target = null, side = 1;
  return { name, act(w, h) {
    if (w.tick % 25 === 0 || !target?.alive) target = pick(w, h);
    if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40), all = foes(w);
      out = plan.solve(w, h, (q, k, t) => cost(q, t, { x: T.x + T.vx * t, y: T.y + T.vy * t, vx: T.vx, vy: T.vy }, all, rocks, h, side) + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
    }
    h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
    const cool = opts.disciplined ? g.kind !== 'heat' || g.heatNow < 80 : true;
    h.cmd.fire = cool && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const ring = (q, T, R) => ((Math.hypot(q.x - T.x, q.y - T.y) - R) / 8) ** 2;
const tangential = (q, T) => { const rx = q.x - T.x, ry = q.y - T.y, r = Math.hypot(rx, ry) || 1; return ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r; };
export const BOTS = {
  /** The owner's autopilot: circle one enemy at a radius, always the same way round, fire on cooldown. */
  circle: () => pilot('circle', nearest, (q, t, T) => 2 * ring(q, T, 18) + 2 * ((tangential(q, T) - 17) / 17) ** 2),
  /** Close to point blank and finish the weakest. */
  rush: () => pilot('rush', weakest, (q, t, T) => 2 * ring(q, T, 7)),
  /** Stay out at long range and back away from whoever is closest. */
  kite: () => pilot('kite', nearest, (q, t, T, all) => { let c = 1.5 * ring(q, T, 38); for (const f of all) c += 1.5 * Math.max(0, 26 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 26; return c; }, { disciplined: true }),
  /** Put rock between you and all but one enemy. */
  cover: () => pilot('cover', nearest, (q, t, T, all, rocks) => { let seen = 0; for (const f of all) { let hid = false; for (const r of rocks) { const dx = f.x - q.x, dy = f.y - q.y, LL = dx * dx + dy * dy || 1, u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1); if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) { hid = true; break; } } if (!hid) seen++; } return ring(q, T, 22) + 1.6 * Math.max(0, seen - 1); }, { disciplined: true }),
  /** Never let two enemies see you from different angles: rock in the way of one, or line them up. Shoot the nearest meanwhile. */
  eclipse: () => pilot('eclipse', nearest, (q, t, T, all, rocks) => { const see = all.filter(f => { const dx = f.x + f.vx * t - q.x, dy = f.y + f.vy * t - q.y, LL = dx * dx + dy * dy || 1; for (const r of rocks) { const u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1); if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) return false; } return LL < 48 * 48; }).map(f => [f.x + f.vx * t - q.x, f.y + f.vy * t - q.y]); let best = 0; for (let i = 0; i < see.length; i++) for (let j = i + 1; j < see.length; j++) { const [ax, ay] = see[i], [bx, by] = see[j], c = ax * by - ay * bx; best = Math.max(best, c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1)); } return 0.7 * ring(q, T, 18) + 5 * best; }, { disciplined: true }),
  /** Fly at the middle of the group and out the far side, over and over. */
  slash: () => pilot('slash', weakest, (q, t, T, all, rocks, h) => { let cx = 0, cy = 0; for (const f of all) { cx += f.x; cy += f.y; } cx /= all.length; cy /= all.length; return 1.5 * (1 - Math.min(1, Math.hypot(q.vx, q.vy) / 24)) + 0.6 * Math.max(0, Math.hypot(q.x - cx, q.y - cy) - 30) / 10; }),
};
