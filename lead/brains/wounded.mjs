// What do you do about your wounded? One cost term, one number. Everything else is today's faction.
// u is where along the line from the player (0) to the wounded ship (1) the others want to be.
import today from '../../petri/brains/today.mjs';
import { clamp } from '../../petri/core.mjs';
import { calfOf } from './calf.mjs';
export const WAYS = { shield: [0.15, 0.92], bait: [-1.1, -0.35], hide: [1.15, 1.8] };
export const variants = [
  { arg: 'shield-shoal', label: 'Shoal shield their wounded', note: 'hurt one and the rest get in the way', ships: 'shoal' },
  { arg: 'bait-veil', label: 'Veil use their wounded as bait', note: 'hurt one and the rest get behind you', ships: 'veil' },
  { arg: 'hide-bastion', label: 'Bastion wounded hold the front', note: 'hurt one and the rest stay behind it', ships: 'bastion' },
];
export default function wounded(arg = 'shield-shoal', { weight = 1.5 } = {}) {
  const [way, side = 'shoal'] = arg.split('-'), span = WAYS[way];
  const base = today(side, { extra: !span ? undefined : (w, s, team) => {
    const c = calfOf(team); if (!c.s || c.s === s) return null;
    const W = weight * Math.max(c.f, 0.35);
    return (q, k, t, ex, ey) => { const cx = c.s.x + c.s.vx * t, cy = c.s.y + c.s.vy * t, dx = cx - ex, dy = cy - ey, L = dx * dx + dy * dy || 1, u = clamp(((q.x - ex) * dx + (q.y - ey) * dy) / L, span[0], span[1]); return W * Math.hypot(q.x - ex - dx * u, q.y - ey - dy * u); };
  } });
  return { ...base, name: 'lead:' + arg, draw(g, w, { X, Y }) {
    const c = calfOf(w.ships.filter(s => s.side && s.alive)), h = w.hero; if (!c.s || !span) return; const at = u => [X(h.x + (c.s.x - h.x) * u), Y(h.y + (c.s.y - h.y) * u)];
    g.strokeStyle = 'rgba(255,125,125,.5)'; g.lineWidth = 3; g.beginPath(); g.moveTo(...at(span[0])); g.lineTo(...at(span[1])); g.stroke(); g.fillStyle = '#ff9d9d'; g.font = '12px system-ui'; g.fillText('hurt', X(c.s.x) + 14, Y(c.s.y) + 4); } };
}
