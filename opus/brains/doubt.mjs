// Doubt: a pilot only sees ahead, and the nose points at where THAT pilot thinks you are. Squad cost is today's, untouched.
// share: 'live' is the shipped rule: own eyes, plus 3 s of your true position after losing sight. 'own' only your own eyes, carried forward 1.5 s. 'ear' the fresher sighting passes between ships within 18 u, a hop every 0.25 s. 'pool' everyone knows what anyone knows. 'gaze' when you have looked where you thought they were and they are gone, believe what the nearest mate in view believes, right or wrong.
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
    for (const s of team) { const l = s.seen.at(-1), m = mind(s); if (l && l.t > m.at) { m.at = l.t; if (eyes === 'ahead' && !inView(w, s, h)) { s.seen.pop(); s.seesFoe = false; } else m.saw = l.t; }
      if (share === 'live' && m.saw !== undefined && w.t - m.saw > 0.03 && w.t - m.saw < 3) { const t = w.t - 0.02; s.seen.push({ t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }); m.at = t; } }
    for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hit' && e.by === 0) by.get(e.id)?.seen.push({ t: e.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }); }
    for (const s of team) perceive(w, s);
    if (share === 'pool') { let b = null; for (const s of team) if (s.known && (!b || s.known.t > b.t)) b = s.known; if (b) for (const s of team) s.known = b; }
    if (share === 'ear' && w.tick % 12 === 0) { const now = team.map(s => s.known); for (const s of team) team.forEach((o, i) => { if (o !== s && dist(o, s) < 18 && now[i] && (!s.known || now[i].t > s.known.t + 1e-6)) s.known = now[i]; }); }
    if (eyes === 'ahead' && w.tick % 5 === 0) for (const s of team) { const m = mind(s), p = perceive(w, s), look = p.age > 0.7 && inView(w, s, p, 0) && clearLine(w, s, p); if (p.age < 0.7) m.gone = false; else if (look) m.gone = true;
      m.sweep = null; if (!m.gone) continue;
      if (share === 'gaze') { const o = team.filter(o => o !== s && !mind(o).gone && clearLine(w, s, o)).sort((a, b) => dist(a, s) - dist(b, s))[0]; if (o?.known && o.known !== s.known) { s.known = o.known; const q = perceive(w, s); if (!(inView(w, s, q, 0) && clearLine(w, s, q)) || q.age < 0.7) { m.gone = false; continue; } } }
      const a = s.yaw + 1.7; m.sweep = { x: s.x - Math.sin(a) * 30, y: s.y + Math.cos(a) * 30 }; }
    if (w.tick % 5 === 0 && w.t > 3) for (const s of team) log.knows.push(perceive(w, s).age < 1 ? 1 : 0);
    inner.act(w, team);
  }, draw(g, w, { X, Y, s: z }) { for (const s of foes(w)) { const p = perceive(w, s), m = mind(s), c = m.gone ? '#8a97a8' : p.age > 0.7 ? '#ffb454' : '#7fd4ff'; g.save(); g.globalAlpha = 0.7; g.strokeStyle = c; g.lineWidth = 1.5; g.setLineDash(p.age > 0.7 ? [5, 5] : []); g.beginPath(); g.moveTo(X(s.x), Y(s.y)); g.lineTo(X(p.x), Y(p.y)); g.stroke(); g.setLineDash([]); g.beginPath(); g.arc(X(p.x), Y(p.y), 1.6 * z, 0, 7); g.stroke(); g.restore(); } } };
}
const NOW = { share: 'live', eyes: 'round' }, NEW = { share: 'gaze', eyes: 'ahead' };
export const variants = ['Veil', 'Shoal', 'Bastion'].flatMap(f => [{ arg: f.toLowerCase(), density: 0.6, ...NEW, label: f + ': looks where its mates look', note: 'They only see ahead. Get behind a rock and come out the other side. Tab shows where each one thinks you are.' }, { arg: f.toLowerCase(), density: 0.6, ...NOW, label: f + ': the same, with the eyes they have today', note: 'The comparison. All-round sight, and 3 s of your true position after losing you.' }]);
