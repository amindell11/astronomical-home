// Arrival: the second squad comes in around the last place the first squad SAW you, facing it, knowing only that. Everything after arrival is Doubt with all-round eyes.
import { foes, dist, headingOf, rocksNear } from '../../petri/core.mjs';
import doubt from './doubt.mjs';
export const GAP = 6, RING = 55;
export default function arrival(faction = 'bastion', { honest = true, first = 2 } = {}) {
  const b = doubt(faction, { share: 'own', eyes: 'round' }); let late = null, report = null, clear = null, came = null;
  return { name: `arrival:${faction}:${honest ? 'report' : 'today'}`, get state() { return { report, clear, came, late }; }, act(w, team) {
    if (!late) { late = team.slice(first); report = { ...w.briefing }; late.forEach((s, i) => { s.x = 4000 + 40 * i; s.y = 4000; }); }
    const h = w.hero, front = team.filter(s => !late.includes(s));
    if (came === null) { for (const s of late) { s.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; s.vx = s.vy = 0; s.seen.length = 0; s.known = null; }
      for (const s of front) if (s.known && s.known.t > report.t) report = { ...s.known };
      if (!front.length) { clear ??= w.t; if (w.t - clear >= GAP) { came = w.t; const C = honest ? report : { t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: 0 }, a0 = w.rand() * 6.283;
          late.forEach((s, i) => { const a = a0 + (i - (late.length - 1) / 2) * 8 / RING; Object.assign(s, { x: C.x + Math.cos(a) * RING, y: C.y + Math.sin(a) * RING, vx: 0, vy: 0, yawRate: 0, yaw: headingOf(-Math.cos(a), -Math.sin(a)), seen: [], known: { ...C } }); for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); } }); } } }
    b.act(w, came === null ? front : team);
  }, draw(g, w, v) { if (came === null && report) { g.save(); g.strokeStyle = '#ffb454'; g.setLineDash([6, 6]); g.beginPath(); g.arc(v.X(report.x), v.Y(report.y), 3 * v.s, 0, 7); g.stroke(); g.restore(); } b.draw(g, w, v); } };
}
const TEAMS = { bastion: 0, veil: 0, shoal: 0 };
import { createWorld } from '../../petri/core.mjs';
for (const f in TEAMS) { const [R, M] = createWorld({ seed: 1, team: { faction: f, minions: 1, rivals: 1 } }).ships.slice(1).map(s => [s.rank, s.cls, s.gun.name]); TEAMS[f] = [M, M, R, M, M, M]; }
export const variants = ['bastion', 'veil', 'shoal'].flatMap(f => { const n = f[0].toUpperCase() + f.slice(1), o = { arg: f, team: TEAMS[f], density: 0.5 }; return [{ ...o, honest: true, label: n + ': they come where you were last seen', note: 'Kill the first two, then you have 6 s before four more arrive. Move. Tab shows the place they will be told about.' }, { ...o, honest: false, label: n + ': they come where you are', note: 'The comparison: how squads arrive today.' }]; });
