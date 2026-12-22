// Veil, "The Photograph" (Wonder's sheet). They are not here to kill you. They need two clear views of you from different angles, held long enough.
// Each ship is paid for the best pair it makes with a mate: both see you, and the wider the angle between them the better.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, clamp, DT } from '../../petri/core.mjs';
export const variants = [
  { arg: 'photo', label: 'Veil: the photograph', note: 'they need two clear views of you. Keep a rock in the way', ships: 'veil' },
  { arg: 'alone', label: 'Veil: photograph, no teamwork', note: 'control: each wants its own view and ignores the others', ships: 'veil' },
];
const NEED = 4.5, REACH = 46, FADE = 0.35;   // seconds of a perfect pair, how far a view counts, picture lost per second with no pair
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
/** How good two views are together: 0 along one line, 1 at a right angle. */
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
export default function photograph(arg = 'photo', { need = NEED, reach = REACH } = {}) {
  const social = arg !== 'alone', minds = new Map(), me = { got: 0, pair: null };
  return {
    name: 'lead:' + arg, state: me,
    act(w, team) {
      const h = w.hero; let best = 0; me.pair = null;
      const see = team.filter(s => s.seesFoe && Math.hypot(s.x - h.x, s.y - h.y) < reach);
      for (let i = 0; i < see.length; i++) for (let j = i + 1; j < see.length; j++) { const c = cross(see[i].x - h.x, see[i].y - h.y, see[j].x - h.x, see[j].y - h.y); if (c > best) { best = c; me.pair = [see[i], see[j]]; } }
      me.rate = best; me.got = clamp(me.got + (best > 0.15 ? best : -FADE) * DT, 0, need); me.need = need;
      if (me.got >= need) w.verdict = 'They have your picture';
      for (const s of team) {
        let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null });
        if ((w.tick + s.id * 2) % 6 === 0) {
          const p = perceive(w, s), rocks = rocksNear(w, s, 45), mates = team.filter(o => o !== s && minds.get(o.id)?.path);
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
            const mine = blocked(rocks, q.x, q.y, ex, ey) ? 0 : clamp((reach - r) / 8, 0, 1);
            let pay = 0;
            if (!social) pay = mine;
            else for (const o of mates) { const g = minds.get(o.id).path[k], gx = g.x - ex, gy = g.y - ey, gr = Math.hypot(gx, gy); if (gr < reach && !blocked(rocks, g.x, g.y, ex, ey)) pay = Math.max(pay, mine * (0.15 + 0.85 * cross(rx, ry, gx, gy))); else pay = Math.max(pay, 0.15 * mine); }
            const off = Math.abs(headingDiff(headingOf(rx, ry), p.yaw)) / 0.6;
            return -6 * pay + 2.2 * clamp((40 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off) + 3 * Math.max(0, 20 - r) / 20 + 0.06 * Math.max(0, r - 34) + safety(q, k, s, rocks, mates.map(o => minds.get(o.id)));
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
      }
    },
    scene(g, w, { X, Y, s }) {
      const h = w.hero; if (me.pair) for (const o of me.pair) { g.strokeStyle = `rgba(125,255,168,${0.15 + 0.55 * me.rate})`; g.lineWidth = 2; g.beginPath(); g.moveTo(X(o.x), Y(o.y)); g.lineTo(X(h.x), Y(h.y)); g.stroke(); }
      if (me.got > 0) { g.strokeStyle = '#7dffa8'; g.lineWidth = 3; g.beginPath(); g.arc(X(h.x), Y(h.y), 2.6 * s, -Math.PI / 2, -Math.PI / 2 + 2 * Math.PI * me.got / me.need); g.stroke(); }
    },
  };
}
const headingDiff = (a, b) => { const d = a - b; return d - 2 * Math.PI * Math.round(d / (2 * Math.PI)); };
