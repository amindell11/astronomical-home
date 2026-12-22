// Shoal Scrap Weld — Physical dead-hull welding on a single continuous flight cost.
// No action menu, no role IDs, no morale flags, no craft/wave timers (only a 2 s latch cooldown
// hCd and a 0.36 s drop debounce dropTimer), no spawn waves, no stat upgrades.
// When a survivor tows a dead mate 16 u on a live cable and >34 u clear of the player, the dead
// ship snaps onto the hauler's next mount (powered snap-to-mount prototype approximation):
//   - Shield: projectile-only directional blocking evaluated before step(w) (core rock/ship radius stays unchanged)
//   - Gun: the dead ship's own original Ripper fires from its mounted offset with ω × r_com velocity
//   - Mass & inertia: adds the dead hull's mass and parallel-axis rotational inertia
//     (slower acceleration and slower turning — no bonus hull, speed, range, or fire rate)
import {
  DT, GUNS, makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, clamp, nose, wrap, clearLine, lead
} from '../../petri/core.mjs';

export const variants = [
  {
    arg: 'weld',
    label: 'Shoal · Scrap Weld',
    note: 'Survivors haul dead mates clear and bolt them onto their prow and shoulders as physical shields and extra guns. Get round behind them, or ambush the corpse.',
    ships: 'shoal',
  },
  {
    arg: 'shield_only',
    label: 'Shoal · Scrap Shield (No Bolted Gun)',
    note: 'Control: welded dead hulls stop shots from their side and add real mass/inertia, without firing their guns.',
    ships: 'shoal',
  },
  {
    arg: 'gun_only',
    label: 'Shoal · Bolted Gun (No Shield)',
    note: 'Control: welded dead hulls fire their original guns and add real mass/inertia, without stopping incoming shots.',
    ships: 'shoal',
  },
  {
    arg: 'neither',
    label: 'Shoal · Haul Only (No Weld)',
    note: 'Control: ships still haul dead mates clear, then release them with neither shield nor bolted gun.',
    ships: 'shoal',
  },
  {
    arg: 'combat_only',
    label: 'Shoal · Pack Hunt (No Corpses)',
    note: 'Control: identical flight brain with no dead hulls left on the field.',
    ships: 'shoal',
  },
  {
    arg: 'boss',
    label: 'Shoal · Three-Hull Scrap Boss',
    note: 'One surviving leader wearing three dead mates bolted across its prow and shoulders. Heavy, slow-turning, four Rippers forward — get round behind its bare tail.',
    ships: 'shoal',
    team: { faction: 'shoal', minions: 0, rivals: 1 },
  },
  {
    arg: 'weld_home',
    label: 'Shoal · Scrap Haul-Out',
    note: 'Survivors bolt dead mates on, then carry heavy hauls back to their drop-off ring. Backing off lets them escape with your kills; cut them off before the ring.',
    ships: 'shoal',
  },
];

export const TOW_DIST = 16;   // physical distance a dead hull must be towed on a live cable
export const CLEAR_R = 34;    // clearance from the player required to start winching onto a mount
export const HOME_DIST = 72;  // distance of the Shoal drop-off ring behind the squad's entry side
export const DOCK_R = 12;     // drop-off ring radius where a laden ship banks its haul

// Physical bolt mounts in ship-local frame (+ly = forward along nose, +lx = starboard)
export const WELD_SLOTS = [
  { lx: 0.0,  ly: 2.05, r: 1.20, name: 'prow' },      // 1st dead mate: front prow riot-shield
  { lx: -1.95, ly: 0.95, r: 1.15, name: 'port' },     // 2nd dead mate: port shoulder plate
  { lx:  1.95, ly: 0.95, r: 1.15, name: 'starboard' },// 3rd dead mate: starboard shoulder -> 200-deg crescent boss
];

const RAD = Math.PI / 180;
const MASS_UNIT = 215;
const THREAT_LAMBDA = 0.38;
const BASE_DECAY = 0.30;
const WELD_MASS_VAL = 3.8;
const HERO_MASS_VAL = 2.8;

// Exact first parametric hit t in [0, 1] of segment A->B on circle (cx, cy, r), or Infinity if miss
function segHitT(ax, ay, bx, by, cx, cy, r) {
  const dx = bx - ax, dy = by - ay;
  const fx = ax - cx, fy = ay - cy;
  const a = dx * dx + dy * dy;
  if (a < 1e-12) return (fx * fx + fy * fy <= r * r) ? 0 : Infinity;
  const b = 2 * (fx * dx + fy * dy);
  const c = fx * fx + fy * fy - r * r;
  if (c <= 0) return 0;
  const disc = b * b - 4 * a * c;
  if (disc < 0) return Infinity;
  const t = (-b - Math.sqrt(disc)) / (2 * a);
  return (t >= 0 && t <= 1) ? t : Infinity;
}

export function weldWorldPos(ship, wld) {
  const fx = -Math.sin(ship.yaw), fy = Math.cos(ship.yaw);
  const rx = Math.cos(ship.yaw), ry = Math.sin(ship.yaw);
  return {
    x: ship.x + rx * wld.lx + fx * wld.ly,
    y: ship.y + ry * wld.lx + fy * wld.ly,
    dlx: wld.lx - (ship.comLx ?? 0),
    dly: wld.ly - (ship.comLy ?? 0),
    fx, fy, rx, ry,
  };
}

function makeDeadCousin(id, srcShip) {
  return {
    id,
    side: 2,
    rank: 'salvage',
    kind: 'cousin',
    cls: srcShip.cls,
    gunName: srcShip.gun.name,
    inertia: srcShip.d.inertia,
    alive: true,
    welded: false,
    extracted: false,
    towedDist: 0,
    hitFlash: 0,
    x: srcShip.x,
    y: srcShip.y,
    vx: srcShip.vx * 0.4,
    vy: srcShip.vy * 0.4,
    yaw: srcShip.yaw,
    yawRate: 0,
    d: { mass: srcShip.d.mass, radius: srcShip.d.radius * 1.12, linearDrag: 0.42, maxSpeed: 24 },
    pullX: 0,
    pullY: 0,
  };
}

// Physically bolt a dead ship onto a living hauler — ZERO bonus hull, speed, range, or fire rate!
export function attachPhysicalWeld(w, hauler, cousin, { enableShield = true, enableGun = true } = {}) {
  if (!hauler.welds) hauler.welds = [];
  if (hauler.welds.length >= WELD_SLOTS.length) return false;
  if (!hauler._clonedDefs) {
    hauler.d = { ...hauler.d };
    hauler._clonedDefs = true;
  }
  const slot = WELD_SLOTS[hauler.welds.length];
  const gDef = GUNS[cousin.gunName ?? 'LightRippers'] ?? GUNS.LightRippers;
  const wld = {
    id: cousin.id,
    cls: cousin.cls ?? 'ValisMinion',
    lx: slot.lx,
    ly: slot.ly,
    r: slot.r,
    slotName: slot.name,
    enableShield,
    enableGun,
    flash: 0,
    gun: { ...gDef, name: cousin.gunName ?? 'LightRippers', wait: 0, heatNow: 0, locked: false, sinceShot: 9, left: gDef.ammo ?? 0, reloading: 0, charging: 0 },
  };
  hauler.welds.push(wld);

  // Rigid-body fusion (snap-to-mount approximation; Petri pivots around host center s.x,s.y):
  //   - Final polar inertia I_new uses mount geometry + shifted COM
  //   - Incoming orbital angular momentum L uses actual pre-weld separation when cousin position is present
  const m1 = hauler.d.mass;
  const m2 = cousin.d?.mass ?? 215;
  const M = m1 + m2;
  const mu = (m1 * m2) / M;
  const I1 = hauler.d.inertia;
  const I2 = cousin.inertia ?? 100;

  const comLx = hauler.comLx ?? 0;
  const comLy = hauler.comLy ?? 0;
  const dlx = slot.lx - comLx;
  const dly = slot.ly - comLy;
  const fx = -Math.sin(hauler.yaw), fy = Math.cos(hauler.yaw);
  const rx = Math.cos(hauler.yaw), ry = Math.sin(hauler.yaw);
  const comWx = hauler.x + rx * comLx + fx * comLy;
  const comWy = hauler.y + ry * comLx + fy * comLy;
  const hasPos = Number.isFinite(cousin.x) && Number.isFinite(cousin.y);
  const drx = hasPos ? (cousin.x - comWx) : (rx * dlx + fx * dly);
  const dry = hasPos ? (cousin.y - comWy) : (ry * dlx + fy * dly);

  const I_new = I1 + I2 + mu * (dlx * dlx + dly * dly);

  const v2x = cousin.vx ?? 0;
  const v2y = cousin.vy ?? 0;
  const w2 = cousin.yawRate ?? 0;
  const dvx = v2x - hauler.vx;
  const dvy = v2y - hauler.vy;

  const newVx = (m1 * hauler.vx + m2 * v2x) / M;
  const newVy = (m1 * hauler.vy + m2 * v2y) / M;
  const newYawRate = (I1 * hauler.yawRate + I2 * w2 + mu * (drx * dvy - dry * dvx)) / I_new;

  // Update combined COM in ship-local frame (Petri pivots around s.x,s.y; comLx/comLy supplies exact I, P, L & ω×r_com)
  const shiftLx = (m2 / M) * dlx;
  const shiftLy = (m2 / M) * dly;
  hauler.comLx = comLx + shiftLx;
  hauler.comLy = comLy + shiftLy;

  hauler.d.mass = M;
  hauler.d.inertia = I_new;
  hauler.vx = newVx;
  hauler.vy = newVy;
  hauler.yawRate = newYawRate;

  w.events.push({ t: w.t, e: 'weld', id: hauler.id, cousinId: cousin.id, count: hauler.welds.length, slot: slot.name, x: hauler.x, y: hauler.y });
  return true;
}

export function tickBoltedGun(w, s, wld, p = null) {
  if (!wld.enableGun) return;
  const g = wld.gun;
  g.wait = Math.max(0, g.wait - DT);
  g.sinceShot += DT;
  if (g.kind === 'heat') {
    if (g.sinceShot > g.delay) {
      g.heatNow = Math.max(0, g.heatNow - g.cool * DT);
      if (g.heatNow === 0) g.locked = false;
    }
  } else if (g.reloading > 0 && (g.reloading -= DT) <= 0) {
    g.left = g.ammo;
  }
  let wantFire = s.cmd.fire;
  // If bolted weapon out-ranges the carrier's own gun (e.g. a salvaged Vanguard Laser on a Shoal rival),
  // fire it using the carrier's actual nose aim when within the bolted weapon's own range!
  if (!wantFire && p && !s._noseFree && s.seesFoe && g.range > s.gun.range) {
    const D = dist(s, p);
    if (D < g.range * 0.95) {
      const L = lead(s, p, g.speed), head = headingOf(L.x - s.x, L.y - s.y);
      const off = Math.abs(wrap(head - s.yaw));
      if (off < Math.max(4 * RAD, Math.atan(1.8 / Math.max(1, D))) && clearLine(w, s, p)) {
        const n = nose(s);
        let clearFriend = true;
        for (const o of w.ships) if (o.alive && o.side === s.side && o !== s) {
          const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y;
          if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { clearFriend = false; break; }
        }
        wantFire = clearFriend;
      }
    }
  }
  if (!wantFire || g.wait > 0 || g.locked || g.reloading > 0) return;
  const wp = weldWorldPos(s, wld);
  const a = s.yaw + (g.spread ? (s.rand() - 0.5) * g.spread * RAD : 0);
  const nx = -Math.sin(a), ny = Math.cos(a);
  const mx = wp.x + nx * wld.r, my = wp.y + ny * wld.r;
  // Exact lever arm from combined COM for ω × r_com muzzle velocity
  const rxCom = wp.rx * wp.dlx + wp.fx * wp.dly + nx * wld.r;
  const ryCom = wp.ry * wp.dlx + wp.fy * wp.dly + ny * wld.r;
  w.shots.push({
    id: w.shotId++,
    x: mx,
    y: my,
    vx: nx * g.speed + s.vx - s.yawRate * ryCom,
    vy: ny * g.speed + s.vy + s.yawRate * rxCom,
    left: g.range / g.speed,
    dmg: g.dmg,
    by: s,
    trophy: !!wld.isTrophy,
  });
  g.wait = g.rate;
  g.sinceShot = 0;
  if (g.kind === 'heat') {
    g.heatNow += g.heat;
    if (g.heatNow >= 100) g.locked = true;
  } else if (--g.left <= 0) {
    g.reloading = g.reload;
  }
}

export default function scrapWeld(arg = 'weld', opts = {}) {
  const isBoss = arg === 'boss';
  const isHome = arg === 'weld_home' || !!opts.home;
  const isCombatCtrl = arg === 'combat_only' || isBoss;
  const isNeither = arg === 'neither';
  const enableShield = arg === 'weld' || arg === 'weld_home' || arg === 'shield_only' || isBoss;
  const enableGun = arg === 'weld' || arg === 'weld_home' || arg === 'gun_only' || isBoss;
  const doAttach = arg === 'weld' || arg === 'weld_home' || arg === 'shield_only' || arg === 'gun_only' || isBoss;
  const wHome = opts.wHome ?? (isHome ? 5.2 : 0);
  const showDock = isHome || !!opts.showDock;

  const cousins = [];
  const knownAliveIds = new Set();
  let bossInit = false;
  let homeDock = null;
  let lastTick = -1;
  let weldsCompleted = 0;
  let haulDeliveries = 0;
  let shieldBlocks = 0;
  let corpseBlocks = 0;
  let bankedHulls = 0;
  let bankedShips = 0;
  let firstBankTime = null;
  const weldLog = [];

  // Observational role-swap log (NEVER read by flight control!)
  const obsRole = new Map();
  const obsSwaps = [];
  const minds = new Map();

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        planHero: makePlanner({ samples: 26, steps: 10, dt: 0.17, knots: 3 }),
        planFree: makePlanner({ samples: 26, steps: 10, dt: 0.17, knots: 3 }),
        out: { thrust: 0, strafe: 0 },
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

  function ensureHomeDock(w, team) {
    if (homeDock || !showDock || !team.length) return;
    let mx = 0, my = 0;
    for (const s of team) { mx += s.x; my += s.y; }
    const a = Math.atan2(my / team.length, mx / team.length);
    let hx = Math.cos(a) * HOME_DIST, hy = Math.sin(a) * HOME_DIST;
    for (const k of rocksNear(w, { x: hx, y: hy }, DOCK_R + 4)) {
      const dx = hx - k.x, dy = hy - k.y, L = Math.hypot(dx, dy) || 1;
      if (L < k.r + 5) { hx = k.x + (dx / L) * (k.r + 6); hy = k.y + (dy / L) * (k.r + 6); }
    }
    homeDock = { x: hx, y: hy, r: DOCK_R };
  }

  function syncDeadCousins(w, team) {
    if (isCombatCtrl) return;
    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (s.alive) {
        knownAliveIds.add(s.id);
      } else if (knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        if (!s.banked) cousins.push(makeDeadCousin(200 + s.id, s));
      }
    }
  }

  // Intercept enemy shots hitting bolted shields OR loose dead hulls BEFORE step(w) resolves ship hits
  function resolvePhysicalShields(w, team) {
    if (!w.shots.length) return;
    const liveC = isCombatCtrl ? [] : cousins.filter(c => c.alive);
    const keep = [];
    for (const b of w.shots) {
      const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT;
      let blocked = false;

      // 1. Check bolted shields on living enemy ships (only stops enemy shots hitting weld BEFORE ship hull!)
      if (b.by.side === 0) {
        for (const s of team) {
          if (!s.welds?.length) continue;
          const tShip = segHitT(b.x, b.y, x2, y2, s.x, s.y, s.d.radius);
          let bestWeldT = Infinity, hitWld = null;
          for (const wld of s.welds) {
            if (!wld.enableShield) continue;
            const wp = weldWorldPos(s, wld);
            const tw = segHitT(b.x, b.y, x2, y2, wp.x, wp.y, wld.r);
            if (tw < bestWeldT) { bestWeldT = tw; hitWld = wld; }
          }
          if (hitWld && bestWeldT <= 1 && bestWeldT <= tShip) {
            hitWld.flash = 0.16;
            shieldBlocks++;
            blocked = true;
            w.events.push({ t: w.t, e: 'weld_block', id: s.id, slot: hitWld.slotName });
            break;
          }
        }
      }

      // 2. Loose drifting dead hulls also physically block shots passing through them
      if (!blocked && liveC.length) {
        for (const c of liveC) {
          if (segHitT(b.x, b.y, x2, y2, c.x, c.y, c.d.radius + 0.35) <= 1) {
            c.hitFlash = 0.14;
            corpseBlocks++;
            blocked = true;
            break;
          }
        }
      }

      if (!blocked) keep.push(b);
    }
    w.shots = keep;
  }

  function tickCousinsAndWelds(w, team) {
    if (w.tick === lastTick) return;
    lastTick = w.tick;

    // Decay shield flash timers
    for (const s of team) {
      if (s.welds) for (const wld of s.welds) if (wld.flash > 0) wld.flash = Math.max(0, wld.flash - DT);
    }
    if (isCombatCtrl) return;

    for (const c of cousins) {
      c.pullX = 0; c.pullY = 0;
      if (c.hitFlash > 0) c.hitFlash = Math.max(0, c.hitFlash - DT);
    }
    const towedBy = new Map();
    const tetherByCousin = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a.alive) {
        towedBy.set(r.b.id, r.a);
        tetherByCousin.set(r.b.id, r);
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
      const hauler = towedBy.get(c.id);
      if (!hauler) { c.winching = false; c.d.maxSpeed = 24; }
      const ox = c.x, oy = c.y;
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
      if (hauler) {
        c.towedDist += Math.hypot(c.x - ox, c.y - oy);
        if (c.towedDist >= TOW_DIST && dist(c, w.hero) >= CLEAR_R) {
          if (!doAttach || (hauler.welds?.length ?? 0) >= WELD_SLOTS.length) {
            c.alive = false;
            c.extracted = true;
            haulDeliveries++;
            w.tethers = w.tethers.filter(r => r.b !== c);
            w.events.push({ t: w.t, e: 'extract', id: c.id, x: c.x, y: c.y });
          } else {
            // Physical contact-winch: reel dead hull right onto the open mount instead of snapping from 8 u away!
            c.winching = true;
            c.d.maxSpeed = 38;
            const r = tetherByCousin.get(c.id);
            if (r) {
              r.min = 1.4;
              r.reel = 11.0;
              r.stiffness = 8500;
              r.damping = 3000;
              r.maxForce = 18000;
            }
            const nextSlot = WELD_SLOTS[hauler.welds?.length ?? 0];
            const slotPos = weldWorldPos(hauler, nextSlot);
            const snapDist = Math.hypot(c.x - slotPos.x, c.y - slotPos.y);
            // Pull gently along the mount vector once within 4.5 u (equal-and-opposite magnetic clamp)
            if (snapDist < 4.5 && snapDist > 1e-4) {
              const cx = (slotPos.x - c.x) / snapDist, cy = (slotPos.y - c.y) / snapDist;
              const dvx = c.vx - hauler.vx, dvy = c.vy - hauler.vy;
              const fx = clamp(1800 * (slotPos.x - c.x) - 520 * dvx, -9000, 9000);
              const fy = clamp(1800 * (slotPos.y - c.y) - 520 * dvy, -9000, 9000);
              c.vx += (fx / c.d.mass) * DT; c.vy += (fy / c.d.mass) * DT;
              hauler.vx -= (fx / hauler.d.mass) * DT; hauler.vy -= (fy / hauler.d.mass) * DT;
            }
            if (snapDist <= 1.25) {
              c.alive = false;
              c.extracted = true;
              c.welded = true;
              c.winching = false;
              haulDeliveries++;
              weldsCompleted++;
              w.tethers = w.tethers.filter(t => t.b !== c);
              weldLog.push({ t: +w.t.toFixed(2), haulerId: hauler.id, count: (hauler.welds?.length ?? 0) + 1, snapDist: +snapDist.toFixed(3) });
              attachPhysicalWeld(w, hauler, c, { enableShield, enableGun });
            }
          }
        }
      }
    }

    // Continuous drop-off ring check: laden ships reaching home bank their carried hulls and leave the fight
    if (homeDock && wHome > 0) {
      for (const s of team) {
        const nw = s.welds?.length ?? 0;
        if (s.alive && nw > 0 && dist(s, homeDock) <= homeDock.r) {
          s.banked = true;
          s.alive = false;
          bankedHulls += nw;
          bankedShips++;
          if (firstBankTime === null) firstBankTime = w.t;
          w.tethers = w.tethers.filter(r => r.a !== s && r.b !== s);
          w.events.push({ t: w.t, e: 'bank_haul', id: s.id, hulls: nw, x: s.x, y: s.y });
        }
      }
    }
  }

  // ---------- STALL-FIXED SINGLE CONTINUOUS POTENTIAL Phi(q) — ZERO MENU, NO LEASH ----------
  function makeCost(w, s, team, liveCousins, p, rocks, mates, myTowCousin, gunAllowed) {
    const nWelds = s.welds?.length ?? 0;
    const myMass = s.d.mass / MASS_UNIT;
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    const vuln = Math.min(3.5, 1 / ((0.22 + 0.78 * hpFrac) ** 2));
    const optR = 16;
    const slotsOpen = nWelds < WELD_SLOTS.length;

    // A prow-shielded ship facing the hero physically absorbs frontal fire -> lower frontal threat!
    const frontShieldCover = (enableShield && gunAllowed && nWelds > 0) ? clamp(0.45 + 0.22 * (nWelds - 1), 0, 0.88) : 0;
    const gunMultiplier = 1 + (enableGun ? 0.65 * nWelds : 0);

    const mateTowByCousin = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a !== s && r.a.alive) {
        mateTowByCousin.set(r.b.id, r.a);
      }
    }

    const firePressureAt = (px, py, ex, ey, range, spreadOk, mult = 1) => {
      const rx = px - ex, ry = py - ey, r = Math.hypot(rx, ry) || 1e-6;
      if (r > range * 1.02) return 0;
      const inRng = Math.exp(-0.5 * ((r - optR) / 10) ** 2);
      return inRng * mult * spreadOk;
    };

    return (q, k, t) => {
      const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
      const rx = q.x - ex, ry = q.y - ey, rH = Math.hypot(rx, ry) || 1e-6;
      const angH = Math.atan2(ry, rx);

      let crowd = 0;
      let mateFireSum = 0;
      for (const om of mates) {
        const gp = om.path[Math.min(k, om.path.length - 1)];
        const gx = gp.x - ex, gy = gp.y - ey;
        const da = wrap(angH - Math.atan2(gy, gx)) / 0.78;
        crowd += Math.exp(-0.5 * da * da);
        if (!om.noseFree && !om.towing) {
          mateFireSum += firePressureAt(gp.x, gp.y, ex, ey, om.range, 1.0, om.gunMult);
        }
      }
      const spreadFactor = 1 / (1 + 0.55 * crowd);

      // Smooth time-to-engage (NO hard zero cliff at 30.6 u; L_approach = 65 u >> L_threat = 16 u -> ZERO stall!)
      const tEngage = Math.max(0, rH - optR) / 30;
      const reachPressure = myTowCousin ? 0 : 0.55 * Math.exp(-0.46 * tEngage) * spreadFactor * gunMultiplier;
      const activeFire = (myTowCousin || !gunAllowed) ? 0 : 0.65 * firePressureAt(q.x, q.y, ex, ey, s.gun.range, spreadFactor, gunMultiplier);
      const myFire = reachPressure + activeFire;

      // 1. Expected dead-cousin mass towed clear & welded (hauling + screening both emerge here)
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

        let tReach = 0;
        if (towedByMe) {
          const ax = cx - ex, ay = cy - ey, aL = Math.hypot(ax, ay) || 1;
          const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
          const awayAlign = (ax * qx + ay * qy) / (aL * qL);
          tReach = 0.25 * (1 - awayAlign);
        } else if (mateHauler) {
          tReach = 0;
        } else {
          const tau = 4.0;
          let expSum = slotsOpen ? Math.exp(-Math.hypot(q.x - cx, q.y - cy) / tau) : 0;
          for (const om of mates) {
            if (om.towing || !om.slotsOpen) continue;
            const gp = om.path[Math.min(k, om.path.length - 1)];
            expSum += Math.exp(-Math.hypot(gp.x - cx, gp.y - cy) / tau);
          }
          const dSoftMin = expSum > 1e-12 ? Math.max(0, -tau * Math.log(expSum)) : 60;
          tReach = dSoftMin / 25;
        }

        const tTotal = tReach + dHaul / 15;

        let interpose = 1.0;
        if (!towedByMe) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          const perp = Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj));
          interpose = 1.0 + 0.75 * Math.exp(-perp / 14);
        }
        const totalScreen = mateFireSum + activeFire * interpose;
        const lambdaC = THREAT_LAMBDA * Math.exp(-dHeroCousin / 28) / (1 + 1.65 * totalScreen);
        const pDeliver = Math.exp(-(BASE_DECAY + lambdaC) * tTotal);
        eCousins += (c.d.mass / MASS_UNIT) * WELD_MASS_VAL * pDeliver;
      }

      // 2. Expected hero neutralization (monotone closing pull at ALL ranges -> kills the >60 u stall!)
      const pKillHero = 1 - Math.exp(-0.58 * (mateFireSum + myFire));
      const eHero = HERO_MASS_VAL * pKillHero;

      // 3. Expected own ship survival (short-range L_threat = 16 u < L_approach = 65 u -> never flees past 60 u!)
      const noseOff = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48;
      const inNose = Math.exp(-0.5 * noseOff * noseOff);
      const lambdaSelf = THREAT_LAMBDA * (0.12 + 0.88 * inNose) * Math.exp(-rH / 16) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
      const eSelf = Math.min(1.6, myMass) * Math.exp(-lambdaSelf * 0.9);

      // 4. Continuous home-dock value (ZERO threshold / ZERO mode switch: smooth carriedMass^1.35 * survival * constant-gradient progress home!)
      const carriedMass = Math.max(0, (s.d.mass - MASS_UNIT) / MASS_UNIT);
      let eHome = 0;
      if (homeDock && wHome > 0 && carriedMass > 0 && !myTowCousin) {
        const dHome = Math.max(0, Math.hypot(q.x - homeDock.x, q.y - homeDock.y) - homeDock.r);
        const lambdaHome = THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
        const progHome = 1.0 - 0.55 * Math.min(1.8, dHome / 140);
        eHome = wHome * (carriedMass ** 1.35) * progHome * Math.exp(-lambdaHome * 1.5);
      }

      const Phi = eCousins + eHero + eSelf + eHome;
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
    const rNow = (myTow || approachingCousin) ? 'tow' : 'fight';
    const prev = obsRole.get(s.id);
    if (prev && prev !== rNow && w.t > 0.4) {
      obsSwaps.push({ t: +w.t.toFixed(2), shipId: s.id, rank: s.rank, from: prev, to: rNow });
    }
    obsRole.set(s.id, rNow);
  }

  return {
    name: 'shoal:' + arg,
    stats: () => ({
      weldsCompleted,
      graftsCompleted: weldsCompleted,
      haulDeliveries,
      shieldBlocks,
      corpseBlocks,
      cousinsSpawned: cousins.length,
      bankedHulls,
      bankedShips,
      firstBankTime,
      homeDock,
      weldLog,
      obsSwaps,
      cousins,
    }),
    act(w, team) {
      if (isBoss && !bossInit && team.length) {
        bossInit = true;
        const leader = team[0];
        for (let i = 0; i < 3; i++) {
          attachPhysicalWeld(w, leader, {
            id: 300 + i, cls: 'ValisMinion', gunName: 'LightRippers',
            vx: leader.vx, vy: leader.vy, yawRate: leader.yawRate,
            inertia: 100, d: { mass: 215 },
          }, { enableShield: true, enableGun: true });
        }
      }
      ensureHomeDock(w, team);
      syncDeadCousins(w, team);
      resolvePhysicalShields(w, team);
      tickCousinsAndWelds(w, team);
      const liveCousins = isCombatCtrl ? [] : cousins.filter(c => c.alive);
      const activeTeam = team.filter(s => s.alive);

      for (const s of activeTeam) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        const p = perceive(w, s);

        let myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage') ?? null;
        const slotsOpen = (s.welds?.length ?? 0) < WELD_SLOTS.length;

        // Physical magnetic tow-clamp latches automatically when passing over an untethered dead hull
        if (!isCombatCtrl && !myTow && m.hCd <= 0 && (slotsOpen || isNeither)) {
          const freeCousin = liveCousins.find(c =>
            dist(s, c) < 9.5 && !w.tethers.some(r => r.b === c)
          );
          if (freeCousin) {
            myTow = tether(w, s, freeCousin, { len: 6.5, reel: 0.3, min: 5, snap: 13, seconds: 30 });
            m.hCd = 2.0;
          }
        }

        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const mates = activeTeam.filter(o => o !== s).map(o => {
            const om = minds.get(o.id);
            if (!om?.path) return null;
            return {
              path: om.path,
              noseFree: om.noseFree,
              towing: w.tethers.some(r => r.a === o && r.b.rank === 'salvage'),
              slotsOpen: (o.welds?.length ?? 0) < WELD_SLOTS.length,
              range: o.gun.range,
              gunMult: 1 + (enableGun ? 0.65 * (o.welds?.length ?? 0) : 0),
            };
          }).filter(Boolean);

          const costHero = makeCost(w, s, team, liveCousins, p, rocks, mates, myTow?.b ?? null, true);
          const costFree = makeCost(w, s, team, liveCousins, p, rocks, mates, myTow?.b ?? null, false);

          const faceHero = (q, t) => headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);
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

          let dropWins = false;
          if (myTow) {
            const costNoTow = makeCost(w, s, team, liveCousins, p, rocks, mates, null, true);
            const solNoTow = m.planHero.solve(w, s, costNoTow, faceHero);
            if (solNoTow.cost + 0.6 < Math.min(solHero.cost, solFree.cost)) {
              m.dropTimer += 0.12;
              if (m.dropTimer >= 0.36) {
                w.tethers = w.tethers.filter(r => r !== myTow);
                myTow = null;
                m.out = solNoTow; m.path = solNoTow.path; m.noseFree = false;
                m.lastPhi = -solNoTow.cost / 6.0; m.dropTimer = 0; dropWins = true;
              }
            } else {
              m.dropTimer = Math.max(0, m.dropTimer - 0.06);
            }
          }

          if (!dropWins) {
            const freeBias = m.noseFree ? -0.15 : 0.15;
            if (solFree.cost + freeBias < solHero.cost) {
              m.out = solFree; m.path = solFree.path; m.noseFree = true; m.freeAimPoint = sprintTarget;
              m.lastPhi = -solFree.cost / 6.0;
            } else {
              m.out = solHero; m.path = solHero.path; m.noseFree = false; m.freeAimPoint = null;
              m.lastPhi = -solHero.cost / 6.0;
            }
          }
          recordObservedRole(w, s, m, liveCousins, p);
        }

        // While winching a dead hull into physical mount contact, match velocity and rotate open mount toward corpse
        if (myTow && myTow.b.winching) {
          const c = myTow.b;
          const nextSlot = WELD_SLOTS[s.welds?.length ?? 0];
          const localAng = nextSlot ? headingOf(nextSlot.lx, nextSlot.ly) : 0;
          const wantYaw = wrap(headingOf(c.x - s.x, c.y - s.y) - localAng);
          const fn = nose(s), rxN = Math.cos(s.yaw), ryN = Math.sin(s.yaw);
          const dvx = c.vx - s.vx, dvy = c.vy - s.vy;
          s.cmd.thrust = clamp((dvx * fn.x + dvy * fn.y) * 0.12, -0.6, 0.6);
          s.cmd.strafe = clamp((dvx * rxN + dvy * ryN) * 0.12, -0.6, 0.6);
          s.cmd.yaw = aimYaw(s, wantYaw);
          s.cmd.fire = false;
          if (s.welds?.length) for (const wld of s.welds) tickBoltedGun(w, s, wld);
          continue;
        }

        s._noseFree = m.noseFree;
        s.cmd.thrust = m.out.thrust;
        s.cmd.strafe = m.out.strafe;
        if (m.noseFree && m.freeAimPoint) {
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          s.cmd.yaw = aimYaw(s, headingOf(m.freeAimPoint.x - s.x, m.freeAimPoint.y - s.y));
          s.cmd.fire = false;
        } else {
          gunner(w, s);
        }

        // Tick bolted dead-cousin guns (fires from their mounted offset positions at their own weapon range!)
        if (s.welds?.length) {
          for (const wld of s.welds) tickBoltedGun(w, s, wld, p);
        }
      }
    },

    // Always drawn in play.html: drop-off ring, loose dead hulls, physical weld struts, bolted shields, and sparks
    scene(ctx, w, { X, Y, s: scale }) {
      ctx.save();
      if (homeDock) {
        ctx.strokeStyle = 'rgba(255,180,84,0.55)';
        ctx.fillStyle = 'rgba(255,180,84,0.06)';
        ctx.lineWidth = 2.0;
        ctx.setLineDash([8, 6]);
        ctx.beginPath();
        ctx.arc(X(homeDock.x), Y(homeDock.y), homeDock.r * scale, 0, Math.PI * 2);
        ctx.fill(); ctx.stroke();
        ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(255,180,84,0.75)';
        ctx.font = '11px system-ui';
        ctx.textAlign = 'center';
        ctx.fillText(bankedHulls ? `SHOAL DROP-OFF (${bankedHulls} hauled out)` : 'SHOAL DROP-OFF', X(homeDock.x), Y(homeDock.y) - homeDock.r * scale - 6);
        ctx.textAlign = 'left';
      }
      if (!isCombatCtrl) {
        const liveC = cousins.filter(c => c.alive);
        if (liveC.length > 0 && w.hero.alive) {
          ctx.strokeStyle = 'rgba(242,204,96,0.18)';
          ctx.lineWidth = 1.2;
          ctx.setLineDash([7, 7]);
          ctx.beginPath();
          ctx.arc(X(w.hero.x), Y(w.hero.y), CLEAR_R * scale, 0, Math.PI * 2);
          ctx.stroke();
          ctx.setLineDash([]);
        }
        for (const c of liveC) {
          ctx.fillStyle = c.hitFlash > 0 ? '#a8f0ff' : '#8e78b8';
          ctx.strokeStyle = '#181c28';
          ctx.lineWidth = 1.5;
          ctx.beginPath();
          ctx.arc(X(c.x), Y(c.y), c.d.radius * scale, 0, Math.PI * 2);
          ctx.fill(); ctx.stroke();
          const prog = clamp(c.towedDist / TOW_DIST, 0, 1);
          if (prog > 0.02) {
            ctx.strokeStyle = '#7ee787';
            ctx.lineWidth = 2.4;
            ctx.beginPath();
            ctx.arc(X(c.x), Y(c.y), (c.d.radius + 0.85) * scale, -Math.PI / 2, -Math.PI / 2 + prog * Math.PI * 2);
            ctx.stroke();
          }
        }
      }

      // Draw physically bolted dead-ship bodies, orange weld struts, gun barrels, and shield-block sparks
      for (const sh of w.ships) {
        if (!sh.alive || !sh.welds?.length) continue;
        for (const wld of sh.welds) {
          const wp = weldWorldPos(sh, wld);
          // Weld strut connecting hauler to bolted dead ship
          ctx.strokeStyle = '#ffb454';
          ctx.lineWidth = Math.max(2, 0.35 * scale);
          ctx.beginPath();
          ctx.moveTo(X(sh.x), Y(sh.y));
          ctx.lineTo(X(wp.x), Y(wp.y));
          ctx.stroke();

          // Bolted dead Shoal hull silhouette (same Valis dart shape, dark scrap-purple with bright weld seams; flashes white when stopping a shot!)
          ctx.save();
          ctx.translate(X(wp.x), Y(wp.y));
          ctx.rotate(-sh.yaw);
          const rr = wld.r * 0.78 * scale;
          ctx.fillStyle = wld.flash > 0 ? '#d8fbff' : (wld.enableShield ? '#7c6a9c' : '#4a5266');
          ctx.strokeStyle = wld.flash > 0 ? '#ffffff' : '#ffb454';
          ctx.lineWidth = wld.flash > 0 ? 2.6 : 1.6;
          const VAL_HULL = [[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]];
          ctx.beginPath();
          VAL_HULL.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
          ctx.closePath();
          ctx.fill();
          ctx.stroke();
          // Bolted Ripper barrel tip when gun is active
          if (wld.enableGun) {
            ctx.strokeStyle = '#ff7b72';
            ctx.lineWidth = Math.max(1.5, 0.28 * scale);
            ctx.beginPath();
            ctx.moveTo(0, -1.1 * rr);
            ctx.lineTo(0, -2.3 * rr);
            ctx.stroke();
          }
          ctx.restore();
        }
      }
      ctx.restore();
    },

    draw(ctx, w, { X, Y }) {
      ctx.save();
      ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id);
        if (!m || !sh.alive) continue;
        const nw = sh.welds?.length ?? 0;
        ctx.fillStyle = nw ? '#ffb454' : (m.noseFree ? '#7ee787' : '#7fd4ff');
        ctx.fillText(`${m.noseFree ? 'TOW/SPRINT' : 'GUNS'}${nw ? ` [${nw}x WELD ${(sh.d.mass).toFixed(0)}t]` : ''}`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
