// Diagnostic: recompute the stare fire gate at the first shot for one parked-player seed.
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, clamp, perceive, lead, wrap } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
const seed = 610501;
const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
const brain = ordinary('shoal-day', { mind: true }), h = w.hero;
h.hull = 1e6; h.x = 400; h.y = 400;
w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
while (w.t < 10) {
  for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
  h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
}
for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
const S = brain.state, C = S.pile, ang = 0;
const plan = makePlanner({ samples: 36 });
const station = { x: C.x + 35, y: C.y };
h.x = station.x; h.y = station.y; h.vx = 0; h.vy = 0;
console.log('pile', C, 'wrecks', S.wrecks.map(v => [v.x.toFixed(0), v.y.toFixed(0), dist(v, h).toFixed(1)]), 'ships', foes(w).map(s => [s.id, dist(s, h).toFixed(0)]));
let out = { thrust: 0, strafe: 0 };
while (w.t < 16) {
  if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(C.x - h.x, C.y - h.y));
  h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
  brain.act(w, foes(w));
  const firers = foes(w).filter(s => s.cmd.fire);
  if (firers.length || w.tick % 50 === 0) {
    const s = foes(w).slice().sort((a, b) => dist(a, h) - dist(b, h))[0];
    const p = perceive(w, s);
    let gFoot = clamp((14 - Math.hypot(p.x - C.x, p.y - C.y)) / 8, 0, 1);
    for (const v of S.wrecks) gFoot = Math.max(gFoot, clamp((8 - Math.hypot(p.x - v.x, p.y - v.y)) / 8, 0, 1));
    console.log(`t ${(w.t - 10).toFixed(2)} firers ${firers.map(s => s.id)} near id${s.id} d ${dist(s, h).toFixed(1)} range ${s.gun.range} gFoot ${gFoot.toFixed(2)} sinceHit ${s.sinceHit.toFixed(1)} teamHP0 ${S.teamHP0} wreckD ${S.wrecks.map(v => dist(v, h).toFixed(0)).join(',')}`);
    if (firers.length) break;
  }
  step(w);
}
