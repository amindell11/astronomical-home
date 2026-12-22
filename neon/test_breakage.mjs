// Empirically demonstrates the exact boundary where "pure crew mass home" breaks without a threat-removal term:
// Same zero-menu single-quantity potential Phi(q) as salvage_field.mjs, but with HERO_MASS_VAL = 0
// (i.e. ships ONLY care about how much of their own living/dead hull mass stays intact, with no credit for neutralizing the player).
import { writeFileSync } from 'node:fs';
import { createWorld, step, over, foes, dist, makePlanner, safety, perceive, gunner, rocksNear, headingOf, aimYaw, clamp, wrap } from '../petri/core.mjs';
import { getFullBot } from './common.mjs';

function pureCrewMassBrain() {
  const minds = new Map();
  const getMind = s => {
    let m = minds.get(s.id);
    if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 36 }), out: { thrust: 0, strafe: 0 }, path: null, aimPt: null });
    return m;
  };
  return {
    name: 'neon:pure_crew_mass_only',
    act(w, team) {
      for (const s of team) {
        const m = getMind(s), p = perceive(w, s);
        const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
        const vuln = 1 / ((0.22 + 0.78 * hpFrac) ** 2);
        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
          const cost = (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
            const rx = q.x - ex, ry = q.y - ey, rH = Math.hypot(rx, ry) || 1e-6;
            const noseOff = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
            const lambdaSelf = 0.45 * (0.28 + 0.95 * Math.exp(-0.5 * noseOff * noseOff)) * Math.exp(-rH / 34) * vuln;
            const eSelf = Math.exp(-lambdaSelf * 1.15); // Pure crew hull survival, HERO_MASS_VAL = 0
            return -6.0 * eSelf + safety(q, k, s, rocks, mates);
          };
          const dx = s.x - p.x, dy = s.y - p.y, L = Math.hypot(dx, dy) || 1;
          m.aimPt = { x: s.x + dx / L * 40, y: s.y + dy / L * 40 };
          m.out = m.plan.solve(w, s, cost, q => headingOf(m.aimPt.x - q.x, m.aimPt.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        if (m.aimPt) s.cmd.yaw = aimYaw(s, headingOf(m.aimPt.x - s.x, m.aimPt.y - s.y));
        s.cmd.fire = false;
      }
    }
  };
}

const out = {};
for (const b of ['circle', 'rush', 'kite']) {
  let taken = 0, shotsFired = 0, maxDist = 0, timeouts = 0;
  for (let sd = 7001; sd <= 7010; sd++) {
    const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const br = pureCrewMassBrain(), bt = getFullBot(b);
    while (w.t < 40 && !over(w)) {
      bt.act(w, w.hero); br.act(w, foes(w)); step(w);
      for (const f of foes(w)) maxDist = Math.max(maxDist, dist(f, w.hero));
    }
    taken += w.hero.taken;
    if (!over(w)) timeouts++;
  }
  out[b] = { meanTaken: +(taken / 10).toFixed(1), timeouts: timeouts / 10, maxMeanSep: +(maxDist).toFixed(0) };
  console.log(`pure_crew_mass (HERO_MASS_VAL=0) vs ${b.padEnd(7)}: meanTaken=${out[b].meanTaken} timeouts=${Math.round(out[b].timeouts * 100)}%`);
}
writeFileSync(new URL('./breakage_pure_mass.json', import.meta.url), JSON.stringify(out, null, 2));
