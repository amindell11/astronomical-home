// Neon Round 2: Zero-Menu Single-Quantity Flight Cost + Same-Fight Graft Cannibalization.
// ZERO action menu, ZERO choice.kind, ZERO role IDs, ZERO morale flags, ZERO HP thresholds.
// Every ship runs the exact same MPC planner minimizing ONE continuous scalar potential:
//   J(q) = -6 * Phi(q) + safety(q)
// where Phi(q) = E[recovered/grafted cousin mass] + E[hero threat removed] + E[own surviving mass]
// (all in units of ship-masses). Hauling, screening, hunting, role-swapping, and turning the nose
// away from the player all emerge solely from which trajectory lowers J(q) most.
//
// Same-fight cost (zero spawn waves, zero timers, works anywhere in infinite space):
// A dead cousin hull must be physically towed >= TOW_DIST (16 u) on a live cable AND pulled
// clear of the player (dist >= CLEAR_R = 34 u). Once towed clear, the hauler welds the dead
// cousin's plating, thruster, and gun onto itself and turns right back into the same fight.
import {
  DT, makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, clamp, nose, wrap, clearLine
} from '../petri/core.mjs';

export const variants = [
  {
    arg: 'graft_field',
    label: 'Neon R2 · Zero-Menu Self-Feeding Graft',
    note: 'No menu, no roles, no timers, no waves: one flight-cost potential; corpses towed 16 u & >34 u clear of you weld onto the hauler and return stronger.',
    ships: 'shoal',
  },
  {
    arg: 'escape_field',
    label: 'Neon R2 · Zero-Menu Self-Feeding Escape',
    note: 'Menu-free twin of R1 self-feeding: same single flight-cost potential, hauler escapes with dead cousin once towed clear instead of grafting.',
    ships: 'shoal',
  },
  {
    arg: 'control_nograft_return',
    label: 'Neon R2 · Control (Tow & Return, No Upgrade)',
    note: 'Paired control: identical zero-menu potential and physical tow, but hauler returns without the graft upgrade.',
    ships: 'shoal',
  },
  {
    arg: 'control_combat',
    label: 'Neon R2 · Control (Pure Combat, No Dead Hulls)',
    note: 'Paired control: identical zero-menu single-quantity MPC, no dead-cousin hulls.',
    ships: 'shoal',
  },
  {
    arg: 'graft_freeyaw',
    label: 'Neon R2 · Rim-Graft (9D freeYaw Stress Test)',
    note: 'Exact same single potential using makePlanner({ freeYaw: true }) directly instead of dual-heading comparison.',
    ships: 'shoal',
  },
];

export const TOW_DIST = 16;   // physical distance dead hull must be towed on a live cable (no timer!)
export const CLEAR_R = 34;    // distance clear of player required to weld/escape (works anywhere in space!)

// Grounded physical constants (units: ship-masses of 215 t, seconds, metres)
const MASS_UNIT = 215;
const THREAT_LAMBDA = 0.45;  // ~Vanguard DPS / Valis effective HP (1/s)
const BASE_DECAY = 0.30;     // time discount on uncompleted tows so unguarded corpses pull closest ship
const GRAFT_MASS_VAL = 4.2;  // value of a dead cousin hull (mass + salvaged twin-bolted drive/gun)
const HERO_MASS_VAL = 2.4;   // value of neutralizing the Vanguard threat

function makeDeadCousin(id, srcShip) {
  return {
    id,
    side: 2,
    rank: 'salvage',
    kind: 'cousin',
    cls: 'DeadCousin',
    alive: true,
    grafted: false,
    extracted: false,
    towedDist: 0,
    x: srcShip.x,
    y: srcShip.y,
    vx: srcShip.vx * 0.4,
    vy: srcShip.vy * 0.4,
    yaw: srcShip.yaw,
    yawRate: 0,
    d: { mass: srcShip.d.mass, radius: srcShip.d.radius * 1.15, linearDrag: 0.42, maxSpeed: 24 },
    pullX: 0,
    pullY: 0,
  };
}

export function applyGraft(w, hauler, cousin) {
  if (!hauler._clonedDefs) {
    hauler.d = { ...hauler.d };
    hauler.gun = { ...hauler.gun };
    hauler.aim = { ...hauler.aim };
    hauler._clonedDefs = true;
    hauler._grafts = 0;
  }
  hauler._grafts++;
  // Weld cousin's hull plates, capacitor, booster thruster, and twin-bolted Ripper onto hauler
  hauler.d.hull += 55;
  hauler.hull = Math.min(hauler.d.hull, hauler.hull + 75);
  hauler.d.shield += 40;
  hauler.shield = hauler.d.shield;
  hauler.d.radius = Math.min(2.2, hauler.d.radius + 0.30);
  hauler.d.maxSpeed += 9.0;       // Valis 33 -> 42 -> 51 u/s (runs down Vanguard's 25 u/s!)
  hauler.d.fwd += 4000;
  hauler.d.maxStrafe += 1400;
  hauler.gun.range += 12;         // 30 -> 42 -> 54 u
  hauler.gun.speed += 15;         // 60 -> 75 -> 90 u/s faster bolt velocity
  hauler.gun.dmg += 3.5;          // Twin-bolted Ripper punch
  hauler.gun.rate = Math.max(0.042, hauler.gun.rate * 0.55); // Twin-linked fire cadence
  hauler.gun.ammo = (hauler.gun.ammo ?? 24) + 18;
  hauler.gun.left = hauler.gun.ammo;
  hauler.gun.reloading = 0;
  hauler.aim.wander *= 0.65;      // Heavier stabilized hull frame tightens twin-gun recoil
  hauler.aim.start *= 0.7;
  w.events.push({ t: w.t, e: 'graft', id: hauler.id, cousinId: cousin.id, grafts: hauler._grafts, x: hauler.x, y: hauler.y });
}

export default function salvageField(arg = 'graft_field') {
  const isCombatCtrl = arg === 'control_combat';
  const isEscape = arg === 'escape_field';
  const useFreeYaw = arg === 'graft_freeyaw';
  const enableGraftUpgrade = arg === 'graft_field' || arg === 'graft_freeyaw';

  const cousins = [];
  const knownAliveIds = new Set();
  let initialized = false;
  let lastTick = -1;
  let escapedCount = 0;
  let graftsCompleted = 0;
  let rimDeliveries = 0;

  // Emergent behavioral telemetry (strictly observational — NEVER read by ship control!)
  const obsRole = new Map();
  const obsSwaps = [];
  const minds = new Map();

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        planHero: makePlanner({ samples: useFreeYaw ? 48 : 26, steps: 10, dt: 0.17, knots: 3, freeYaw: useFreeYaw }),
        planFree: useFreeYaw ? null : makePlanner({ samples: 26, steps: 10, dt: 0.17, knots: 3, freeYaw: false }),
        out: { thrust: 0, strafe: 0, yaw: 0 },
        path: null,
        noseFree: false,
        freeAimPoint: null,
        hCd: 0,
        dropTimer: 0,
        lastPhi: 0,
      };
      minds.set(s.id, m);
    }
    return m;
  };

  function syncDeadCousins(w, team) {
    if (!initialized) {
      for (const s of team) knownAliveIds.add(s.id);
      initialized = true;
    }
    if (isCombatCtrl) return;
    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (!s.alive && knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        if (!s._escaped) {
          cousins.push(makeDeadCousin(200 + s.id, s));
        }
      }
    }
  }

  function tickCousins(w, team) {
    if (isCombatCtrl || w.tick === lastTick) return;
    lastTick = w.tick;
    for (const c of cousins) { c.pullX = 0; c.pullY = 0; }
    const towedBy = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a.alive) {
        towedBy.set(r.b.id, r.a);
        const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
        if (L > r.len) {
          const nx = dx / L, ny = dy / L;
          const sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
          const pull = clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce);
          r.b.pullX -= nx * pull / r.b.d.mass;
          r.b.pullY -= ny * pull / r.b.d.mass;
        }
      }
    }
    const drag = 1 / (1 + 0.42 * DT);
    for (const c of cousins) {
      if (!c.alive) continue;
      const ox = c.x, oy = c.y;
      // Dead cousin hull is 215 t of solid steel: absorbs shots passing through it (physical haul shield!)
      w.shots = w.shots.filter(b => {
        const dx = b.x - c.x, dy = b.y - c.y;
        const rr = c.d.radius + 0.5;
        if (dx * dx + dy * dy < rr * rr) {
          c.hitFlash = 0.14;
          return false;
        }
        return true;
      });
      if (c.hitFlash > 0) c.hitFlash = Math.max(0, c.hitFlash - DT);
      c.vx = c.vx * drag + c.pullX * DT;
      c.vy = c.vy * drag + c.pullY * DT;
      const sp = Math.hypot(c.vx, c.vy);
      if (sp > c.d.maxSpeed) { c.vx *= c.d.maxSpeed / sp; c.vy *= c.d.maxSpeed / sp; }
      c.x += c.vx * DT; c.y += c.vy * DT;
      for (const rock of rocksNear(w, c, c.d.radius)) {
        const dx = c.x - rock.x, dy = c.y - rock.y, L = Math.hypot(dx, dy) || 1e-6;
        const pen = rock.r + c.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L;
        c.x += nx * pen; c.y += ny * pen;
        const vn = c.vx * nx + c.vy * ny;
        if (vn < 0) { c.vx -= 1.3 * vn * nx; c.vy -= 1.3 * vn * ny; }
      }
      const hauler = towedBy.get(c.id);
      if (hauler) {
        c.towedDist += Math.hypot(c.x - ox, c.y - oy);
        if (c.towedDist >= TOW_DIST && dist(c, w.hero) >= CLEAR_R) {
          c.alive = false;
          c.extracted = true;
          rimDeliveries++;
          w.tethers = w.tethers.filter(r => r.b !== c);
          if (isEscape) {
            w.events.push({ t: w.t, e: 'extract', id: c.id, x: c.x, y: c.y });
            hauler._escaped = true;
            hauler.alive = false;
            escapedCount++;
            w.events.push({ t: w.t, e: 'escape', id: hauler.id });
          } else if (enableGraftUpgrade) {
            c.grafted = true;
            graftsCompleted++;
            applyGraft(w, hauler, c);
          } else {
            w.events.push({ t: w.t, e: 'extract', id: c.id, x: c.x, y: c.y });
          }
        }
      }
    }
  }

  // ---------- ONE CONTINUOUS SCALAR POTENTIAL Phi(q, k, t) — ZERO ACTION MENU ----------
  function makeCost(w, s, team, liveCousins, p, rocks, mates, myTowCousin, gunAllowed) {
    const myMass = (s.d.mass / MASS_UNIT) * (1 + 0.45 * (s._grafts ?? 0));
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    const vuln = 1 / ((0.22 + 0.78 * hpFrac) ** 2);
    const optR = 16;

    const mateTowByCousin = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a !== s && r.a.alive) {
        mateTowByCousin.set(r.b.id, r.a);
      }
    }

    const firePressureAt = (px, py, ex, ey, range, spreadOk) => {
      const rx = px - ex, ry = py - ey, r = Math.hypot(rx, ry) || 1e-6;
      if (r > range * 1.02) return 0; // real gun range cutoff -> ships outside range sprint nose-free!
      const inRng = Math.exp(-0.5 * ((r - optR) / 11) ** 2);
      const closeEnough = clamp((range * 1.02 - r) / 8, 0, 1);
      return inRng * (0.25 + 0.75 * closeEnough) * spreadOk;
    };

    return (q, k, t) => {
      const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
      const rx = q.x - ex, ry = q.y - ey, rH = Math.hypot(rx, ry) || 1e-6;
      const angH = Math.atan2(ry, rx);

      let aimFactor = gunAllowed ? 1 : 0;
      if (useFreeYaw) {
        const aimErr = Math.abs(wrap(headingOf(ex - q.x, ey - q.y) - q.yaw));
        aimFactor = Math.exp(-0.5 * (aimErr / 0.45) ** 2);
      }

      let crowd = 0;
      let mateFireSum = 0;
      for (const om of mates) {
        const gp = om.path[Math.min(k, om.path.length - 1)];
        const gx = gp.x - ex, gy = gp.y - ey;
        const da = wrap(angH - Math.atan2(gy, gx)) / 0.78;
        crowd += Math.exp(-0.5 * da * da);
        if (!om.noseFree && !om.towing) {
          mateFireSum += firePressureAt(gp.x, gp.y, ex, ey, om.range, 1.0);
        }
      }
      const spreadFactor = 1 / (1 + 0.55 * crowd);
      const myFire = myTowCousin ? 0 : aimFactor * firePressureAt(q.x, q.y, ex, ey, s.gun.range, spreadFactor);

      // 1. Expected dead-cousin mass towed clear & grafted (hauling + screening both emerge from this ONE sum!)
      let eCousins = 0;
      for (const c of liveCousins) {
        const towedByMe = myTowCousin === c;
        const mateHauler = mateTowByCousin.get(c.id) ?? null;

        let cx = c.x + c.vx * t, cy = c.y + c.vy * t;
        let estTowed = c.towedDist;
        if (towedByMe) {
          const dqc = Math.hypot(q.x - c.x, q.y - c.y) || 1e-6;
          const pullFrac = clamp((dqc - 5.2) / 9, 0, 0.9);
          cx = c.x + (q.x - c.x) * pullFrac;
          cy = c.y + (q.y - c.y) * pullFrac;
          estTowed += Math.hypot(cx - c.x, cy - c.y);
        } else if (mateHauler) {
          const mm = minds.get(mateHauler.id);
          const gp = mm?.path?.[Math.min(k, (mm.path?.length ?? 1) - 1)];
          if (gp) { cx = 0.55 * c.x + 0.45 * gp.x; cy = 0.55 * c.y + 0.45 * gp.y; }
        }

        const dHeroCousin = Math.hypot(ex - cx, ey - cy);
        const remPull = Math.max(0, TOW_DIST - estTowed);
        const remClear = Math.max(0, CLEAR_R - dHeroCousin);
        const dHaul = Math.max(remPull, remClear) + 0.35 * Math.min(remPull, remClear);

        // Softmin approach time across untethered ships (closest ship claims haul gradient; farther mates screen!)
        let tReach = 0;
        if (towedByMe) {
          // Pulling away from hero increases both towedDist and hero clearance simultaneously
          const ax = cx - ex, ay = cy - ey, aL = Math.hypot(ax, ay) || 1;
          const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
          const awayAlign = (ax * qx + ay * qy) / (aL * qL);
          tReach = 0.25 * (1 - awayAlign);
        } else if (mateHauler) {
          tReach = 0;
        } else {
          const dMe = Math.hypot(q.x - cx, q.y - cy);
          const tau = 4.0;
          let expSum = Math.exp(-dMe / tau);
          for (const om of mates) {
            if (om.towing) continue;
            const gp = om.path[Math.min(k, om.path.length - 1)];
            expSum += Math.exp(-Math.hypot(gp.x - cx, gp.y - cy) / tau);
          }
          const dSoftMin = Math.max(0, -tau * Math.log(expSum + 1e-12));
          tReach = dSoftMin / 25;
        }

        const tTotal = tReach + dHaul / 15;

        // Screening pressure: fire on hero (especially interposing between hero and cousin) cuts lambdaC
        let interpose = 1.0;
        if (!towedByMe) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          const perp = Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj));
          interpose = 1.0 + 0.75 * Math.exp(-perp / 14);
        }
        const totalScreen = mateFireSum + myFire * interpose;
        const lambdaC = THREAT_LAMBDA * Math.exp(-dHeroCousin / 30) / (1 + 1.65 * totalScreen);
        const pDeliver = Math.exp(-(BASE_DECAY + lambdaC) * tTotal);
        eCousins += (c.d.mass / MASS_UNIT) * GRAFT_MASS_VAL * pDeliver;
      }

      // 2. Expected hero neutralization (concave in total fire pressure -> naturally frees 1 ship to haul!)
      const totalFire = mateFireSum + myFire;
      const closeGrad = myTowCousin ? 0 : 0.14 * Math.exp(-Math.max(0, rH - optR) / 26);
      const pKillHero = 1 - Math.exp(-0.58 * totalFire);
      const eHero = HERO_MASS_VAL * (pKillHero + closeGrad);

      // 3. Expected own ship survival (continuous vulnerability -> evades nose cone & peels out when hurt)
      const noseOff = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
      const inNose = Math.exp(-0.5 * noseOff * noseOff);
      const rangeThreat = Math.exp(-rH / 34);
      const lambdaSelf = THREAT_LAMBDA * (0.28 + 0.95 * inNose) * rangeThreat * vuln / (1 + 0.35 * mateFireSum);
      const eSelf = myMass * Math.exp(-lambdaSelf * 1.15);

      const Phi = eCousins + eHero + eSelf;
      return -6.0 * Phi + safety(q, k, s, rocks, mates);
    };
  }

  function recordObservedRole(w, s, m, liveCousins, p) {
    const myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage');
    const approachingCousin = !myTow && m.noseFree && liveCousins.some(c => {
      if (w.tethers.some(r => r.b === c)) return false;
      const dx = c.x - s.x, dy = c.y - s.y, d = Math.hypot(dx, dy) || 1;
      const vdot = (s.vx * dx + s.vy * dy) / (d * (Math.hypot(s.vx, s.vy) || 1));
      return d < 36 && vdot > 0.45;
    });
    const rNow = (myTow || approachingCousin)
      ? 'tow'
      : (m.noseFree && (s.hull + s.shield) / (s.d.hull + s.d.shield) < 0.45 && dist(s, p) > 18)
        ? 'evade'
        : 'fight';
    const prev = obsRole.get(s.id);
    if (prev && prev !== rNow && w.t > 0.4) {
      obsSwaps.push({ t: +w.t.toFixed(2), shipId: s.id, rank: s.rank, from: prev, to: rNow });
    }
    obsRole.set(s.id, rNow);
  }

  return {
    name: 'neon:field_' + arg,
    stats: () => ({
      graftsCompleted,
      rimDeliveries,
      escapedCount,
      cousinsSpawned: cousins.length,
      obsSwaps,
      cousins,
    }),
    act(w, team) {
      syncDeadCousins(w, team);
      tickCousins(w, team);
      const liveCousins = cousins.filter(c => c.alive);

      for (const s of team) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        const p = perceive(w, s);

        let myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage') ?? null;

        // Physical magnetic tow-clamp: latches automatically when an untethered ship passes over an untethered dead cousin
        if (!isCombatCtrl && !myTow && m.hCd <= 0) {
          const freeCousin = liveCousins.find(c =>
            dist(s, c) < 9.5 && !w.tethers.some(r => r.b === c)
          );
          if (freeCousin) {
            myTow = tether(w, s, freeCousin, { len: 6.5, reel: 0.3, min: 5, snap: 13, seconds: 30 });
            m.hCd = 2.0;
          }
        }

        // Replan every 6 ticks against the ONE scalar potential Phi(q)
        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const mates = team.filter(o => o !== s).map(o => {
            const om = minds.get(o.id);
            if (!om?.path) return null;
            return {
              path: om.path,
              noseFree: om.noseFree,
              towing: w.tethers.some(r => r.a === o && r.b.rank === 'salvage'),
              range: o.gun.range,
            };
          }).filter(Boolean);

          if (useFreeYaw) {
            const costFn = makeCost(w, s, team, liveCousins, p, rocks, mates, myTow?.b ?? null, true);
            m.out = m.planHero.solve(w, s, costFn);
            m.path = m.out.path;
            m.lastPhi = -m.out.cost / 6.0;
            const aimErr = Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw));
            m.noseFree = aimErr > 0.6;
          } else {
            const costHero = makeCost(w, s, team, liveCousins, p, rocks, mates, myTow?.b ?? null, true);
            const costFree = makeCost(w, s, team, liveCousins, p, rocks, mates, myTow?.b ?? null, false);

            const faceHero = (q, t) => headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);
            // Steepest-descent direction -grad J(s) of the ONE scalar potential (zero target if/else, zero thresholds!)
            const eps = 3.0;
            const qBase = { x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw };
            const gx = -(costFree({ ...qBase, x: s.x + eps }, 0, 0.3) - costFree({ ...qBase, x: s.x - eps }, 0, 0.3)) / (2 * eps);
            const gy = -(costFree({ ...qBase, y: s.y + eps }, 0, 0.3) - costFree({ ...qBase, y: s.y - eps }, 0, 0.3)) / (2 * eps);
            const gL = Math.hypot(gx, gy);
            const sprintTarget = gL > 1e-4
              ? { x: s.x + (gx / gL) * 40, y: s.y + (gy / gL) * 40 }
              : { x: p.x, y: p.y };
            const faceFree = (q) => headingOf(sprintTarget.x - q.x, sprintTarget.y - q.y);

            const solHero = m.planHero.solve(w, s, costHero, faceHero);
            const solFree = m.planFree.solve(w, s, costFree, faceFree);

            // Release tow only if dropping it and fighting strictly lowers the exact same scalar J(q)
            let dropWins = false;
            if (myTow) {
              const costNoTow = makeCost(w, s, team, liveCousins, p, rocks, mates, null, true);
              const solNoTow = m.planHero.solve(w, s, costNoTow, faceHero);
              if (solNoTow.cost + 0.6 < Math.min(solHero.cost, solFree.cost)) {
                m.dropTimer += 0.12;
                if (m.dropTimer >= 0.36) {
                  w.tethers = w.tethers.filter(r => r !== myTow);
                  myTow = null;
                  m.out = solNoTow;
                  m.path = solNoTow.path;
                  m.noseFree = false;
                  m.lastPhi = -solNoTow.cost / 6.0;
                  m.dropTimer = 0;
                  dropWins = true;
                }
              } else {
                m.dropTimer = Math.max(0, m.dropTimer - 0.06);
              }
            }

            if (!dropWins) {
              const freeBias = m.noseFree ? -0.15 : 0.15;
              if (solFree.cost + freeBias < solHero.cost) {
                m.out = solFree;
                m.path = solFree.path;
                m.noseFree = true;
                m.freeAimPoint = sprintTarget;
                m.lastPhi = -solFree.cost / 6.0;
              } else {
                m.out = solHero;
                m.path = solHero.path;
                m.noseFree = false;
                m.freeAimPoint = null;
                m.lastPhi = -solHero.cost / 6.0;
              }
            }
          }
          recordObservedRole(w, s, m, liveCousins, p);
        }

        s.cmd.thrust = m.out.thrust;
        s.cmd.strafe = m.out.strafe;
        if (useFreeYaw) {
          s.cmd.yaw = m.out.yaw;
          const dH = dist(s, p), L = headingOf(p.x - s.x, p.y - s.y);
          const off = Math.abs(wrap(L - s.yaw));
          s.cmd.fire = s.seesFoe && dH < s.gun.range * 0.95 && off < 0.14;
        } else if (m.noseFree && m.freeAimPoint) {
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          s.cmd.yaw = aimYaw(s, headingOf(m.freeAimPoint.x - s.x, m.freeAimPoint.y - s.y));
          s.cmd.fire = false;
        } else {
          gunner(w, s);
        }
      }
    },

    // Always drawn in play.html: dead cousin hulls, physical tow-progress ring, clearance halo around hero, and grafted scrap rings!
    scene(ctx, w, { X, Y, s: scale }) {
      ctx.save();
      if (!isCombatCtrl) {
        const liveC = cousins.filter(c => c.alive);
        if (liveC.length > 0 && w.hero.alive) {
          // Subtle dashed circle around hero showing the 38 u safe-weld clearance boundary
          ctx.strokeStyle = 'rgba(242,204,96,0.20)';
          ctx.lineWidth = 1.3;
          ctx.setLineDash([7, 7]);
          ctx.beginPath();
          ctx.arc(X(w.hero.x), Y(w.hero.y), CLEAR_R * scale, 0, Math.PI * 2);
          ctx.stroke();
          ctx.setLineDash([]);
        }
        for (const c of liveC) {
          ctx.fillStyle = '#c9a3ff';
          ctx.strokeStyle = '#0b0e14';
          ctx.lineWidth = 1.5;
          ctx.beginPath();
          ctx.arc(X(c.x), Y(c.y), c.d.radius * scale, 0, Math.PI * 2);
          ctx.fill(); ctx.stroke();
          // Physical tow-distance progress arc around the dead hull (no timer!)
          const prog = clamp(c.towedDist / TOW_DIST, 0, 1);
          if (prog > 0.02) {
            ctx.strokeStyle = '#7ee787';
            ctx.lineWidth = 2.4;
            ctx.beginPath();
            ctx.arc(X(c.x), Y(c.y), (c.d.radius + 0.9) * scale, -Math.PI / 2, -Math.PI / 2 + prog * Math.PI * 2);
            ctx.stroke();
          }
          ctx.fillStyle = '#c9a3ff';
          ctx.font = '10px monospace';
          ctx.fillText(prog > 0.02 ? `TOW ${Math.round(prog * 100)}%` : 'DEAD HULL', X(c.x) + 10, Y(c.y) + 3);
        }
      }
      // Visibly grafted armor halos on upgraded survivors
      for (const sh of w.ships) {
        if (!sh.alive || !sh._grafts) continue;
        const g = sh._grafts;
        ctx.strokeStyle = g >= 2 ? '#ff6bcb' : '#ffb454';
        ctx.lineWidth = 2.1;
        for (let r = 0; r < g; r++) {
          ctx.beginPath();
          ctx.arc(X(sh.x), Y(sh.y), (sh.d.radius + 0.55 + r * 0.45) * scale, 0, Math.PI * 2);
          ctx.stroke();
        }
        ctx.fillStyle = g >= 2 ? '#ff6bcb' : '#ffb454';
        ctx.font = 'bold 10px monospace';
        ctx.fillText(`GRAFT x${g}`, X(sh.x) + 12, Y(sh.y) - 8);
      }
      ctx.restore();
    },

    // Shown on Tab: live single scalar Phi and nose state (no action menu exists!)
    draw(ctx, w, { X, Y }) {
      ctx.save();
      ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id);
        if (!m || !sh.alive) continue;
        ctx.fillStyle = m.noseFree ? '#7ee787' : '#7fd4ff';
        const tag = `${m.noseFree ? 'NOSE-FREE' : 'GUNS'} Phi=${m.lastPhi.toFixed(2)}${sh._grafts ? ` [G${sh._grafts}]` : ''}`;
        ctx.fillText(tag, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
