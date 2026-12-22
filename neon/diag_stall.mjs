// Step 1 Diagnostic: Isolate WHICH exact term in Round 2's single-quantity cost Phi(q) caused
// ships to spend ~62% of time beyond 60 u against kite49, and verify the root-cause fix (no leash!).
// Uses dev pilot block 11001..11012 (NEVER reused for final validation).
import { createWorld, step, foes, dist, makePlanner, safety, perceive, gunner, rocksNear, headingOf, aimYaw, clamp, wrap, lead, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import today from '../petri/brains/today.mjs';
import oldField from './brains/salvage_field.mjs';

function makeLongKite(targetR = 49) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    act(w, h) {
      if (w.tick % 20 === 0 || !target?.alive) target = nearest(w, h);
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40), all = foes(w);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let c = 1.6 * ((Math.hypot(q.x - ex, q.y - ey) - targetR) / 8) ** 2;
          for (const f of all) c += 2.2 * Math.max(0, 47 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 47;
          return c + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.96 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Configurable combat-only Phi(q) to ablate the 3 exact causes of the >60 u stall
function makeDiagBrain({ zeroSelf = false, fixRange = false, fixSightRefresh = false } = {}) {
  const minds = new Map();
  const getMind = s => {
    let m = minds.get(s.id);
    if (!m) minds.set(s.id, m = {
      planHero: makePlanner({ samples: 26, steps: 10, dt: 0.17, knots: 3 }),
      planFree: makePlanner({ samples: 26, steps: 10, dt: 0.17, knots: 3 }),
      out: { thrust: 0, strafe: 0 }, path: null, noseFree: false, freeAimPoint: null,
    });
    return m;
  };
  return {
    act(w, team) {
      for (const s of team) {
        const m = getMind(s), p = perceive(w, s);
        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
          const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
          const vuln = 1 / ((0.22 + 0.78 * hpFrac) ** 2);
          const makeC = (gunAllowed) => (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
            const rx = q.x - ex, ry = q.y - ey, rH = Math.hypot(rx, ry) || 1e-6;
            const angH = Math.atan2(ry, rx);
            let crowd = 0, mateFire = 0;
            for (const om of mates) {
              const gp = om.path[Math.min(k, om.path.length - 1)];
              const da = wrap(angH - Math.atan2(gp.y - ey, gp.x - ex)) / 0.78;
              crowd += Math.exp(-0.5 * da * da);
              const gr = Math.hypot(gp.x - ex, gp.y - ey);
              if (gr < 30.6) mateFire += Math.exp(-0.5 * ((gr - 16) / 11) ** 2);
            }
            const spF = 1 / (1 + 0.55 * crowd);
            let eHero, eSelf;
            if (!fixRange) {
              // Original R2 cost terms
              const myFire = (!gunAllowed || rH > s.gun.range * 1.02) ? 0
                : Math.exp(-0.5 * ((rH - 16) / 11) ** 2) * (0.25 + 0.75 * clamp((s.gun.range * 1.02 - rH) / 8, 0, 1)) * spF;
              const closeGrad = 0.14 * Math.exp(-Math.max(0, rH - 16) / 26);
              eHero = 2.4 * ((1 - Math.exp(-0.58 * (mateFire + myFire))) + closeGrad);
              const noseOff = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
              const lambdaSelf = 0.45 * (0.28 + 0.95 * Math.exp(-0.5 * noseOff * noseOff)) * Math.exp(-rH / 34) * vuln / (1 + 0.35 * mateFire);
              eSelf = zeroSelf ? 0 : Math.exp(-lambdaSelf * 1.15);
            } else {
              // Root-cause fix: time-to-engage P_kill(t_engage) with NO hard cliff + physical L_threat=18u < L_approach!
              // Smoothly values reaching firing position (and gives firing bonus only when nose is aimed inside range)
              const tEngage = Math.max(0, rH - 16) / 28;
              const reachFactor = Math.exp(-0.52 * tEngage) * spF;
              const fireBonus = (gunAllowed && rH < s.gun.range * 1.02) ? 0.55 * Math.exp(-0.5 * ((rH - 16) / 10) ** 2) * spF : 0;
              eHero = 2.6 * (1 - Math.exp(-0.60 * (mateFire + 0.55 * reachFactor + fireBonus)));
              // Hero laser threat decays cleanly outside nose cone & inside 22 u (L_threat < L_approach -> ZERO repulsive hill!)
              const noseOff = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48;
              const inNose = Math.exp(-0.5 * noseOff * noseOff);
              const lambdaSelf = 0.38 * (0.12 + 0.88 * inNose) * Math.exp(-rH / 20) * Math.min(3.5, vuln) / (1 + 0.4 * mateFire);
              eSelf = zeroSelf ? 0 : Math.exp(-lambdaSelf * 0.9);
            }
            return -6.0 * (eHero + eSelf) + safety(q, k, s, rocks, mates);
          };
          const cH = makeC(true), cF = makeC(false);
          const eps = 3.0, qB = { x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw };
          const gx = -(cF({ ...qB, x: s.x + eps }, 0, 0.3) - cF({ ...qB, x: s.x - eps }, 0, 0.3)) / (2 * eps);
          const gy = -(cF({ ...qB, y: s.y + eps }, 0, 0.3) - cF({ ...qB, y: s.y - eps }, 0, 0.3)) / (2 * eps);
          const gL = Math.hypot(gx, gy);
          const spT = gL > 1e-4 ? { x: s.x + gx / gL * 40, y: s.y + gy / gL * 40 } : { x: p.x, y: p.y };
          const sH = m.planHero.solve(w, s, cH, (q, t) => headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y));
          const sF = m.planFree.solve(w, s, cF, q => headingOf(spT.x - q.x, spT.y - q.y));
          const bias = m.noseFree ? -0.15 : 0.15;
          if (sF.cost + bias < sH.cost) { m.out = sF; m.path = sF.path; m.noseFree = true; m.freeAimPoint = spT; }
          else { m.out = sH; m.path = sH.path; m.noseFree = false; m.freeAimPoint = null; }
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        if (m.noseFree && m.freeAimPoint) { s.aim.tracked = s.seesFoe ? s.aim.tracked + 0.02 : 0; s.cmd.yaw = aimYaw(s, headingOf(m.freeAimPoint.x - s.x, m.freeAimPoint.y - s.y)); s.cmd.fire = false; }
        else gunner(w, s);
      }
    }
  };
}

const arms = [
  ['today:shoal', () => today('shoal')],
  ['R2_old_combat', () => oldField('control_combat')],
  ['R2_ablate_noSelf', () => makeDiagBrain({ zeroSelf: true, fixRange: false })],
  ['R3_fixed_Phi', () => makeDiagBrain({ zeroSelf: false, fixRange: true })],
];

for (const [name, mk] of arms) {
  for (const [bn, mkB] of [['kite49', () => makeLongKite(49)], ['kite38', () => BOTS.kite()], ['rush', () => BOTS.rush()]]) {
    let cl = 0, di = 0, un = 0, tk = 0, far = 0, ticks = 0, tSum = 0;
    for (let sd = 11001; sd <= 11012; sd++) {
      const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const b = mk(), p = mkB();
      while (w.t < 90 && w.hero.alive && foes(w).length) {
        p.act(w, w.hero); b.act(w, foes(w)); step(w);
        if (w.tick % 10 === 0) for (const s of foes(w)) { ticks++; if (dist(s, w.hero) > 60) far++; }
      }
      if (!w.hero.alive) di++; else if (!foes(w).length) cl++; else un++;
      tk += w.hero.taken; tSum += w.t;
    }
    console.log(`${name.padEnd(18)} ${bn.padEnd(7)} clr=${String(Math.round(cl/12*100)).padStart(3)}% died=${String(Math.round(di/12*100)).padStart(3)}% unfin=${String(Math.round(un/12*100)).padStart(3)}% dmg=${(tk/12).toFixed(0).padStart(3)} t=${(tSum/12).toFixed(0).padStart(2)}s >60u=${String(Math.round(far/ticks*100)).padStart(2)}%`);
  }
}
