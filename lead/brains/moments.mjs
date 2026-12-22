// Wonder's three moments. Every faction flies the same base; only the point each ship is pulled to at a moment differs.
// hurt: a mate is wounded. rock: a rock hides the player from me. tail: the player is flying away from us.
import today from '../../petri/brains/today.mjs';
import { clamp, rocksNear, dist } from '../../petri/core.mjs';
import { calfOf } from './calf.mjs';
export const variants = [
  { arg: 'shoal', label: 'Moments: Shoal', note: 'close on the wounded, watch both doors, chase', ships: 'shoal' },
  { arg: 'bastion', label: 'Moments: Bastion', note: 'relieve the wounded, plug the gap, hold ground', ships: 'bastion' },
  { arg: 'veil', label: 'Moments: Veil', note: 'shun the wounded, split around rocks, pace you', ships: 'veil' },
];
const near2 = (s, a, b) => Math.hypot(s.x - a.x, s.y - a.y) < Math.hypot(s.x - b.x, s.y - b.y) ? a : b;
const onto = (s, a, b) => { const dx = b.x - a.x, dy = b.y - a.y, u = clamp(((s.x - a.x) * dx + (s.y - a.y) * dy) / (dx * dx + dy * dy || 1), 0, 1); return { x: a.x + dx * u, y: a.y + dy * u }; };
const U = { shoal: 0.55, bastion: 0.9, veil: 1.35 };
/** The rock hiding the player from s, or null. */
function hider(rocks, s, p) { const dx = p.x - s.x, dy = p.y - s.y, L = dx * dx + dy * dy || 1; for (const r of rocks) { const u = clamp(((r.x - s.x) * dx + (r.y - s.y) * dy) / L, 0, 1); if (Math.hypot(s.x + dx * u - r.x, s.y + dy * u - r.y) < r.r) return r; } return null; }
export function answer(kind, w, s, team, p) {
  const out = [], rocks = rocksNear(w, s, 45), sp = Math.hypot(p.vx, p.vy), c = calfOf(team);
  if (c.s && c.s !== s) { const u = U[kind]; out.push({ why: 'hurt', w: 1.2, at: (t, ex, ey) => ({ x: ex + (c.s.x + c.s.vx * t - ex) * u, y: ey + (c.s.y + c.s.vy * t - ey) * u }) }); }
  const R = hider(rocks, s, p);
  if (R) { const d = Math.hypot(R.x - p.x, R.y - p.y) || 1, nx = (R.x - p.x) / d, ny = (R.y - p.y) / d; let q;
    if (kind === 'shoal') { const o = R.r + 3; q = near2(s, { x: R.x - ny * o, y: R.y + nx * o }, { x: R.x + ny * o, y: R.y - nx * o }); }
    else if (kind === 'bastion') { const o = rocks.filter(r => r !== R).sort((a, b) => dist(a, R) - dist(b, R))[0]; q = o ? onto(s, R, o) : null; }
    else q = near2(s, { x: p.x - ny * 26, y: p.y + nx * 26 }, { x: p.x + ny * 26, y: p.y - nx * 26 });
    if (q) out.push({ why: 'rock', w: 1.2, at: () => q }); }
  const mx = team.reduce((a, o) => a + o.x, 0) / team.length, my = team.reduce((a, o) => a + o.y, 0) / team.length, away = sp > 6 && ((p.x - mx) * p.vx + (p.y - my) * p.vy) / sp > 0.5 * Math.hypot(p.x - mx, p.y - my);
  if (away) { const vx = p.vx / sp, vy = p.vy / sp;
    if (kind === 'shoal') out.push({ why: 'tail', w: 1.2, at: (t, ex, ey) => ({ x: ex - vx * 10, y: ey - vy * 10 }) });
    else if (kind === 'veil') { const r = 26, A = 50 * Math.PI / 180, side = (s.x - p.x) * -vy + (s.y - p.y) * vx > 0 ? 1 : -1, ca = Math.cos(A), sa = Math.sin(A) * side, bx = (vx * ca - vy * sa) * r, by = (vy * ca + vx * sa) * r; out.push({ why: 'tail', w: 1.2, at: (t, ex, ey) => ({ x: ex + bx, y: ey + by }) }); }
    else { const G = rocksNear(w, { x: mx, y: my }, 40).sort((a, b) => Math.hypot(a.x - mx, a.y - my) - Math.hypot(b.x - mx, b.y - my)); if (G[1]) { const q = onto(s, G[0], G[1]); out.push({ why: 'tail', w: 1.2, at: () => q }); } } }
  return out;
}
export default function moments(kind = 'shoal', { base = 'shoal', scale = 1, only } = {}) {
  const why = new Map(), b = today(base, { extra: (w, s, team, p) => { const A = answer(kind, w, s, team, p).filter(a => !only || a.why === only); why.set(s.id, A.map(a => a.why).join(' ')); return A.length ? (q, k, t, ex, ey) => { let J = 0; for (const a of A) { const o = a.at(t, ex, ey); J += scale * a.w * Math.min(30, Math.hypot(q.x - o.x, q.y - o.y)); } return J; } : null; } });
  return { ...b, name: 'moments:' + kind, draw(g, w, { X, Y }) { g.font = '12px system-ui'; g.fillStyle = '#ffd27f'; for (const s of w.ships) if (s.side && s.alive) g.fillText(why.get(s.id) ?? '', X(s.x) + 14, Y(s.y) + 4); } };
}
