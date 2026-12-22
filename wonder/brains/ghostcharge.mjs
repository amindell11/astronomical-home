// Bastion ghost charge (Wonder round 9). After 0.7 s without sight of a running player, a ship locks one burn:
// an intercept point from its belief arm, plus 12 u beyond it along the approach. The lock is not re-aimed until reached or 3 s old.
// Arms differ only in the belief used at lock time: guess = own straight extrapolation, last = last seen place, live = true current state.
import today from '../../petri/brains/today.mjs';
import { perceive, clamp } from '../../petri/core.mjs';
export const variants = [
  { arg: 'guess', label: 'Bastion: ghost charge (guess)', note: 'break their view, then stop or reverse', ships: 'bastion' },
  { arg: 'last', label: 'Bastion: ghost charge (last seen)', note: 'control: no extrapolation at lock time', ships: 'bastion' },
  { arg: 'live', label: 'Bastion: ghost charge (3 s truth)', note: 'control: true state at lock time', ships: 'bastion' },
];
export default function ghostcharge(arg = 'guess') {
  const locks = new Map(), lastSeen = new Map(), state = { events: [], locks };
  const belief = (w, s) => {
    const h = w.hero, p = perceive(w, s);
    if (arg === 'live') return { x: h.x, y: h.y, vx: h.vx, vy: h.vy };
    if (arg === 'last') return s.known ? { x: s.known.x, y: s.known.y, vx: 0, vy: 0 } : { x: p.x, y: p.y, vx: 0, vy: 0 };
    return { x: p.x, y: p.y, vx: p.vx, vy: p.vy };
  };
  const update = (w, team) => {
    const h = w.hero, mx = team.reduce((a, o) => a + o.x, 0) / Math.max(1, team.length), my = team.reduce((a, o) => a + o.y, 0) / Math.max(1, team.length);
    const alive = new Set(team.map(s => s.id));
    for (const id of [...locks.keys()]) if (!alive.has(id)) locks.delete(id);
    for (const s of team) {
      if (s.seesFoe) lastSeen.set(s.id, w.t);
      const L = locks.get(s.id);
      if (L) {
        if (Math.hypot(s.x - L.x, s.y - L.y) < 6 || w.t - L.t0 > 3) {
          state.events.push({ e: 'finish', id: s.id, t: w.t, x: L.x, y: L.y, qx: L.qx, qy: L.qy, heroDist: Math.hypot(L.qx - h.x, L.qy - h.y), targetDist: Math.hypot(L.x - h.x, L.y - h.y) });
          locks.delete(s.id);
        } else continue;
      }
      const seenAt = lastSeen.get(s.id); if (seenAt === undefined || s.seesFoe || !s.known) continue;
      const unseen = w.t - seenAt; if (unseen < 0.7 || unseen > 3) continue;
      const kv = Math.hypot(s.known.vx, s.known.vy); if (kv <= 6) continue;
      const away = ((s.known.x - mx) * s.known.vx + (s.known.y - my) * s.known.vy) / (kv * (Math.hypot(s.known.x - mx, s.known.y - my) || 1));
      if (away <= 0.35) continue;
      const B = belief(w, s), far = Math.hypot(s.x - B.x, s.y - B.y), tau = clamp(far / 22, 0.6, 2.2);
      const qx = B.x + B.vx * tau, qy = B.y + B.vy * tau, dx = qx - s.x, dy = qy - s.y, m = Math.hypot(dx, dy) || 1;
      locks.set(s.id, { x: qx + dx / m * 12, y: qy + dy / m * 12, qx, qy, t0: w.t });
      state.events.push({ e: 'start', id: s.id, t: w.t, qx, qy });
    }
  };
  const inner = today('bastion', {
    extra: (w, s) => { const L = locks.get(s.id); return L ? q => 2.4 * Math.min(30, Math.hypot(q.x - L.x, q.y - L.y)) : null; },
    nose: (w, s) => { const L = locks.get(s.id); return L && Math.hypot(L.x - s.x, L.y - s.y) > 8 ? { x: L.x, y: L.y } : null; },
  });
  return {
    name: 'wonder:ghostcharge:' + arg, state,
    act(w, team) { update(w, team); inner.act(w, team); },
    draw(g, w, { X, Y }) { g.strokeStyle = 'rgba(255,93,93,.75)'; g.lineWidth = 2; for (const L of locks.values()) { g.beginPath(); g.arc(X(L.qx), Y(L.qy), 5, 0, 7); g.stroke(); } if (inner.draw) inner.draw(g, w, { X, Y }); },
  };
}
