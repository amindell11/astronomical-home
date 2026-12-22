// v2 Controller & Player-Side Descriptors after Run 1A forensic diagnosis:
// Fixes: (1) Newtonian velocity-matching servo (eliminates overshoot past 30u Ripper range);
//        (2) Automatic out-of-range nose-unlocked sprint + phase-gated sprint/hold-fire;
//        (3) Evolvable Petri tether() harpoon gene (ablatable for Lead's paired control!);
//        (4) Stable player-side descriptors: bdCrossfire (proven r=0.97) x bdRange (incoming threat distance).
import {
  DT, createWorld, step, over, foes,
  perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, wrap, clamp, nose
} from '../petri/core.mjs';
import { ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeFastTrainBot } from './common.mjs';

export { ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeFastTrainBot };

// 34-float readable genome:
//   Rival  [0..15]: P0(radSpeed, tanSpeed, dodge, rock, fireRange), P1(same 5),
//                   holdSec, tanMode, bias, trDist, trNose, trState
//   Minion [16..31]: same 16
//   Squad Coupling [32..33]: harpoonGene (-1..1: <0 off, >=0 hook inside 10..22u),
//                            pullGene (-1..1: <-0.33 drag to rock, mid perpendicular anchor, >0.33 pull opposite mate)
export const GENOME_LEN_V2 = 34;

export function decodeRoleV2(g, off) {
  return {
    p0: { rad: g[off + 0], tan: g[off + 1], dodge: g[off + 2], rock: g[off + 3], fire: g[off + 4] },
    p1: { rad: g[off + 5], tan: g[off + 6], dodge: g[off + 7], rock: g[off + 8], fire: g[off + 9] },
    holdSec: 0.4 + (g[off + 10] + 1) * 0.5 * 2.4,
    tanMode: g[off + 11],
    bias: g[off + 12],
    trDist: g[off + 13],
    trNose: g[off + 14],
    trState: g[off + 15],
  };
}

export function describeGenomeV2(g) {
  const fmtRole = (name, r) => {
    const modeStr = r.tanMode < -0.33 ? 'anti-mate pincer' : r.tanMode > 0.33 ? 'mate-align flow' : 'vel-intercept';
    const fmtP = (p) => {
      const posture = p.fire < -0.25 ? 'SPRINT(hold-fire)' : `FIRE(r<${Math.round((0.40 + 0.60 * clamp((p.fire + 0.25) / 1.25, 0, 1)) * 100)}%)`;
      const rad = p.rad > 0.15 ? `close(${p.rad.toFixed(2)})` : p.rad < -0.15 ? `extend(${p.rad.toFixed(2)})` : `holdR(${p.rad.toFixed(2)})`;
      const tan = Math.abs(p.tan) > 0.15 ? `tan(${p.tan.toFixed(2)})` : 'tan(0)';
      const ddg = p.dodge > 0.2 ? `evadeNose(${p.dodge.toFixed(2)})` : p.dodge < -0.2 ? `tankNose(${p.dodge.toFixed(2)})` : 'nose(0)';
      const rk = p.rock > 0.2 ? `rockCover(${p.rock.toFixed(2)})` : p.rock < -0.2 ? `rockPin(${p.rock.toFixed(2)})` : 'rock(0)';
      return `${posture} [${rad}, ${tan}, ${ddg}, ${rk}]`;
    };
    return `${name} (hold=${r.holdSec.toFixed(2)}s, ${modeStr}, trig: b=${r.bias.toFixed(2)} d=${r.trDist.toFixed(2)} noseDiff=${r.trNose.toFixed(2)} st=${r.trState.toFixed(2)}):\n` +
           `    P0: ${fmtP(r.p0)}\n    P1: ${fmtP(r.p1)}`;
  };
  const hGene = g[32], pGene = g[33];
  const hStr = hGene < 0 ? 'OFF' : `ON (hook<${(11 + hGene * 11).toFixed(0)}u, pull=${pGene < -0.33 ? 'drag-to-rock' : pGene > 0.33 ? 'yank-opposite-mate' : 'anchor-spin'})`;
  return fmtRole('Rival ', decodeRoleV2(g, 0)) + '\n' + fmtRole('Minion', decodeRoleV2(g, 16)) + `\nHarpoon: ${hStr}`;
}

export function makeGenomeBrainV2(genome, label = 'qd2', ablate = {}) {
  const g = genome.slice();
  if (ablate.mirrorRoles) { for (let i = 0; i < 16; i++) g[16 + i] = g[i]; }
  if (ablate.zeroRock) { g[3] = 0; g[8] = 0; g[19] = 0; g[24] = 0; }
  if (ablate.noHarpoon) { g[32] = -1; }

  const roles = { rival: decodeRoleV2(g, 0), minion: decodeRoleV2(g, 16) };
  const harpoonGene = g[32];
  const pullGene = g[33];
  const mem = new Map();

  return {
    name: label,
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
        if (!m) mem.set(s.id, m = { phase: 0, holdLeft: 0, sign: (s.id % 2 === 0 ? 1 : -1), hCd: 0 });
        m.hCd = Math.max(0, m.hCd - DT);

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
          if (ablate.freezePhase0) {
            m.phase = 0;
          } else {
            const gunReady = (s.gun.reloading <= 0 && !s.gun.locked) ? 1 : 0;
            const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
            const z = R.bias
              + R.trDist * ((22 - me.d) / 16)
              + R.trNose * (me.inNose - mateInNose)
              + R.trState * ((gunReady ? 0.5 : -1.0) - (1 - hpFrac));
            m.phase = z > 0 ? 1 : 0;
          }
          m.holdLeft = R.holdSec;
        }

        const P = m.phase === 1 ? R.p1 : R.p0;
        const maxSp = s.d.maxSpeed;
        const rocks = rocksNear(w, s, 26);

        // Optional physical harpoon tether() (honest sightline + range check + 7.5s cooldown)
        const myTether = w.tethers.find(r => r.a === s && r.b === w.hero);
        if (harpoonGene >= 0 && !myTether && m.hCd <= 0 && s.seesFoe) {
          const hookR = 11 + harpoonGene * 11; // 11..22u
          if (me.d <= hookR && me.d >= 5 && w.tethers.filter(r => r.b === w.hero).length < 2) {
            tether(w, s, w.hero, { len: Math.max(7, me.d - 1), reel: 1.5, min: 7, stiffness: 950, damping: 130, maxForce: 5200, snap: 11, seconds: 5.5 });
            m.hCd = 7.5;
          }
        }

        // Build desired RELATIVE velocity in world space (matched to perceived player velocity!)
        let vrx = 0, vry = 0;

        // If currently tethering the hero, add the evolved pull direction!
        if (myTether) {
          if (pullGene < -0.33 && rocks.length > 0) {
            // Pull toward nearest rock to hero
            let nearK = null, nearD = Infinity;
            for (const k of rocks) { const dk = Math.hypot(k.x - p.x, k.y - p.y); if (dk < nearD) { nearD = dk; nearK = k; } }
            if (nearK) {
              const gx = nearK.x - s.x, gy = nearK.y - s.y, gL = Math.hypot(gx, gy) || 1;
              vrx += (gx / gL) * maxSp * 1.1;
              vry += (gy / gL) * maxSp * 1.1;
            }
          } else if (pullGene > 0.33 && refMate) {
            // Yank away from reference mate (stretch player into mate's crossfire!)
            const gx = s.x - refMate.x, gy = s.y - refMate.y, gL = Math.hypot(gx, gy) || 1;
            vrx += (gx / gL) * maxSp * 1.1;
            vry += (gy / gL) * maxSp * 1.1;
          } else {
            // Anchor-spin perpendicular away from player velocity
            const tx = -me.ry * m.sign, ty = me.rx * m.sign;
            vrx += (tx - 0.5 * me.rx) * maxSp;
            vry += (ty - 0.5 * me.ry) * maxSp;
          }
        } else {
          // 1. Radial velocity component (intercepts retreating targets instead of losing to their escape velocity!)
          const pRadV = p.vx * me.rx + p.vy * me.ry; // >0 if player is moving away from us
          let radV;
          if (P.rad > 0) {
            radV = Math.max(0, pRadV) + P.rad * maxSp * 1.1;
            if (me.d < 9) radV = pRadV + (me.d - 6.5) * 3.0; // soft stop inside 9u to avoid self-ramming
          } else {
            radV = Math.min(0, pRadV) + P.rad * maxSp * 1.1;
          }
          vrx += radV * me.rx;
          vry += radV * me.ry;

          // 2. Tangential velocity component around perceived player (all-mates angular repulsion when tanMode < -0.33)
          const tx = -me.ry, ty = me.rx;
          let tanSign = m.sign;
          if (R.tanMode < -0.33 && team.length > 1) {
            let push = 0;
            for (const o of team) {
              if (o === s) continue;
              const dAng = wrap(me.angFromP - info.get(o.id).angFromP);
              push += (dAng >= 0 ? 1 : -1) * Math.exp(-Math.abs(dAng) / 1.15);
            }
            if (Math.abs(push) > 0.05) tanSign = push >= 0 ? 1 : -1;
          } else if (R.tanMode > 0.33 && nearMate) {
            const mVt = nearMate.vx * tx + nearMate.vy * ty;
            if (Math.abs(mVt) > 1.5) tanSign = mVt >= 0 ? 1 : -1;
          } else {
            const pVt = p.vx * tx + p.vy * ty;
            if (Math.abs(pVt) > 1.5) tanSign = pVt >= 0 ? 1 : -1;
          }
          const pTanV = p.vx * tx + p.vy * ty;
          vrx += (pTanV * 0.5 + P.tan * maxSp * 1.05 * tanSign) * tx;
          vry += (pTanV * 0.5 + P.tan * maxSp * 1.05 * tanSign) * ty;

          // 3. Nose-cone perpendicular dodge/tank
          if (me.inNose > 0.45 && Math.abs(P.dodge) > 0.05) {
            const cross = (-me.dx) * me.pfy - (-me.dy) * me.pfx;
            const sideSign = cross >= 0 ? 1 : -1;
            const gate = (me.inNose - 0.45) / 0.55;
            vrx += P.dodge * gate * maxSp * 1.1 * sideSign * me.pfy;
            vry += P.dodge * gate * maxSp * 1.1 * (-sideSign * me.pfx);
          }

          // 4. Local asteroid coupling (+ shadow cover, - opposite-rock pin)
          if (Math.abs(P.rock) > 0.08 && rocks.length > 0) {
            if (P.rock > 0) {
              let bestK = null, bestD = Infinity;
              for (const k of rocks) { const dk = Math.hypot(k.x - s.x, k.y - s.y); if (dk < bestD) { bestD = dk; bestK = k; } }
              if (bestK) {
                const rpx = bestK.x - p.x, rpy = bestK.y - p.y, rpL = Math.hypot(rpx, rpy) || 1;
                const gx = bestK.x + (rpx / rpL) * (bestK.r + 3.4), gy = bestK.y + (rpy / rpL) * (bestK.r + 3.4);
                const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
                const gain = Math.min(1, dgL / 10);
                vrx += P.rock * maxSp * 1.05 * gain * (dgx / dgL);
                vry += P.rock * maxSp * 1.05 * gain * (dgy / dgL);
              }
            } else {
              let bestK = null, bestD = 26;
              for (const k of rocksNear(w, p, 24)) { const dk = Math.hypot(k.x - p.x, k.y - p.y) - k.r; if (dk < bestD) { bestD = dk; bestK = k; } }
              if (bestK) {
                const rpx = p.x - bestK.x, rpy = p.y - bestK.y, rpL = Math.hypot(rpx, rpy) || 1;
                const gx = p.x + (rpx / rpL) * 15, gy = p.y + (rpy / rpL) * 15;
                const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
                const gain = Math.min(1, dgL / 10);
                vrx += (-P.rock) * maxSp * 1.05 * gain * (dgx / dgL);
                vry += (-P.rock) * maxSp * 1.05 * gain * (dgy / dgL);
              }
            }
          }
        }

        // World desired velocity (note: radial & tangential terms already incorporate p.vel!)
        let vdx = vrx;
        let vdy = vry;

        // 5. Predictive rock & wingman safety velocity repulsion
        for (const k of rocks) {
          const rxk = s.x - k.x, ryk = s.y - k.y, L = Math.hypot(rxk, ryk) || 1e-6;
          const gap = L - k.r - s.d.radius;
          if (gap < 6.0) {
            const nx = rxk / L, ny = ryk / L;
            const vn = -(s.vx * nx + s.vy * ny);
            const push = ((6.0 - gap) / 6.0) * (maxSp * 1.3 + Math.max(0, vn) * 1.2);
            vdx += nx * push;
            vdy += ny * push;
            const sl = ((-ny) * vdx + nx * vdy) >= 0 ? 1 : -1;
            vdx += (-ny) * sl * push * 0.4;
            vdy += nx * sl * push * 0.4;
          }
        }
        for (const o of team) {
          if (o === s) continue;
          const ox = s.x - o.x, oy = s.y - o.y, L = Math.hypot(ox, oy) || 1e-6;
          if (L < 4.8) {
            const push = ((4.8 - L) / 4.8) * maxSp * 0.8;
            vdx += (ox / L) * push;
            vdy += (oy / L) * push;
          }
        }

        const vdMag = Math.hypot(vdx, vdy);
        if (vdMag > maxSp) { vdx *= maxSp / vdMag; vdy *= maxSp / vdMag; }

        // Newtonian velocity-matching error vector dv = v_des - s.vel
        const dvx = vdx - s.vx, dvy = vdy - s.vy;
        const dvMag = Math.hypot(dvx, dvy);

        // 6. Nose-unlocked sprint posture vs aimed combat posture!
        const maxFireDist = s.gun.range * (0.40 + 0.60 * clamp((P.fire + 0.25) / 1.25, 0, 1));
        const outOfReach = me.d > s.gun.range * 0.95 && P.rad > 0.1;
        const explicitSprint = P.fire < -0.25;
        const tetheredPull = Boolean(myTether);
        const sprintMode = !ablate.lockNose && (explicitSprint || outOfReach || tetheredPull || (!s.seesFoe && me.p.age > 1.0));

        if (sprintMode) {
          const wantHead = dvMag > 2.5 ? headingOf(dvx, dvy) : headingOf(vdx, vdy);
          s.cmd.yaw = aimYaw(s, wantHead);
          const f = nose(s);
          const fwdE = f.x * dvx + f.y * dvy;
          const strE = f.y * dvx - f.x * dvy;
          s.cmd.thrust = clamp(fwdE / 5.5, -0.5, 1);
          s.cmd.strafe = clamp(strE / 5.5, -1, 1);
          s.cmd.fire = false;
        } else {
          const holdFire = explicitSprint || (me.d > maxFireDist);
          gunner(w, s, { hold: holdFire });
          const f = nose(s);
          const fwdE = f.x * dvx + f.y * dvy;
          const strE = f.y * dvx - f.x * dvy;
          s.cmd.thrust = clamp(fwdE / 5.0, -1, 1);
          s.cmd.strafe = clamp(strE / 4.0, -1, 1);
        }
      }
    }
  };
}

// Instrumented fight measuring BOTH stable player-side descriptors:
//   bdCrossfire: 2s-window circular dispersion of incoming enemy fire/threats on the player [0=front wall, 1=360 surround]
//   bdRange:     mean engagement distance of incoming enemy fire/threats from the player [0=knife-fight <=9u, 1=standoff >=32u]
export function runFightV2({ world, brain, bot, seconds = 38, trace = 0 }) {
  const w = world;
  const frames = [];
  const windowBearings = new Map();
  let prevShotId = w.shotId;
  let enemyShotsFired = 0;
  let rangeSum = 0, rangeW = 0;
  let rockDmgToHero = 0, rockDmgToFoes = 0, harpoonCount = 0;
  let prevEv = 0;

  while (w.t < seconds && !over(w)) {
    bot.act(w, w.hero);
    brain.act(w, foes(w));
    step(w);
    const h = w.hero;

    if (w.shotId > prevShotId) {
      const wIdx = Math.floor(w.t / 2.0);
      for (let i = w.shots.length - 1; i >= 0; i--) {
        const sh = w.shots[i];
        if (sh.id < prevShotId) break;
        if (sh.by.side === 1) {
          enemyShotsFired++;
          const dx = sh.by.x - h.x, dy = sh.by.y - h.y, L = Math.hypot(dx, dy) || 1;
          let arr = windowBearings.get(wIdx);
          if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
          arr.push([dx / L, dy / L]);
          rangeSum += L; rangeW += 1;
        }
      }
      prevShotId = w.shotId;
    }

    for (let i = prevEv; i < w.events.length; i++) {
      const ev = w.events[i];
      if (ev.e === 'hit' && ev.by === -1) {
        if (ev.id === 0) rockDmgToHero += ev.dmg;
        else rockDmgToFoes += ev.dmg;
      } else if (ev.e === 'hook' && ev.id === 0) {
        harpoonCount++;
      } else if (ev.e === 'beam' && ev.id !== 0) {
        const wIdx = Math.floor(w.t / 2.0);
        const dx = ev.x - h.x, dy = ev.y - h.y, L = Math.hypot(dx, dy) || 1;
        let arr = windowBearings.get(wIdx);
        if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
        arr.push([dx / L, dy / L]);
        rangeSum += L * 4; rangeW += 4;
        enemyShotsFired += 4;
      }
    }
    prevEv = w.events.length;

    if (w.tick % 12 === 0 && h.alive) {
      const wIdx = Math.floor(w.t / 2.0);
      for (const f of foes(w)) {
        const d = dist(f, h);
        if (d < 42 && f.seesFoe) {
          let arr = windowBearings.get(wIdx);
          if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
          arr.push([(f.x - h.x) / (d || 1), (f.y - h.y) / (d || 1)]);
          rangeSum += d * 0.25; rangeW += 0.25;
        }
      }
    }

    if (trace && w.tick % trace === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.b.rank]),
      });
    }
  }

  let crossSum = 0, crossW = 0;
  for (const arr of windowBearings.values()) {
    if (arr.length < 2) continue;
    let sx = 0, sy = 0;
    for (const [ux, uy] of arr) { sx += ux; sy += uy; }
    const R = Math.hypot(sx, sy) / arr.length;
    const wgt = Math.min(arr.length, 20);
    crossSum += (1 - R) * wgt;
    crossW += wgt;
  }
  const bdCrossfire = crossW > 0 ? clamp((crossSum / crossW) / 0.80, 0, 1) : 0;
  const meanRange = rangeW > 0 ? rangeSum / rangeW : 35;
  const bdRange = clamp((meanRange - 9) / 23, 0, 1); // 9u -> 0.0 (knife fight), 32u -> 1.0 (standoff)

  const h = w.hero;
  const aliveFoes = foes(w).length;
  const totalFoes = w.ships.length - 1;
  return {
    won: h.alive && over(w),
    died: !h.alive,
    t: +w.t.toFixed(2),
    taken: +h.taken.toFixed(1),
    dealt: +h.dealt.toFixed(1),
    kills: totalFoes - aliveFoes,
    enemies: totalFoes,
    aliveFoes,
    enemyShotsFired,
    rockDmgToHero: +rockDmgToHero.toFixed(1),
    rockDmgToFoes: +rockDmgToFoes.toFixed(1),
    harpoonCount,
    meanRange: +meanRange.toFixed(1),
    bdCrossfire: +bdCrossfire.toFixed(4),
    bdRange: +bdRange.toFixed(4),
    frames,
    events: w.events,
  };
}
