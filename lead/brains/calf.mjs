// Wonder's calf term: get between the gun and your bleeding cousin. One cost added to today's Shoal, nothing else.
import today from '../../petri/brains/today.mjs';
import { clamp } from '../../petri/core.mjs';
export const variants = [
  { arg: 'calf', label: 'Shoal: the calf', note: 'they close around whoever you hurt', ships: 'shoal' },
  { arg: 'calf-bastion', label: 'Bastion: the calf', note: 'the same idea on heavy ships', ships: 'bastion' },
  { arg: 'control', label: 'Shoal: calf control', note: 'the same brain without the term', ships: 'shoal' },
];
/** The most damaged living ship and how damaged it is, 0 to 1. */
export const calfOf = team => team.reduce((b, s) => { const f = 1 - (s.hull + s.shield) / (s.d.hull + s.d.shield); return f > b.f ? { s, f } : b; }, { s: null, f: 0.02 });
export default function calf(arg = 'calf', { weight = 0.5 } = {}) {
  const on = arg.startsWith('calf'), side = arg.endsWith('bastion') ? 'bastion' : 'shoal';
  const base = today(side, { extra: !on ? undefined : (w, s, team) => {
    const c = calfOf(team); if (!c.s || c.s === s) return null;
    const W = weight * c.f;
    return (q, k, t, ex, ey) => {
      const cx = c.s.x + c.s.vx * t, cy = c.s.y + c.s.vy * t, dx = cx - ex, dy = cy - ey, L = dx * dx + dy * dy || 1;
      const u = clamp(((q.x - ex) * dx + (q.y - ey) * dy) / L, 0.15, 0.92);
      return W * Math.hypot(q.x - ex - dx * u, q.y - ey - dy * u);
    };
  } });
  return { ...base, name: 'lead:' + arg, draw(g, w, { X, Y }) {
    const c = calfOf(w.ships.filter(s => s.side && s.alive)); if (!c.s) return;
    g.strokeStyle = 'rgba(255,125,125,.5)'; g.lineWidth = 2; g.setLineDash([6, 6]); g.beginPath(); g.moveTo(X(w.hero.x), Y(w.hero.y)); g.lineTo(X(c.s.x), Y(c.s.y)); g.stroke(); g.setLineDash([]);
    g.fillStyle = '#ff9d9d'; g.font = '12px system-ui'; g.fillText('hurt', X(c.s.x) + 14, Y(c.s.y) + 4);
  } };
}
