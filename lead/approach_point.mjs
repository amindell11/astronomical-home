// Where is the player? Squad tracks with the player left out of the picture. 24 panels, 8 with nobody there. Key goes to a file.
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw } from '../petri/core.mjs';
import ordinary from '../wonder/brains/ordinary.mjs';
let r = 918273; const rnd = () => (r = (r * 1103515245 + 12345) % 2147483648) / 2147483648;
const kinds = []; for (const f of ['shoal', 'bastion', 'veil']) for (let i = 0; i < 8; i++) kinds.push({ f, near: i < 6 });
for (let i = kinds.length - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [kinds[i], kinds[j]] = [kinds[j], kinds[i]]; }
const panels = [], key = [];
kinds.forEach((K, i) => {
  const w = createWorld({ seed: 27301 + i, density: .35, aimLoose: 1.8, team: { faction: K.f, minions: 3, rivals: 1 }, range: 20 }), b = ordinary(K.f + '-day', { mind: true }), h = w.hero, plan = makePlanner({ samples: 36 });
  h.hull = 1e6; h.x = 400; h.y = 400; w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  while (w.t < 10) { for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; } h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w); }
  const S = b.state, F = foes(w), C = S.pile ?? (S.A ? { x: (S.A.x + S.B.x) / 2, y: (S.A.y + S.B.y) / 2 } : S.S);
  const ang = rnd() * 2 * Math.PI; if (K.near) { for (const s of F) { s.seen.length = 0; s.known = null; s.seesFoe = false; } h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = h.vy = 0; }
  const tr = []; let out = { thrust: 0, strafe: 0 }, shot = false;
  while (w.t < 40) { const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
    if (K.near && w.tick % 5 === 0) { const rocks = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k) => ((q.vx - dx / m * 8) ** 2 + (q.vy - dy / m * 8) ** 2) / 60 + safety(q, k, h, rocks, []), () => headingOf(dx, dy)); }
    if (!K.near) { for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; } out = { thrust: 0, strafe: 0 }; }
    h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(dx, dy)), fire: false }; b.act(w, foes(w)); if (!K.near) for (const s of foes(w)) s.cmd.fire = false;
    shot ||= foes(w).some(s => s.cmd.fire); step(w); tr.push(foes(w).filter(s => s.rank !== 'salvage').map(s => [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.rank]));
    if (K.near ? (shot || m < 30) : w.t > 15) break; } // stop the instant before a shot, or 30 u out
  const T = tr.slice(-200); panels.push({ C, tr: T, rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]) });
  key.push({ panel: i + 1, faction: K.f, present: K.near, angle: K.near ? +(Math.atan2(h.y - C.y, h.x - C.x) * 180 / Math.PI).toFixed(0) : null, d: +dist(h, C).toFixed(0), t: +(w.t - 10).toFixed(1) });
});
fs.writeFileSync('approach/point_panels.json', JSON.stringify(panels)); fs.writeFileSync('approach/point_key.json', JSON.stringify(key));
console.log('panels', panels.length);
