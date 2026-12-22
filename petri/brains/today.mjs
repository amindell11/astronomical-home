// The shipped squad planner's cost terms and faction weights (Squad.cs, MpcSettings_*.asset), on Petri's planner.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, wrap, clearLine, clamp, aimYaw } from '../core.mjs';
const W = {
  shoal:   { ring: 1.6, R: 21.5, curl: 0,    spread: 1.8, width: 0.72, orbit: 2.8, orbitV: 20, align: 2, herd: 0.25, expose: 2.4, exposeW: 0.55, cover: 0,   ribbon: 0 },
  bastion: { ring: 2.2, R: 19,   curl: 3.5,  spread: 2.6, width: 0.62, orbit: 0,   orbitV: 18, align: 0, herd: 1.8,  expose: 0,   exposeW: 0.6,  cover: 0,   ribbon: 1.5 },
  veil:    { ring: 2.2, R: 28,   curl: -5.5, spread: 4.5, width: 0.95, orbit: 0,   orbitV: 18, align: 0, herd: 0,    expose: 4,   exposeW: 0.7,  cover: 2.6, ribbon: 0 },
};
/** opts.extra(w, s, team, p) may return one more cost term, (q, k, t, ex, ey) => J, where ex, ey is the predicted player.
 *  opts.nose(w, s, p) may return a point to fly at nose first, giving up the shot; null keeps the nose on the player, as shipped. */
export default function today(faction = 'shoal', { extra, nose } = {}) {
  const c = W[faction], minds = new Map();
  return { name: 'today:' + faction, act(w, team) {
    for (const s of team) {
      let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner(), path: null, out: { thrust: 0, strafe: 0 } });
      if ((w.tick + s.id * 2) % 6 === 0) {
        const p = perceive(w, s), rocks = rocksNear(w, s, 40), mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
        m.go = nose?.(w, s, p) ?? null; const go = m.go;
        const face = go ? q => headingOf(go.x - q.x, go.y - q.y) : q => headingOf(p.x - q.x, p.y - q.y), sp = Math.hypot(p.vx, p.vy), esc = Math.atan2(p.vy, p.vx);
        const more = extra?.(w, s, team, p);
        const R0 = Math.min(c.R, s.gun.range * 0.8), ready = !(s.gun.locked || s.gun.reloading > 0);
        m.out = m.plan.solve(w, s, (q, k, t) => {
          const ex = p.x + p.vx * t, ey = p.y + p.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6, a = Math.atan2(ry, rx);
          let R = ready ? R0 : c.R; if (sp > 1.5) R = Math.max(8, R - c.curl * Math.cos(a - esc));
          let J = c.ring * ((r - R) / 9) ** 2, near = 1e9;
          for (const o of mates) { const g = o.path[k], d = wrap(a - Math.atan2(g.y - ey, g.x - ex)) / c.width; J += c.spread * Math.exp(-0.5 * d * d); near = Math.min(near, Math.hypot(q.x - g.x, q.y - g.y));
            if (c.align) { const v = Math.hypot(q.vx, q.vy), gv = Math.hypot(g.vx, g.vy); if (v > 1 && gv > 0.1) J += c.align / mates.length * 0.5 * (1 - (q.vx * g.vx + q.vy * g.vy) / (v * gv)); } }
          if (c.ribbon && near < 1e8) J += c.ribbon * (Math.max(0, near - 15.5) / 10) ** 2;
          if (c.herd && sp > 1.5) J += c.herd * 0.5 * (1 - Math.cos(a - esc));
          if (c.orbit) { const vt = ((q.vx - p.vx) * -ry + (q.vy - p.vy) * rx) / r; J += c.orbit * ((Math.abs(vt) - c.orbitV) / c.orbitV) ** 2; }
          if (c.expose) { const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / c.exposeW; J += c.expose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off); }
          if (c.cover) { let best = 0; for (const o of rocks) { const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1, e = (L - o.r - 5.5) / 4.5, hx = ex - o.x, hy = ey - o.y; best = Math.max(best, Math.exp(-0.5 * e * e) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1)); } J += c.cover * (1 - best); }
          return J + (more ? more(q, k, t, ex, ey) : 0) + safety(q, k, s, rocks, mates);
        }, face);
        m.path = m.out.path;
      }
      s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s, { hold: !!m.go }); if (m.go) s.cmd.yaw = aimYaw(s, headingOf(m.go.x - s.x, m.go.y - s.y));
    }
  } };
}
