// Paired ablation controls (Lead's board rule: same brain minus the one mechanism claimed to cause the behaviour).
// Evaluates top evolved elites on unseen seeds 101..110 against all 6 bots under 4 single-term ablations.
import { readFileSync, writeFileSync } from 'node:fs';
import {
  DT, createWorld, perceive, gunner, rocksNear, headingOf, aimYaw, wrap, clamp, nose
} from '../petri/core.mjs';
import {
  ALL_BOTS, getFullBot, decodeRole, runInstrumentedFight
} from './common.mjs';

const TEST_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110];

// Identical to common.mjs:makeGenomeBrain, with explicit single-term ablation switches
function makeAblatedBrain(genome, { lockNose = false, freezePhase0 = false, mirrorRoles = false, zeroRock = false } = {}) {
  const g = genome.slice();
  if (mirrorRoles) {
    for (let i = 0; i < 16; i++) g[16 + i] = g[i];
  }
  if (zeroRock) {
    g[3] = 0; g[8] = 0; g[19] = 0; g[24] = 0;
  }
  const roles = { rival: decodeRole(g, 0), minion: decodeRole(g, 16) };
  const mem = new Map();

  return {
    name: 'ablated',
    act(w, team) {
      const info = new Map();
      let rivalShip = null;
      for (const s of team) {
        if (s.rank === 'rival') rivalShip = s;
        const p = perceive(w, s);
        const dx = p.x - s.x, dy = p.y - s.y;
        const d = Math.hypot(dx, dy) || 1e-6;
        const rx = dx / d, ry = dy / d;
        const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw);
        const inNose = Math.max(0, (-rx) * pfx + (-ry) * pfy);
        const angFromP = Math.atan2(-dy, -dx);
        info.set(s.id, { p, dx, dy, d, rx, ry, pfx, pfy, inNose, angFromP });
      }

      for (const s of team) {
        let m = mem.get(s.id);
        if (!m) mem.set(s.id, m = { phase: 0, holdLeft: 0, sign: (s.id % 2 === 0 ? 1 : -1) });
        const R = roles[s.rank === 'rival' ? 'rival' : 'minion'];
        const me = info.get(s.id);
        const p = me.p;

        let mateInNose = 0, nearMate = null, nearMateD = Infinity;
        for (const o of team) {
          if (o === s) continue;
          const oi = info.get(o.id);
          if (oi.inNose > mateInNose) mateInNose = oi.inNose;
          const dm = Math.hypot(o.x - s.x, o.y - s.y);
          if (dm < nearMateD) { nearMateD = dm; nearMate = o; }
        }
        const refMate = (s.rank === 'minion' && rivalShip && rivalShip !== s) ? rivalShip : nearMate;

        m.holdLeft -= DT;
        if (m.holdLeft <= 0) {
          if (freezePhase0) {
            m.phase = 0;
          } else {
            const gunReady = (s.gun.reloading <= 0 && !s.gun.locked) ? 1 : 0;
            const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
            const z = R.bias + R.trDist * ((24 - me.d) / 18) + R.trNose * (me.inNose - mateInNose) + R.trState * ((gunReady ? 0.5 : -1.0) - (1 - hpFrac));
            m.phase = z > 0 ? 1 : 0;
          }
          m.holdLeft = R.holdSec;
        }
        const P = m.phase === 1 ? R.p1 : R.p0;

        let ax = P.rad * me.rx, ay = P.rad * me.ry;
        const tx = -me.ry, ty = me.rx;
        let tanSign = m.sign;
        if (R.tanMode < -0.33 && refMate) {
          tanSign = wrap(me.angFromP - info.get(refMate.id).angFromP) >= 0 ? 1 : -1;
        } else if (R.tanMode > 0.33 && nearMate) {
          const mVt = nearMate.vx * tx + nearMate.vy * ty;
          if (Math.abs(mVt) > 1.5) tanSign = mVt >= 0 ? 1 : -1;
        } else {
          const pVt = p.vx * tx + p.vy * ty;
          if (Math.abs(pVt) > 1.5) tanSign = pVt >= 0 ? 1 : -1;
        }
        ax += P.tan * tanSign * tx;
        ay += P.tan * tanSign * ty;

        if (me.inNose > 0.45 && Math.abs(P.dodge) > 0.05) {
          const cross = (-me.dx) * me.pfy - (-me.dy) * me.pfx;
          const sideSign = cross >= 0 ? 1 : -1;
          const gate = (me.inNose - 0.45) / 0.55;
          ax += P.dodge * gate * 1.4 * sideSign * me.pfy;
          ay += P.dodge * gate * 1.4 * (-sideSign * me.pfx);
        }

        const rocks = rocksNear(w, s, 26);
        if (Math.abs(P.rock) > 0.08 && rocks.length > 0) {
          if (P.rock > 0) {
            let bestK = null, bestScore = Infinity;
            for (const k of rocks) { const dk = Math.hypot(k.x - s.x, k.y - s.y); if (dk < bestScore) { bestScore = dk; bestK = k; } }
            if (bestK) {
              const rpx = bestK.x - p.x, rpy = bestK.y - p.y, rpL = Math.hypot(rpx, rpy) || 1;
              const gx = bestK.x + (rpx / rpL) * (bestK.r + 3.2), gy = bestK.y + (rpy / rpL) * (bestK.r + 3.2);
              const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
              ax += P.rock * 1.3 * (dgx / dgL); ay += P.rock * 1.3 * (dgy / dgL);
            }
          } else {
            let bestK = null, bestD = 26;
            for (const k of rocksNear(w, p, 24)) { const dk = Math.hypot(k.x - p.x, k.y - p.y) - k.r; if (dk < bestD) { bestD = dk; bestK = k; } }
            if (bestK) {
              const rpx = p.x - bestK.x, rpy = p.y - bestK.y, rpL = Math.hypot(rpx, rpy) || 1;
              const gx = p.x + (rpx / rpL) * 16, gy = p.y + (rpy / rpL) * 16;
              const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
              ax += (-P.rock) * 1.3 * (dgx / dgL); ay += (-P.rock) * 1.3 * (dgy / dgL);
            }
          }
        }

        for (const k of rocks) {
          const rxk = s.x - k.x, ryk = s.y - k.y, L = Math.hypot(rxk, ryk) || 1e-6;
          const gap = L - k.r - s.d.radius;
          if (gap < 5.5) {
            const nx = rxk / L, ny = ryk / L;
            const vn = -(s.vx * nx + s.vy * ny);
            const push = (5.5 - gap) / 5.5 * (2.6 + Math.max(0, vn) * 0.25);
            ax += nx * push; ay += ny * push;
            const sl = ((-ny) * ax + nx * ay) >= 0 ? 1 : -1;
            ax += (-ny) * sl * push * 0.45; ay += nx * sl * push * 0.45;
          }
        }
        for (const o of team) {
          if (o === s) continue;
          const ox = s.x - o.x, oy = s.y - o.y, L = Math.hypot(ox, oy) || 1e-6;
          if (L < 4.5) { const push = (4.5 - L) / 4.5 * 2.0; ax += (ox / L) * push; ay += (oy / L) * push; }
        }

        const aMag = Math.hypot(ax, ay);
        const ux = aMag > 1e-4 ? ax / aMag : me.rx, uy = aMag > 1e-4 ? ay / aMag : me.ry;

        const sprintMode = !lockNose && (P.fire < -0.1 || (!s.seesFoe && me.p.age > 1.2));
        if (sprintMode) {
          s.cmd.yaw = aimYaw(s, headingOf(ux, uy));
          const f = nose(s);
          s.cmd.thrust = clamp((f.x * ux + f.y * uy) * 1.35, -0.5, 1);
          s.cmd.strafe = clamp((f.y * ux - f.x * uy) * 1.1, -1, 1);
          s.cmd.fire = false;
        } else {
          const maxFireDist = s.gun.range * (0.35 + 0.65 * clamp(P.fire, 0, 1));
          const holdFire = (P.fire < -0.1) || (me.d > maxFireDist);
          gunner(w, s, { hold: holdFire });
          const f = nose(s);
          s.cmd.thrust = clamp((f.x * ux + f.y * uy) * 1.4, -1, 1);
          s.cmd.strafe = clamp((f.y * ux - f.x * uy) * 1.4, -1, 1);
        }
      }
    }
  };
}

const val = JSON.parse(readFileSync(new URL('./validation_summary.json', import.meta.url), 'utf8'));
const byKey = Object.fromEntries(val.val42.evaluated.map(c => [c.key, c]));
const targets = [...new Set([val.highlights.bestKiteKiller, val.highlights.bestAmbush, val.highlights.topOverall].filter(Boolean))];

const conditions = [
  ['full', {}],
  ['no_nose_unlock', { lockNose: true }],
  ['no_2phase', { freezePhase0: true }],
  ['no_role_split', { mirrorRoles: true }],
  ['no_rock_gene', { zeroRock: true }],
];

const report = {};
console.log('=== Paired Ablation Controls (seeds 101..110, all 6 bots) ===');
for (const key of targets) {
  const cell = byKey[key];
  report[key] = {};
  console.log(`\nCell (${key}):`);
  for (const [cname, opts] of conditions) {
    let allWin = 0, allTaken = 0, allCF = 0, allBu = 0, kiteWin = 0, circleWin = 0, feintWin = 0;
    for (const botName of ALL_BOTS) {
      let wSum = 0, tSum = 0, cfSum = 0, buSum = 0;
      for (const seed of TEST_SEEDS) {
        const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
        const r = runInstrumentedFight({ world: w, brain: makeAblatedBrain(cell.genome, opts), bot: getFullBot(botName), seconds: 45 });
        if (r.won) wSum++;
        tSum += r.taken; cfSum += r.bdCrossfire; buSum += r.bdBurst;
      }
      const n = TEST_SEEDS.length;
      allWin += wSum / n; allTaken += tSum / n; allCF += cfSum / n; allBu += buSum / n;
      if (botName === 'kite') kiteWin = wSum / n;
      if (botName === 'circle') circleWin = wSum / n;
      if (botName === 'feint') feintWin = wSum / n;
    }
    const nb = ALL_BOTS.length;
    report[key][cname] = {
      meanHeroWin: +(allWin / nb).toFixed(3),
      meanTaken: +(allTaken / nb).toFixed(1),
      kiteWin: +kiteWin.toFixed(2),
      circleWin: +circleWin.toFixed(2),
      feintWin: +feintWin.toFixed(2),
      cf: +(allCF / nb).toFixed(3),
      burst: +(allBu / nb).toFixed(3),
    };
    const m = report[key][cname];
    console.log(
      `  ${cname.padEnd(15)} heroWin=${(m.meanHeroWin*100).toFixed(0).padStart(3)}%  taken=${m.meanTaken.toFixed(1).padStart(5)}  kiteWin=${(m.kiteWin*100).toFixed(0).padStart(3)}%  circleWin=${(m.circleWin*100).toFixed(0).padStart(3)}%  feintWin=${(m.feintWin*100).toFixed(0).padStart(3)}%  CF=${m.cf.toFixed(2)}  Bu=${m.burst.toFixed(2)}`
    );
  }
}

writeFileSync(new URL('./controls_results.json', import.meta.url), JSON.stringify(report, null, 2));
console.log('\nSaved controls_results.json');
