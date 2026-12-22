// Wonder round 7: make Trailer and Shoulder differ in track and speed, not only in target point.
// trailer2 flies the player's own past track (breadcrumb point 12 u back along perceived history), nose to the next crumb.
// shoulder2 flies to one fixed intercept point and is paid to arrive slow (stop on the point), nose to that point until arrival.
import today from '../../petri/brains/today.mjs';
import { clamp } from '../../petri/core.mjs';
export const variants = [
  { arg: 'trailer2', label: 'Chase 2: Shoal trailer (breadcrumbs)', note: 'run, then rotate your nose under drift', ships: 'shoal' },
  { arg: 'shoulder2', label: 'Chase 2: Bastion shoulder (arrive and stop)', note: 'run straight, then brake', ships: 'bastion' },
];
const OF = { trailer2: 'shoal', shoulder2: 'bastion' };
export default function chase2(arg = 'trailer2', { base, pull = 2.2 } = {}) {
  const aim = new Map(), hist = new Map(), on = new Map();
  const b = today(base ?? OF[arg] ?? 'shoal', {
    extra: (w, s, team, p) => {
      const sp = Math.hypot(p.vx, p.vy), mx = team.reduce((a, o) => a + o.x, 0) / team.length, my = team.reduce((a, o) => a + o.y, 0) / team.length, D = Math.hypot(p.x - mx, p.y - my) || 1;
      const run = sp > 6 && ((p.x - mx) * p.vx + (p.y - my) * p.vy) / (sp * D) > 0.35; on.set(s.id, run); if (!run) { aim.delete(s.id); return null; }
      let H = hist.get(s.id); if (!H) hist.set(s.id, H = []);
      if (!H.length || Math.hypot(p.x - H[H.length - 1].x, p.y - H[H.length - 1].y) > 0.8) { H.push({ x: p.x, y: p.y }); if (H.length > 240) H.shift(); }
      if (arg === 'trailer2') {
        let acc = 0, Q = H[0];
        for (let i = H.length - 1; i > 0; i--) { acc += Math.hypot(H[i].x - H[i - 1].x, H[i].y - H[i - 1].y); Q = H[i - 1]; if (acc >= 12) break; }
        aim.set(s.id, Q);
        return q => pull * Math.min(30, Math.hypot(q.x - Q.x, q.y - Q.y));
      }
      const far = Math.hypot(s.x - p.x, s.y - p.y), tau = clamp(far / 22, 0.6, 2.2), Q = { x: p.x + p.vx * tau, y: p.y + p.vy * tau };
      aim.set(s.id, Q);
      return q => { const d = Math.hypot(q.x - Q.x, q.y - Q.y), v2 = q.vx * q.vx + q.vy * q.vy; return pull * Math.min(30, d) + 0.10 * v2 * Math.exp(-0.5 * (d / 8) ** 2); };
    },
    nose: (w, s, p) => {
      const Q = aim.get(s.id); if (!Q) return null;
      if (arg === 'trailer2') return Q;
      return Math.hypot(Q.x - s.x, Q.y - s.y) > 8 ? Q : null;
    },
  });
  return { ...b, name: 'wonder:' + arg, draw(g, w, { X, Y }) { g.font = '12px system-ui'; g.fillStyle = '#ffd27f'; for (const s of w.ships) if (s.side && s.alive && on.get(s.id)) g.fillText(arg, X(s.x) + 14, Y(s.y) + 4); } };
}
