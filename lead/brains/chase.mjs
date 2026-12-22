// Wonder's three pursuits. When you run, each faction wants one different point. The rest is one shared base.
import today from '../../petri/brains/today.mjs';
import { clamp, nose } from '../../petri/core.mjs';
export const variants = [
  { arg: 'trailer', label: 'Chase: Shoal, the trailer', note: 'run from them and swing your nose', ships: 'shoal' },
  { arg: 'shoulder', label: 'Chase: Bastion, the shoulder', note: 'run from them, then brake', ships: 'bastion' },
  { arg: 'pacer', label: 'Chase: Veil, the pacer', note: 'run from them and turn into one', ships: 'veil' },
];
const OF = { trailer: 'shoal', shoulder: 'bastion', pacer: 'veil' };
export default function chase(arg = 'trailer', { base, pull = 1.6, free = true, when = () => true } = {}) {
  const sides = new Map(), on = new Map(), aim = new Map();
  const b = today(base ?? OF[arg] ?? 'shoal', { extra: arg === 'none' ? undefined : (w, s, team, p) => {
    const sp = Math.hypot(p.vx, p.vy), mx = team.reduce((a, o) => a + o.x, 0) / team.length, my = team.reduce((a, o) => a + o.y, 0) / team.length, D = Math.hypot(p.x - mx, p.y - my) || 1;
    const run = when(w, s, p) && sp > 6 && ((p.x - mx) * p.vx + (p.y - my) * p.vy) / (sp * D) > 0.35; on.set(s.id, run); if (!run) { aim.delete(s.id); return null; }
    const ux = p.vx / sp, uy = p.vy / sp, far = Math.hypot(s.x - p.x, s.y - p.y), tau = clamp(far / 22, 0.6, 2.2);
    if (!sides.has(s.id)) sides.set(s.id, (s.x - p.x) * -uy + (s.y - p.y) * ux > 0 ? 1 : -1); const k = sides.get(s.id);
    const at = arg === 'trailer' ? (t, ex, ey) => { const a = p.yaw + p.yawRate * Math.min(t, 0.4); return [ex + Math.sin(a) * 12, ey - Math.cos(a) * 12]; }
      : arg === 'shoulder' ? (t, ex, ey) => [ex + ux * 15, ey + uy * 15]
      : (t, ex, ey) => [ex - uy * k * 24, ey + ux * k * 24];
    aim.set(s.id, at);
    return (q, i, t, ex, ey) => { const [x, y] = at(t, ex, ey); return pull * Math.min(30, Math.hypot(q.x - x, q.y - y)); };
  }, nose: !free ? undefined : (w, s, p) => {
    // Nose first while out of place, nose on you once there.
    const at = aim.get(s.id); if (!at) return null; const T = 0.8, [x, y] = at(T, p.x + p.vx * T, p.y + p.vy * T);
    return Math.hypot(x - s.x - s.vx * T * 0.5, y - s.y - s.vy * T * 0.5) > 9 ? { x, y } : null;
  } });
  return { ...b, name: 'lead:' + arg, draw(g, w, { X, Y }) { g.font = '12px system-ui'; g.fillStyle = '#ffd27f'; for (const s of w.ships) if (s.side && s.alive && on.get(s.id)) g.fillText(arg, X(s.x) + 14, Y(s.y) + 4); } };
}
