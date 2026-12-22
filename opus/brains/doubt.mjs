// Doubt: a pilot only sees ahead, and the nose points at where THAT pilot thinks you are. Squad cost is today's, untouched.
// share: 'pool' everyone knows what anyone knows. 'own' only your own eyes. 'gaze' when you have looked where you thought they were and they are gone, believe what the nearest mate in view believes, right or wrong.
// eyes: 'round' is Petri's stock all-round sight, 'ahead' is a 120 degree cone plus 10 u. Being shot always tells you where it came from.
import { clearLine, dist, headingOf, wrap, foes, perceive } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
const CONE = Math.PI / 3;
export const inView = (w, s, p, near = 10) => { const d = Math.hypot(p.x - s.x, p.y - s.y); return d < near || Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw)) < CONE; };
export default function doubt(faction = 'shoal', { share = 'gaze', eyes = 'ahead' } = {}) {
  const M = new Map(), log = { knows: [], split: [] }; let ev = 0;
  const mind = s => { let m = M.get(s.id); if (!m) M.set(s.id, m = { at: -1, gone: false, sweep: null }); return m; };
  const inner = today(faction, { nose: (w, s) => mind(s).sweep });
  return { name: `doubt:${faction}:${share}:${eyes}`, log, minds: M, act(w, team) {
    const h = w.hero, by = new Map(team.map(s => [s.id, s]));
    for (const s of team) { const l = s.seen.at(-1), m = mind(s); if (l && l.t > m.at) { m.at = l.t; if (eyes === 'ahead' && !inView(w, s, h)) { s.seen.pop(); s.seesFoe = false; } } }
    for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hit' && e.by === 0) by.get(e.id)?.seen.push({ t: e.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }); }
    const P = new Map(team.map(s => [s.id, perceive(w, s)]));
    if (share === 'pool') { let b = null; for (const s of team) if (s.known && (!b || s.known.t > b.t)) b = s.known; if (b) for (const s of team) s.known = b; }
    if (w.tick % 5 === 0) for (const s of team) { const m = mind(s), p = P.get(s.id), look = p.age > 0.7 && inView(w, s, p, 0) && clearLine(w, s, p); if (p.age < 0.7) m.gone = false; else if (look) m.gone = true;
      m.sweep = null; if (!m.gone) continue;
      if (share === 'gaze') { const o = team.filter(o => o !== s && !mind(o).gone && clearLine(w, s, o)).sort((a, b) => dist(a, s) - dist(b, s))[0]; if (o?.known && o.known !== s.known) { s.known = o.known; const q = perceive(w, s); if (!(inView(w, s, q, 0) && clearLine(w, s, q)) || q.age < 0.7) { m.gone = false; continue; } } }
      const a = s.yaw + 1.7; m.sweep = { x: s.x - Math.sin(a) * 30, y: s.y + Math.cos(a) * 30 }; }
    if (w.tick % 5 === 0 && w.t > 3) for (const s of team) log.knows.push(perceive(w, s).age < 1 ? 1 : 0);
    inner.act(w, team);
  }, draw(ctx, w) { for (const s of foes(w)) { const p = perceive(w, s), m = mind(s); ctx.save(); ctx.globalAlpha = 0.5; ctx.strokeStyle = m.gone ? '#888' : p.age > 1 ? '#fa3' : '#4cf'; ctx.lineWidth = 0.15; ctx.beginPath(); ctx.moveTo(s.x, s.y); ctx.lineTo(p.x, p.y); ctx.stroke(); ctx.restore(); } } };
}
