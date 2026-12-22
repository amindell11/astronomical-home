// Shared controller, held-out player bot, and player-side descriptor measurement for Neon Round 1.
import {
  DT, SIGHT, createWorld, step, over, foes,
  perceive, gunner, rocksNear, dist, headingOf, aimYaw, wrap, clamp, clearLine, nose, dash, makePlanner, safety
} from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';

const RAD = Math.PI / 180;

// Held-out player bot #3 (in addition to Petri's held-out `cover` and `slash`):
// Orbits like `circle`, reverses orbit direction every 2.4s, and dashes sideways when hit or crowded.
export function makeFeintBot() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null, side = 1, lastFlip = 0, lastTaken = 0;
  return {
    name: 'feint',
    act(w, h) {
      if (w.t - lastFlip >= 2.4) { side = -side; lastFlip = w.t; }
      const all = foes(w);
      if (w.tick % 25 === 0 || !target?.alive) {
        target = all.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
      }
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun;
      const rx = h.x - T.x, ry = h.y - T.y, r = Math.hypot(rx, ry) || 1;
      // Trigger perpendicular dash if newly damaged or crowded close-in
      if ((h.taken > lastTaken + 5 || r < 11) && h.dash <= 0) {
        dash(w, h, -ry * side, rx * side);
        side = -side;
        lastFlip = w.t;
      }
      lastTaken = h.taken;

      const leadPt = (() => {
        const vx = T.vx - h.vx, vy = T.vy - h.vy, dx = T.x - h.x, dy = T.y - h.y;
        let t = Math.hypot(dx, dy) / g.speed;
        for (let i = 0; i < 3; i++) t = Math.hypot(dx + vx * t, dy + vy * t) / g.speed;
        return { x: T.x + vx * t, y: T.y + vy * t };
      })();
      const head = headingOf(leadPt.x - h.x, leadPt.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(
          w, h,
          (q, k, t) => {
            const tx = T.x + T.vx * t, ty = T.y + T.vy * t;
            const qx = q.x - tx, qy = q.y - ty, qr = Math.hypot(qx, qy) || 1;
            const vt = ((q.vx - T.vx) * -qy + (q.vy - T.vy) * qx) / qr;
            return 2 * ((qr - 19) / 8) ** 2 + 2 * ((vt - 17 * side) / 17) ** 2 + safety(q, k, h, rocks, []);
          },
          q => headingOf(T.x - q.x, T.y - q.y)
        );
      }
      h.cmd.thrust = out.thrust;
      h.cmd.strafe = out.strafe;
      h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 82) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Lighter search-time proxy for Petri's training bots (identical cost, 20 planner samples instead of 40)
// Used ONLY during MAP-Elites search; all reported validation uses 100% unmodified BOTS + makeFeintBot.
export function makeFastTrainBot(name) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const weakest = (w, h) => foes(w).reduce((b, f) => { const v = (f.hull + f.shield) + dist(f, h) * 1.5; return !b || v < b.v ? { f, v } : b; }, null)?.f;
  const ring = (q, T, R) => ((Math.hypot(q.x - T.x, q.y - T.y) - R) / 8) ** 2;
  const tangential = (q, T) => { const rx = q.x - T.x, ry = q.y - T.y, r = Math.hypot(rx, ry) || 1; return ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r; };

  const cfg = {
    circle: { pick: nearest, cost: (q, t, T) => 2 * ring(q, T, 18) + 2 * ((tangential(q, T) - 17) / 17) ** 2, disc: false },
    rush:   { pick: weakest, cost: (q, t, T) => 2 * ring(q, T, 7), disc: false },
    kite:   { pick: nearest, cost: (q, t, T, all) => { let c = 1.5 * ring(q, T, 38); for (const f of all) c += 1.5 * Math.max(0, 26 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 26; return c; }, disc: true },
  }[name];

  const plan = makePlanner({ samples: 20 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name,
    act(w, h) {
      if (w.tick % 25 === 0 || !target?.alive) target = cfg.pick(w, h);
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun;
      const dx = T.x - h.x, dy = T.y - h.y, vx = T.vx - h.vx, vy = T.vy - h.vy;
      let tt = Math.hypot(dx, dy) / g.speed;
      for (let i = 0; i < 3; i++) tt = Math.hypot(dx + vx * tt, dy + vy * tt) / g.speed;
      const head = headingOf(T.x + vx * tt - h.x, T.y + vy * tt - h.y);
      if (w.tick % 6 === 0) {
        const rocks = rocksNear(w, h, 40), all = foes(w);
        out = plan.solve(w, h, (q, k, t) => cfg.cost(q, t, { x: T.x + T.vx * t, y: T.y + T.vy * t, vx: T.vx, vy: T.vy }, all, rocks, h) + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      const cool = cfg.disc ? g.kind !== 'heat' || g.heatNow < 80 : true;
      h.cmd.fire = cool && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

export function getFullBot(name) {
  if (name === 'feint') return makeFeintBot();
  return BOTS[name]();
}

export const TRAIN_BOTS = ['circle', 'rush', 'kite'];
export const HELDOUT_BOTS = ['cover', 'slash', 'feint'];
export const ALL_BOTS = [...TRAIN_BOTS, ...HELDOUT_BOTS];

// ---------- Tiny Readable 32-Float 2-Phase Committed Squad Controller ----------
// 16 genes for rival [0..15], 16 genes for minion [16..31], all in [-1, 1].
// Per role (offset o):
//   Phase 0 (Setup):  [0] rad0, [1] tan0, [2] dodge0, [3] rock0, [4] fire0
//   Phase 1 (Commit): [5] rad1, [6] tan1, [7] dodge1, [8] rock1, [9] fire1
//   Timing/Coupling:  [10] holdSec (-1..1 -> 0.35..2.8s), [11] tanMode (-1..1),
//                     [12] bias, [13] tr_dist, [14] tr_noseDiff (inNose - mateInNose), [15] tr_state (ready - hurt)
export const GENOME_LEN = 32;

export function decodeRole(g, off) {
  return {
    p0: { rad: g[off + 0], tan: g[off + 1], dodge: g[off + 2], rock: g[off + 3], fire: g[off + 4] },
    p1: { rad: g[off + 5], tan: g[off + 6], dodge: g[off + 7], rock: g[off + 8], fire: g[off + 9] },
    holdSec: 0.35 + (g[off + 10] + 1) * 0.5 * 2.45,
    tanMode: g[off + 11],
    bias: g[off + 12],
    trDist: g[off + 13],
    trNose: g[off + 14],
    trState: g[off + 15],
  };
}

export function describeGenome(g) {
  const fmtRole = (name, r) => {
    const modeStr = r.tanMode < -0.33 ? 'anti-mate pincer' : r.tanMode > 0.33 ? 'mate-align flow' : 'player-vel intercept';
    const fmtP = (p) => {
      const posture = p.fire < -0.1 ? 'SPRINT(hold-fire)' : `FIRE(r<${Math.round((0.35 + 0.65 * clamp(p.fire, 0, 1)) * 100)}%)`;
      const rad = p.rad > 0.2 ? `close(${p.rad.toFixed(2)})` : p.rad < -0.2 ? `extend(${p.rad.toFixed(2)})` : `holdR(${p.rad.toFixed(2)})`;
      const tan = Math.abs(p.tan) > 0.15 ? `tan(${p.tan.toFixed(2)})` : 'tan(0)';
      const ddg = p.dodge > 0.2 ? `evadeNose(${p.dodge.toFixed(2)})` : p.dodge < -0.2 ? `stepIntoNose(${p.dodge.toFixed(2)})` : 'nose(0)';
      const rk = p.rock > 0.2 ? `rockCover(${p.rock.toFixed(2)})` : p.rock < -0.2 ? `rockPin(${p.rock.toFixed(2)})` : 'rock(0)';
      return `${posture} [${rad}, ${tan}, ${ddg}, ${rk}]`;
    };
    return `${name} (hold=${r.holdSec.toFixed(2)}s, ${modeStr}, trig: b=${r.bias.toFixed(2)} d=${r.trDist.toFixed(2)} noseDiff=${r.trNose.toFixed(2)} st=${r.trState.toFixed(2)}):\n` +
           `    P0: ${fmtP(r.p0)}\n    P1: ${fmtP(r.p1)}`;
  };
  return fmtRole('Rival ', decodeRole(g, 0)) + '\n' + fmtRole('Minion', decodeRole(g, 16));
}

export function makeGenomeBrain(genome, label = 'qd') {
  const roles = { rival: decodeRole(genome, 0), minion: decodeRole(genome, 16) };
  const mem = new Map();

  return {
    name: label,
    act(w, team) {
      // Precompute each ship's own perception (honest occluded sighting) & whether its last sighting puts it in hero nose
      const info = new Map();
      let rivalShip = null;
      for (const s of team) {
        if (s.rank === 'rival') rivalShip = s;
        const p = perceive(w, s);
        const dx = p.x - s.x, dy = p.y - s.y;
        const d = Math.hypot(dx, dy) || 1e-6;
        const rx = dx / d, ry = dy / d; // ship -> perceived player
        const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw); // player forward at last sighting
        // Dot between (player -> ship) and player forward
        const inNose = Math.max(0, (-rx) * pfx + (-ry) * pfy);
        const angFromP = Math.atan2(-dy, -dx); // bearing of ship around player
        info.set(s.id, { p, dx, dy, d, rx, ry, pfx, pfy, inNose, angFromP });
      }

      for (const s of team) {
        let m = mem.get(s.id);
        if (!m) mem.set(s.id, m = { phase: 0, holdLeft: 0, sign: (s.id % 2 === 0 ? 1 : -1) });

        const R = roles[s.rank === 'rival' ? 'rival' : 'minion'];
        const me = info.get(s.id);
        const p = me.p;

        // Local teammate observations (strictly local ships alive)
        let mateInNose = 0;
        let nearMate = null, nearMateD = Infinity;
        for (const o of team) {
          if (o === s) continue;
          const oi = info.get(o.id);
          if (oi.inNose > mateInNose) mateInNose = oi.inNose;
          const dm = Math.hypot(o.x - s.x, o.y - s.y);
          if (dm < nearMateD) { nearMateD = dm; nearMate = o; }
        }
        const refMate = (s.rank === 'minion' && rivalShip && rivalShip !== s) ? rivalShip : nearMate;

        // Committed phase evaluation
        m.holdLeft -= DT;
        if (m.holdLeft <= 0) {
          const gunReady = (s.gun.reloading <= 0 && !s.gun.locked) ? 1 : 0;
          const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
          const selfHurt = 1 - hpFrac;
          const z = R.bias
            + R.trDist * ((24 - me.d) / 18)
            + R.trNose * (me.inNose - mateInNose)
            + R.trState * ((gunReady ? 0.5 : -1.0) - selfHurt);
          m.phase = z > 0 ? 1 : 0;
          m.holdLeft = R.holdSec;
        }

        const P = m.phase === 1 ? R.p1 : R.p0;

        // 1. Radial basis vector (toward perceived player)
        let ax = P.rad * me.rx;
        let ay = P.rad * me.ry;

        // 2. Tangential basis vector around player
        const tx = -me.ry, ty = me.rx; // CCW tangent around player
        let tanSign = m.sign;
        if (R.tanMode < -0.33 && refMate) {
          // Anti-mate pincer: move angularly AWAY from reference mate around player
          const oi = info.get(refMate.id);
          const dAng = wrap(me.angFromP - oi.angFromP);
          tanSign = dAng >= 0 ? 1 : -1;
        } else if (R.tanMode > 0.33 && nearMate) {
          // Co-align tangential flow with nearest mate
          const mVt = nearMate.vx * tx + nearMate.vy * ty;
          if (Math.abs(mVt) > 1.5) tanSign = mVt >= 0 ? 1 : -1;
        } else {
          // Velocity intercept: move toward side the player is sliding toward
          const pVt = p.vx * tx + p.vy * ty;
          if (Math.abs(pVt) > 1.5) tanSign = pVt >= 0 ? 1 : -1;
        }
        ax += P.tan * tanSign * tx;
        ay += P.tan * tanSign * ty;

        // 3. Nose-cone perpendicular step (+ dodge out of player aim, - step into aim to tank/block)
        if (me.inNose > 0.45 && Math.abs(P.dodge) > 0.05) {
          // Perpendicular to player forward, choosing the side ship is already slightly on
          const cross = (-me.dx) * me.pfy - (-me.dy) * me.pfx;
          const sideSign = cross >= 0 ? 1 : -1;
          // Player right vector is (pfy, -pfx)
          const nx = sideSign * me.pfy, ny = -sideSign * me.pfx;
          const gate = (me.inNose - 0.45) / 0.55;
          ax += P.dodge * gate * 1.4 * nx;
          ay += P.dodge * gate * 1.4 * ny;
        }

        // 4. Local asteroid interaction (+ shadow cover behind rock, - pin opposite rock near player)
        const rocks = rocksNear(w, s, 26);
        if (Math.abs(P.rock) > 0.08 && rocks.length > 0) {
          if (P.rock > 0) {
            // Find nearest rock that can shelter us from player
            let bestK = null, bestScore = Infinity;
            for (const k of rocks) {
              const dk = Math.hypot(k.x - s.x, k.y - s.y);
              if (dk < bestScore) { bestScore = dk; bestK = k; }
            }
            if (bestK) {
              // Point on far rim of rock opposite perceived player
              const rpx = bestK.x - p.x, rpy = bestK.y - p.y, rpL = Math.hypot(rpx, rpy) || 1;
              const gx = bestK.x + (rpx / rpL) * (bestK.r + 3.2);
              const gy = bestK.y + (rpy / rpL) * (bestK.r + 3.2);
              const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
              ax += P.rock * 1.3 * (dgx / dgL);
              ay += P.rock * 1.3 * (dgy / dgL);
            }
          } else {
            // Rock-pin: find rock closest to perceived player and push toward the opposite side of player
            let bestK = null, bestD = 26;
            const pRocks = rocksNear(w, p, 24);
            for (const k of pRocks) {
              const dk = Math.hypot(k.x - p.x, k.y - p.y) - k.r;
              if (dk < bestD) { bestD = dk; bestK = k; }
            }
            if (bestK) {
              const rpx = p.x - bestK.x, rpy = p.y - bestK.y, rpL = Math.hypot(rpx, rpy) || 1;
              // Target spot on opposite side of player from rock, at 15u
              const gx = p.x + (rpx / rpL) * 16;
              const gy = p.y + (rpy / rpL) * 16;
              const dgx = gx - s.x, dgy = gy - s.y, dgL = Math.hypot(dgx, dgy) || 1;
              ax += (-P.rock) * 1.3 * (dgx / dgL);
              ay += (-P.rock) * 1.3 * (dgy / dgL);
            }
          }
        }

        // 5. Physical safety repulsion (rocks + wingmen) so ships flow around rocks instead of suiciding
        for (const k of rocks) {
          const rxk = s.x - k.x, ryk = s.y - k.y, L = Math.hypot(rxk, ryk) || 1e-6;
          const gap = L - k.r - s.d.radius;
          if (gap < 5.5) {
            const nx = rxk / L, ny = ryk / L;
            // Predictive velocity into rock
            const vn = -(s.vx * nx + s.vy * ny);
            const push = (5.5 - gap) / 5.5 * (2.6 + Math.max(0, vn) * 0.25);
            ax += nx * push;
            ay += ny * push;
            // Tangential slide to prevent head-on rock wedging
            const cross = (-ny) * ax + nx * ay;
            const sl = cross >= 0 ? 1 : -1;
            ax += (-ny) * sl * push * 0.45;
            ay += nx * sl * push * 0.45;
          }
        }
        for (const o of team) {
          if (o === s) continue;
          const ox = s.x - o.x, oy = s.y - o.y, L = Math.hypot(ox, oy) || 1e-6;
          if (L < 4.5) {
            const push = (4.5 - L) / 4.5 * 2.0;
            ax += (ox / L) * push;
            ay += (oy / L) * push;
          }
        }

        const aMag = Math.hypot(ax, ay);
        const ux = aMag > 1e-4 ? ax / aMag : me.rx;
        const uy = aMag > 1e-4 ? ay / aMag : me.ry;

        // 6. Posture & Fire Discipline:
        //    fire < -0.1 => SPRINT / STALK (nose unlocks to travel direction for full main-engine speed, holds fire!)
        //    fire >= -0.1 => COMBAT (aims at perceived lead via honest gunner, fires inside gene-gated range)
        const sprintMode = P.fire < -0.1 || !s.seesFoe && me.p.age > 1.2;
        if (sprintMode) {
          const wantHead = headingOf(ux, uy);
          s.cmd.yaw = aimYaw(s, wantHead);
          const f = nose(s);
          const fwdDot = f.x * ux + f.y * uy;
          const strDot = f.y * ux - f.x * uy; // right vector is (cos yaw, sin yaw) = (f.y, -f.x)
          s.cmd.thrust = clamp(fwdDot * 1.35, -0.5, 1);
          s.cmd.strafe = clamp(strDot * 1.1, -1, 1);
          s.cmd.fire = false;
        } else {
          const maxFireDist = s.gun.range * (0.35 + 0.65 * clamp(P.fire, 0, 1));
          const holdFire = me.d > maxFireDist;
          gunner(w, s, { hold: holdFire });
          const f = nose(s);
          const fwdDot = f.x * ux + f.y * uy;
          const strDot = f.y * ux - f.x * uy;
          s.cmd.thrust = clamp(fwdDot * 1.4, -1, 1);
          s.cmd.strafe = clamp(strDot * 1.4, -1, 1);
        }
      }
    }
  };
}

// ---------- Instrumented Fight Runner + Player-Side Behavioral Descriptors ----------
function gini(arr) {
  const n = arr.length;
  if (n <= 1) return 0;
  let sum = 0;
  for (let i = 0; i < n; i++) sum += arr[i];
  if (sum <= 1e-9) return 0;
  const s = Float64Array.from(arr).sort();
  let num = 0;
  for (let i = 0; i < n; i++) num += (2 * (i + 1) - n - 1) * s[i];
  return clamp(num / (n * sum), 0, 1);
}

export function runInstrumentedFight({ world, brain, bot, seconds = 35, trace = 0 }) {
  const w = world;
  const frames = [];
  const binDur = 0.5;
  const nBins = Math.ceil(seconds / binDur) + 1;
  const shotBins = new Float64Array(nBins);
  const windowBearings = new Map(); // 2s window index -> array of [ux, uy] of incoming enemy shots/threats
  let prevShotId = w.shotId;
  let enemyShotsFired = 0;
  let rockDmgToHero = 0;
  let rockDmgToFoes = 0;
  let prevEventCount = 0;
  const heroTurnAccum = { sum: 0, count: 0 };

  while (w.t < seconds && !over(w)) {
    bot.act(w, w.hero);
    brain.act(w, foes(w));
    step(w);

    const h = w.hero;
    if (h.alive) {
      heroTurnAccum.sum += Math.abs(h.yawRate);
      heroTurnAccum.count++;
    }

    // Track newly spawned enemy shots from the player's side of the glass
    if (w.shotId > prevShotId) {
      const bIdx = Math.min(nBins - 1, Math.floor(w.t / binDur));
      const wIdx = Math.floor(w.t / 2.0);
      for (let i = w.shots.length - 1; i >= 0; i--) {
        const sh = w.shots[i];
        if (sh.id < prevShotId) break;
        if (sh.by.side === 1) {
          enemyShotsFired++;
          shotBins[bIdx] += 1;
          const dx = sh.by.x - h.x, dy = sh.by.y - h.y, L = Math.hypot(dx, dy) || 1;
          let arr = windowBearings.get(wIdx);
          if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
          arr.push([dx / L, dy / L]);
        }
      }
      prevShotId = w.shotId;
    }

    // Also record railgun beams and rock collision damages from events
    for (let i = prevEventCount; i < w.events.length; i++) {
      const ev = w.events[i];
      if (ev.e === 'beam' && ev.id !== 0) {
        const bIdx = Math.min(nBins - 1, Math.floor(w.t / binDur));
        const wIdx = Math.floor(w.t / 2.0);
        enemyShotsFired += 4;
        shotBins[bIdx] += 4;
        const dx = ev.x - h.x, dy = ev.y - h.y, L = Math.hypot(dx, dy) || 1;
        let arr = windowBearings.get(wIdx);
        if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
        arr.push([dx / L, dy / L]);
      } else if (ev.e === 'hit' && ev.by === -1) {
        if (ev.id === 0) rockDmgToHero += ev.dmg;
        else rockDmgToFoes += ev.dmg;
      }
    }
    prevEventCount = w.events.length;

    // Fallback spatial threat bearings every 0.25s for ships actively threatening player (clear LOS < 35u)
    if (w.tick % 12 === 0 && h.alive) {
      const wIdx = Math.floor(w.t / 2.0);
      for (const f of foes(w)) {
        const d = dist(f, h);
        if (d < 35 && f.seesFoe) {
          let arr = windowBearings.get(wIdx);
          if (!arr) { arr = []; windowBearings.set(wIdx, arr); }
          arr.push([(f.x - h.x) / (d || 1), (f.y - h.y) / (d || 1)]);
        }
      }
    }

    if (trace && w.tick % trace === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0] : null)
      });
    }
  }

  // Player-side Descriptor 1: Incoming Threat Crossfire Index (0 = single front, 1 = 360 surround/pincer)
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
  const bdCrossfire = crossW > 0 ? clamp((crossSum / crossW) / 0.85, 0, 1) : 0;

  // Player-side Descriptor 2: Incoming Fire Cadence / Burstiness (Gini over 0.5s bins from t=1.0s to end)
  const startBin = Math.min(nBins - 1, Math.floor(1.0 / binDur));
  const endBin = Math.max(startBin + 2, Math.min(nBins, Math.ceil(w.t / binDur)));
  const activeBins = shotBins.slice(startBin, endBin);
  const bdBurst = enemyShotsFired >= 4 ? gini(activeBins) : 0;

  const h = w.hero;
  const aliveFoes = foes(w).length;
  const totalFoes = w.ships.length - 1;
  const kills = totalFoes - aliveFoes;

  return {
    won: h.alive && over(w),
    died: !h.alive,
    t: +w.t.toFixed(2),
    taken: +h.taken.toFixed(1),
    dealt: +h.dealt.toFixed(1),
    kills,
    enemies: totalFoes,
    aliveFoes,
    enemyShotsFired,
    rockDmgToHero: +rockDmgToHero.toFixed(1),
    rockDmgToFoes: +rockDmgToFoes.toFixed(1),
    heroMeanTurnRate: heroTurnAccum.count ? +(heroTurnAccum.sum / heroTurnAccum.count).toFixed(3) : 0,
    bdCrossfire: +bdCrossfire.toFixed(4),
    bdBurst: +bdBurst.toFixed(4),
    frames,
    events: w.events,
  };
}
