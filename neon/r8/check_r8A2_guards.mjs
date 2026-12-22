// Verify fetchFix: true vs false on exact Round 7 clock5s (rock-avoiding planner) & quiet_pass across Block R8-A2 (641101..641148, n=48).
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, wrap } from '../../petri/core.mjs';
import shoal from '../brains/shoal.mjs';
import { getR5Player } from '../r5_harness.mjs';
import { mean, median } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 641101 + i);

function runClock5sAndQuiet(fetchFix) {
  let cHit = 0, cShot = 0, qHit = 0, qShot = 0;
  const nose30 = [];
  for (let i = 0; i < SEEDS.length; i++) {
    const seed = SEEDS[i];
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
    const b = shoal('shoal', { homeSafe: false, fetchFix }), h = w.hero;
    h.x = 400; h.y = 400; h.vx = 0; h.vy = 0;
    w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const C = b.stats().pile;
    const ang = (i * 2.39996) % (2 * Math.PI), ux = Math.cos(ang), uy = Math.sin(ang);
    h.x = C.x + ux * 65; h.y = C.y + uy * 65; h.vx = 0; h.vy = 0; h.yaw = headingOf(-ux, -uy);
    for (const k of rocksNear(w, h, 4)) { const L = dist(h, k) || 1; h.x = k.x + (h.x - k.x) / L * (k.r + 4); h.y = k.y + (h.y - k.y) / L * (k.r + 4); }
    h.taken = 0;
    const plan = makePlanner({ samples: 32 }); let out = { thrust: 0, strafe: 0 };
    const t0 = w.t; let got30 = false, e0 = w.events.length, tookShot = false;
    while (w.t - t0 < 30 && h.alive) {
      const leaving = (w.t - t0) >= 5.0;
      const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
      const want = leaving ? { x: ux * 20, y: uy * 20 } : (m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 });
      if (w.tick % 5 === 0) {
        const R = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(want.x || ux, want.y || uy));
      }
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
      b.act(w, foes(w)); step(w);
      if (!got30 && dist(h, C) <= 32) {
        got30 = true;
        const F = foes(w);
        if (F.length) nose30.push(mean(F.map(s => Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI)));
      }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.id === 0 && e.by > 0) tookShot = true;
      }
    }
    if (h.taken > 0) cHit++;
    if (tookShot) cShot++;

    const w2 = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b2 = shoal('shoal', { homeSafe: false, fetchFix }), p2 = getR5Player('quiet_pass', b2);
    while (w2.t < 35 && w2.hero.alive) { p2.act(w2, w2.hero); b2.act(w2, foes(w2)); step(w2); }
    if (w2.hero.taken > 0) qHit++;
    if (b2.stats().shotsFiredAtHero > 0) qShot++;
  }
  return { clockHit: cHit, clockShot: cShot, medNose30Deg: median(nose30), quietHit: qHit, quietShot: qShot };
}

for (const ff of [false, true]) {
  const r = runClock5sAndQuiet(ff);
  console.log(`fetchFix=${String(ff).padEnd(5)} | clock5s hit=${r.clockHit}/48 shot=${r.clockShot}/48 nose30=${r.medNose30Deg} deg | quiet_pass hit=${r.quietHit}/48 shot=${r.quietShot}/48`);
}
