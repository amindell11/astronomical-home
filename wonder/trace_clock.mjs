// Diagnostic: at the first fire command against the clock pilot, what made the gate pass?
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, clamp, perceive } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
const [seed0 = 28601, N = 8, brainMod] = process.argv.slice(2);
let mk = () => ordinary('shoal-day', { mind: true });
if (brainMod) { const m = await import(brainMod); mk = () => m.default('shoal-day', { mind: true }); }
for (let i = 0; i < +N; i++) {
  const seed = +seed0 + i;
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
  const brain = mk(), h = w.hero;
  h.hull = 1e6; h.x = 400; h.y = 400;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  while (w.t < 10) { for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; } h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w); }
  for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
  const C = brain.state.pile, ang = (i * 2.39996) % (2 * Math.PI), dir = { x: Math.cos(ang), y: Math.sin(ang) };
  h.x = C.x + dir.x * 65; h.y = C.y + dir.y * 65; h.vx = 0; h.vy = 0; h.taken = 0;
  for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
  const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, leaving = false, fired = null, minPile = 1e9, minWreck = 1e9;
  const t0 = w.t;
  while (w.t < t0 + 40 && foes(w).length) {
    if (!leaving && w.t - t0 >= 5) leaving = true;
    const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
    const want = leaving ? { x: dir.x * 20, y: dir.y * 20 } : m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
    if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(want.x || dir.x, want.y || dir.y));
    h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
    brain.act(w, foes(w));
    if (!fired) { const f = foes(w).find(s => s.cmd.fire); if (f) { const p = perceive(w, f); let gp = clamp((14 - Math.hypot(p.x - C.x, p.y - C.y)) / 8, 0, 1), gw = 0, wd = 1e9; for (const v of brain.state.wrecks) { const d = Math.hypot(p.x - v.x, p.y - v.y); wd = Math.min(wd, d); gw = Math.max(gw, clamp((8 - d) / 8, 0, 1)); }
      const team = foes(w), lost = brain.state.teamHP0 ? clamp(1 - team.reduce((a, o) => a + Math.max(0, o.hull) + o.shield, 0) / brain.state.teamHP0, 0, 1) : 0, recent = Math.max(...team.map(o => clamp(1 - o.sinceHit / 3, 0, 1)));
      fired = { t: +(w.t - t0).toFixed(2), leaving, firerD: +dist(f, h).toFixed(1), heroPile: +dist(h, C).toFixed(1), percPile: +Math.hypot(p.x - C.x, p.y - C.y).toFixed(1), percWreck: +wd.toFixed(1), gp: +gp.toFixed(2), gw: +gw.toFixed(2), lost: +lost.toFixed(3), recent: +recent.toFixed(2), sinceHits: team.map(o => +o.sinceHit.toFixed(1)), roped: w.tethers.some(r => r.a === f), speed: +Math.hypot(f.vx, f.vy).toFixed(1) }; } }
    step(w);
    minPile = Math.min(minPile, dist(h, C)); for (const v of brain.state.wrecks) minWreck = Math.min(minWreck, dist(h, v));
  }
  console.log(seed, 'hit', h.taken > 0, 'dmg', Math.round(h.taken), 'minPile', minPile.toFixed(1), 'minWreck', minWreck.toFixed(1), 'firstFire', JSON.stringify(fired));
}
