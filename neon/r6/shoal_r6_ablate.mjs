// Shoal Scavengers (Round 6): one continuous expected-hulls potential, no goodwill score,
// Wonder-style sight-stare nose on Shoal's calm pile trigger, zero-timer haul-out when
// nothing is left to gain, physical dead-hull welding, and E-key Trawl harpoon in play.html.
import {
  DT, SHIPS, GUNS, makePlanner, safety, perceive, tether, rocksNear,
  dist, headingOf, aimYaw, clamp, nose, wrap, clearLine, lead, rng
} from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos, tickBoltedGun, WELD_SLOTS, TOW_DIST, CLEAR_R } from '../brains/scrap_weld.mjs';
import { TRAWL, trawlHook, trawlThrow, applyTrawlDrag, pickTrawlTarget } from './trawl_util.mjs';

export const variants = [
  {
    arg: 'shoal',
    label: 'Shoal · Scavengers (Harpoon)',
    note: 'They want hulls. Press E to hook a wreck or ship, E again to throw it. Pass quietly, throw them a wreck to slip away, or flank a multi-hull boss.',
    ships: 'shoal',
  },
  {
    arg: 'shoal_trophy',
    label: 'Shoal · Scavengers (Your Last Wreck)',
    note: 'Your cyan hull from your last death is drifting nearby. Press E to hook and throw hulls; back off and they bolt your own gun onto their prow.',
    ships: 'shoal',
  },
];

const HERO_HULL = [[0, 1.7], [1.3, -1], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1]];
const VAL_HULL = [[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]];
const RAD = Math.PI / 180;
const MASS_UNIT = 215, THREAT_LAMBDA = 0.38, BASE_DECAY = 0.28, HULL_VAL_SCALE = 4.6, PILE_R = 10.5;
const uiByCanvas = new WeakMap();

function segHitT(ax, ay, bx, by, cx, cy, r) {
  const dx = bx - ax, dy = by - ay, fx = ax - cx, fy = ay - cy, a = dx * dx + dy * dy;
  if (a < 1e-12) return (fx * fx + fy * fy <= r * r) ? 0 : Infinity;
  const b = 2 * (fx * dx + fy * dy), c = fx * fx + fy * fy - r * r;
  if (c <= 0) return 0;
  const disc = b * b - 4 * a * c;
  if (disc < 0) return Infinity;
  const t = (-b - Math.sqrt(disc)) / (2 * a);
  return (t >= 0 && t <= 1) ? t : Infinity;
}

function hullValue(gunName, armed) {
  if (!armed) return 0.92;
  const g = GUNS[gunName];
  return 1.0 + (g ? Math.max(0, (g.range - 30) / 28) : 0);
}

function makeLooseHull(id, { x, y, vx = 0, vy = 0, yaw = 0, cls = 'ValisMinion', gunName = null, armed = false, isTrophy = false, mass = 215, inertia = 100, radius = 1.12 }) {
  return {
    id, side: 2, rank: 'salvage', kind: isTrophy ? 'trophy' : (armed ? 'cousin' : 'derelict'),
    armed, isTrophy, cls, gunName, value: hullValue(gunName, armed), inertia,
    alive: true, welded: false, sorted: false, towedDist: 0, hitFlash: 0, winching: false,
    x, y, vx, vy, yaw, yawRate: 0, d: { mass, radius, linearDrag: 0.40, maxSpeed: 24 }, pullX: 0, pullY: 0,
  };
}

function attachPlayInput(w, ctx, X, Y, scale) {
  if (w.goesOn) return;
  const cv = ctx?.canvas, win = cv?.ownerDocument?.defaultView;
  if (!cv || !win) return;
  if (!w._shoalUi) w._shoalUi = { cursor: null, request: null };
  let st = uiByCanvas.get(cv);
  if (!st) {
    st = { px: null, py: null, target: w._shoalUi, at: 0 };
    uiByCanvas.set(cv, st);
    win.addEventListener('pointermove', e => { st.px = e.clientX; st.py = e.clientY; });
    win.addEventListener('keydown', e => {
      if (e.code !== 'KeyE' || e.repeat || win.performance.now() - st.at > 110 || e.target?.tagName === 'INPUT') return;
      if (st.cursor && st.target) st.target.request = { ...st.cursor };
    });
  }
  const rect = cv.getBoundingClientRect();
  st.target = w._shoalUi;
  st.at = win.performance.now();
  if (st.px != null && rect.width > 0 && rect.height > 0) {
    const px = (st.px - rect.left) * cv.width / rect.width;
    const py = (st.py - rect.top) * cv.height / rect.height;
    st.cursor = { x: (px - X(0)) / scale, y: (Y(0) - py) / scale };
    w._shoalUi.cursor = st.cursor;
  }
}

export default function shoal(arg = 'shoal', opts = {}) {
  const withTrophyStart = arg === 'shoal_trophy' || !!opts.startTrophy;
  const allowBank = opts.allowBank ?? (arg !== 'shoal_nodock');
  const bankScale = opts.bankScale ?? (allowBank ? 1.0 : 0.0);
  const useTheft = !opts.noTheft;
  const useScreen = !opts.noScreen;
  const useIdlePile = !opts.noIdlePile;
  const useDropTimer = !opts.noDropTimer;
  const useDualPlan = !opts.noDualPlan;
  const useStare = !opts.noStare;
  const useEmptyLeave = !opts.noEmptyLeave;

  const hulls = [], weldLog = [], departures = [], knownAliveIds = new Set(), minds = new Map();
  let initDone = false, pile = null, lastTick = -1, prevHeroDealt = 0, lastHeroFireT = -99;
  let packHarm = 0, everAttacked = false, pileAlarm = 0, theftHold = 0, lastHostility = 0;
  let playerCorpseSpawned = false, playerCorpseRoped = false, playerCorpseWelded = false, playerCorpseBanked = false, playerCorpseCarrierId = null;
  let weldsCompleted = 0, sortedDerelicts = 0, bankedHulls = 0, bankedShips = 0, shieldBlocks = 0, corpseBlocks = 0, shotsFiredAtHero = 0;
  const trawlReloads = [];
  let nextCastT = 0;

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        planHero: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        planFree: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        out: { thrust: 0, strafe: 0 }, path: null, noseFree: false, freeAimPoint: null, hCd: 0, dropTimer: 0,
      };
      minds.set(s.id, m);
    }
    return m;
  };

  function clearRocks(w, p, pad) {
    for (const k of rocksNear(w, p, pad + 3)) {
      const dx = p.x - k.x, dy = p.y - k.y, L = Math.hypot(dx, dy) || 1;
      if (L < k.r + pad) { p.x = k.x + (dx / L) * (k.r + pad + 1); p.y = k.y + (dy / L) * (k.r + pad + 1); }
    }
  }

  function initWorldState(w, team) {
    if (initDone || !team.length) return;
    initDone = true;
    let mx = 0, my = 0;
    for (const s of team) { mx += s.x; my += s.y; }
    mx /= team.length; my /= team.length;
    const baseAng = Math.atan2(my, mx);

    const rocks = rocksNear(w, { x: mx, y: my }, 42).filter(r => Math.hypot(r.x, r.y) >= 48);
    let px = Math.cos(baseAng) * 58, py = Math.sin(baseAng) * 58;
    if (rocks.length) {
      const a = rocks.reduce((b, r) => !b || Math.hypot(r.x - px, r.y - py) < Math.hypot(b.x - px, b.y - py) ? r : b, null);
      const ax = mx - a.x, ay = my - a.y, aL = Math.hypot(ax, ay) || 1;
      px = a.x + (ax / aL) * (a.r + 7); py = a.y + (ay / aL) * (a.r + 7);
    }
    if (Math.hypot(px, py) < 52) { const L = Math.hypot(px, py) || 1; px = (px / L) * 56; py = (py / L) * 56; }
    pile = { x: px, y: py, r: PILE_R };
    clearRocks(w, pile, 4.5);

    const rand = rng(w.seed * 31337 + 19);
    const nDerelicts = opts.derelicts ?? 3;
    for (let i = 0; i < nDerelicts; i++) {
      const a = baseAng + (i - 1) * 1.15 + (rand() - 0.5) * 0.45, rad = 18 + rand() * 13;
      const pt = { x: pile.x + Math.cos(a + Math.PI) * rad, y: pile.y + Math.sin(a + Math.PI) * rad };
      if (Math.hypot(pt.x, pt.y) < 28) { const L = Math.hypot(pt.x, pt.y) || 1; pt.x = (pt.x / L) * 30; pt.y = (pt.y / L) * 30; }
      clearRocks(w, pt, 2.5);
      hulls.push(makeLooseHull(500 + i, { x: pt.x, y: pt.y, yaw: rand() * 6.28, armed: false }));
    }

    if (withTrophyStart) {
      const hDef = SHIPS[w.hero.cls] ?? SHIPS.Vanguard;
      const pt = { x: Math.cos(baseAng) * 21, y: Math.sin(baseAng) * 21 };
      clearRocks(w, pt, 3.5);
      hulls.push(makeLooseHull(901, {
        x: pt.x, y: pt.y, yaw: headingOf(-pt.x, -pt.y), cls: w.hero.cls, gunName: opts.trophyGun ?? w.hero.gun.name,
        armed: true, isTrophy: true, mass: hDef.mass, inertia: hDef.inertia, radius: hDef.radius * 1.12,
      }));
    }
  }

  function handlePlayerTrawl(w) {
    while (trawlReloads.length && trawlReloads[0] <= w.t) trawlReloads.shift();
    const req = w._shoalUi?.request;
    if (req) w._shoalUi.request = null;
    if (req && w.hero.alive) {
      const active = w.tethers.find(r => r.a === w.hero && r.isTrawl);
      if (active) {
        trawlThrow(w, active, req);
      } else if (trawlReloads.length < TRAWL.ammoMax && w.t >= nextCastT) {
        const tgt = pickTrawlTarget(w, w.hero, req, hulls.filter(c => c.alive));
        if (tgt) {
          trawlHook(w, w.hero, tgt);
          trawlReloads.push(Math.max(w.t, trawlReloads.at(-1) ?? 0) + TRAWL.reloadSec);
          nextCastT = w.t + TRAWL.castCd;
        }
      }
    }
    applyTrawlDrag(w);
  }

  function syncShipsAndHostility(w, team) {
    packHarm = Math.max(0, packHarm * Math.exp(-DT / 16));
    if (w.hero.alive && w.hero.cmd.fire) lastHeroFireT = w.t;
    const dealtDelta = Math.max(0, (w.hero.dealt ?? 0) - prevHeroDealt);
    prevHeroDealt = w.hero.dealt ?? 0;
    if ((w.t - lastHeroFireT) < 2.2 && dealtDelta > 0.25) { packHarm += dealtDelta; if (packHarm > 4) everAttacked = true; }

    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (s.alive) knownAliveIds.add(s.id);
      else if (knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        if (!s.banked) {
          hulls.push(makeLooseHull(200 + s.id, {
            x: s.x, y: s.y, vx: s.vx * 0.4, vy: s.vy * 0.4, yaw: s.yaw, cls: s.cls, gunName: s.gun.name,
            armed: true, mass: s.d.mass, inertia: s.d.inertia, radius: s.d.radius * 1.12,
          }));
        }
      }
    }

    if (!w.hero.alive && !playerCorpseSpawned) {
      playerCorpseSpawned = true;
      const hDef = SHIPS[w.hero.cls] ?? SHIPS.Vanguard;
      hulls.push(makeLooseHull(901, {
        x: w.hero.x, y: w.hero.y, vx: w.hero.vx * 0.35, vy: w.hero.vy * 0.35, yaw: w.hero.yaw,
        cls: w.hero.cls, gunName: w.hero.gun.name, armed: true, isTrophy: true,
        mass: hDef.mass, inertia: hDef.inertia, radius: hDef.radius * 1.12,
      }));
      w.events.push({ t: w.t, e: 'hero_hull_dropped', x: w.hero.x, y: w.hero.y, gun: w.hero.gun.name });
    }

    if (!w.hero.alive) { pileAlarm = 0; theftHold = 0; lastHostility = 0; return; }
    const h = w.hero;
    // Guard actual resting hulls inside the pile (not an empty coordinate and not outer wrecks being pushed inward).
    let hullIntr = 0;
    if (pile) {
      for (const c of hulls) {
        if (!c.alive || !c.sorted) continue;
        hullIntr += 0.65 * Math.exp(-Math.max(0, dist(h, c) - 8.5) / 2.6);
      }
    }
    const rawIntr = clamp(hullIntr, 0, 1);
    pileAlarm = clamp(pileAlarm * Math.exp(-DT / 2.8) + rawIntr * DT * 3.5, 0, 1);

    let theft = 0;
    if (useTheft && pile) {
      const hTow = w.tethers.find(r => r.a === h && hulls.includes(r.b));
      if (hTow) {
        const b = hTow.b, px = pile.x - b.x, py = pile.y - b.y, pL = Math.hypot(px, py) || 1;
        const dir = Math.max((b.vx * px + b.vy * py) / pL, (h.vx * px + h.vy * py) / pL);
        theftHold = dir < -2.2 ? clamp(theftHold + DT / 1.25, 0, 1) : Math.max(0, theftHold - DT * 1.5);
        theft = theftHold;
      } else {
        theftHold = 0;
      }
    }

    if (h.cmd.fire && team.some(s => dist(s, h) < 58)) {
      const hn = nose(h);
      for (const s of team) {
        const dx = s.x - h.x, dy = s.y - h.y, d = Math.hypot(dx, dy) || 1;
        if (d < 58 && (dx * hn.x + dy * hn.y) / d > 0.90) { packHarm = Math.max(packHarm, 20); everAttacked = true; break; }
      }
    }
    lastHostility = clamp(packHarm / 22 + theft + pileAlarm, 0, 1);
  }

  function resolvePhysicalShields(w, team) {
    if (!w.shots.length) return;
    const liveH = hulls.filter(c => c.alive), keep = [];
    for (const b of w.shots) {
      const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT;
      let blocked = false;
      if (b.by.side === 0) {
        for (const s of team) {
          if (!s.welds?.length) continue;
          const tShip = segHitT(b.x, b.y, x2, y2, s.x, s.y, s.d.radius);
          let bestT = Infinity, hitW = null;
          for (const wld of s.welds) {
            if (!wld.enableShield) continue;
            const wp = weldWorldPos(s, wld);
            const tw = segHitT(b.x, b.y, x2, y2, wp.x, wp.y, wld.r);
            if (tw < bestT) { bestT = tw; hitW = wld; }
          }
          if (hitW && bestT <= 1 && bestT <= tShip) {
            hitW.flash = 0.16; shieldBlocks++; blocked = true;
            w.events.push({ t: w.t, e: 'weld_block', id: s.id, slot: hitW.slotName });
            break;
          }
        }
      }
      if (!blocked) {
        for (const c of liveH) {
          if (segHitT(b.x, b.y, x2, y2, c.x, c.y, c.d.radius + 0.35) <= 1) {
            c.hitFlash = 0.14; corpseBlocks++; blocked = true; break;
          }
        }
      }
      if (!blocked) keep.push(b);
    }
    w.shots = keep;
  }

  function tickHullsAndWelds(w, team) {
    if (w.tick === lastTick) return;
    lastTick = w.tick;
    for (const s of team) if (s.welds) for (const wld of s.welds) if (wld.flash > 0) wld.flash = Math.max(0, wld.flash - DT);
    for (const c of hulls) { c.pullX = 0; c.pullY = 0; if (c.hitFlash > 0) c.hitFlash = Math.max(0, c.hitFlash - DT); }

    const towedBy = new Map(), tetherByHull = new Map();
    for (const r of w.tethers) {
      if (r.b.rank !== 'salvage' || !r.b.alive || !r.a.alive) continue;
      if (r.a.side === 1) { towedBy.set(r.b.id, r.a); tetherByHull.set(r.b.id, r); }
      const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
      if (L > r.len) {
        const nx = dx / L, ny = dy / L, sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
        const pull = clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce);
        r.b.pullX -= nx * pull / r.b.d.mass; r.b.pullY -= ny * pull / r.b.d.mass;
      }
    }

    const drag = 1 / (1 + 0.40 * DT);
    for (const c of hulls) {
      if (!c.alive) continue;
      const hauler = towedBy.get(c.id);
      if (!hauler) { c.winching = false; c.d.maxSpeed = 32; }
      const ox = c.x, oy = c.y;
      c.vx = c.vx * drag + c.pullX * DT; c.vy = c.vy * drag + c.pullY * DT;
      const sp = Math.hypot(c.vx, c.vy);
      if (sp > c.d.maxSpeed) { c.vx *= c.d.maxSpeed / sp; c.vy *= c.d.maxSpeed / sp; }
      c.x += c.vx * DT; c.y += c.vy * DT;

      if (w.hero.alive) {
        const h = w.hero, dx = c.x - h.x, dy = c.y - h.y, L = Math.hypot(dx, dy) || 1e-6, pen = h.d.radius + c.d.radius - L;
        if (pen > 0) {
          const nx = dx / L, ny = dy / L, M = h.d.mass + c.d.mass;
          h.x -= nx * pen * (c.d.mass / M); h.y -= ny * pen * (c.d.mass / M);
          c.x += nx * pen * (h.d.mass / M); c.y += ny * pen * (h.d.mass / M);
          const vn = (c.vx - h.vx) * nx + (c.vy - h.vy) * ny;
          if (vn < 0) {
            const J = -1.35 * vn * h.d.mass * c.d.mass / M;
            h.vx -= (J / h.d.mass) * nx; h.vy -= (J / h.d.mass) * ny;
            c.vx += (J / c.d.mass) * nx; c.vy += (J / c.d.mass) * ny;
            c.lastHeroPushT = w.t;
          }
        }
      }
      for (const rock of rocksNear(w, c, c.d.radius)) {
        const dx = c.x - rock.x, dy = c.y - rock.y, L = Math.hypot(dx, dy) || 1e-6, pen = rock.r + c.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L;
        c.x += nx * pen; c.y += ny * pen;
        const vn = c.vx * nx + c.vy * ny;
        if (vn < 0) { c.vx -= 1.3 * vn * nx; c.vy -= 1.3 * vn * ny; }
      }

      if (!c.armed && pile) {
        const nowIn = dist(c, pile) <= pile.r - 1.5;
        if (nowIn && !c.sorted) {
          c.sorted = true; sortedDerelicts++;
          if (hauler) w.tethers = w.tethers.filter(t => t.b !== c);
          w.events.push({ t: w.t, e: 'hull_sorted', id: c.id, x: c.x, y: c.y });
        } else if (!nowIn && c.sorted && dist(c, pile) > pile.r + 2.5) c.sorted = false;
      }

      if (hauler && c.armed) {
        c.towedDist += Math.hypot(c.x - ox, c.y - oy);
        const clearOfHero = !w.hero.alive || dist(c, w.hero) >= CLEAR_R;
        if (c.towedDist >= (w.hero.alive ? TOW_DIST : 4.0) && clearOfHero) {
          const slotsOpen = (hauler.welds?.length ?? 0) < WELD_SLOTS.length;
          if (!slotsOpen) {
            if (pile && dist(c, pile) <= pile.r) {
              c.alive = false; bankedHulls += 1;
              w.tethers = w.tethers.filter(t => t.b !== c);
              w.events.push({ t: w.t, e: 'bank_loose_hull', id: c.id });
            }
          } else {
            c.winching = true; c.d.maxSpeed = 38;
            const r = tetherByHull.get(c.id);
            if (r) { r.min = 1.4; r.reel = 11.0; r.stiffness = 8500; r.damping = 3000; r.maxForce = 18000; }
            const slotPos = weldWorldPos(hauler, WELD_SLOTS[hauler.welds?.length ?? 0]);
            const snapDist = Math.hypot(c.x - slotPos.x, c.y - slotPos.y);
            if (snapDist < 4.5 && snapDist > 1e-4) {
              const fx = clamp(1800 * (slotPos.x - c.x) - 520 * (c.vx - hauler.vx), -9000, 9000);
              const fy = clamp(1800 * (slotPos.y - c.y) - 520 * (c.vy - hauler.vy), -9000, 9000);
              c.vx += (fx / c.d.mass) * DT; c.vy += (fy / c.d.mass) * DT;
              hauler.vx -= (fx / hauler.d.mass) * DT; hauler.vy -= (fy / hauler.d.mass) * DT;
            }
            if (snapDist <= 1.25) {
              c.alive = false; c.welded = true; c.winching = false; weldsCompleted++;
              w.tethers = w.tethers.filter(t => t.b !== c);
              weldLog.push({ t: +w.t.toFixed(2), haulerId: hauler.id, count: (hauler.welds?.length ?? 0) + 1, snapDist: +snapDist.toFixed(3), isTrophy: c.isTrophy });
              attachPhysicalWeld(w, hauler, c, { enableShield: true, enableGun: true });
              const wld = hauler.welds[hauler.welds.length - 1];
              if (wld) {
                wld.value = c.value;
                if (c.isTrophy) {
                  wld.isTrophy = true; wld.r = 1.25; playerCorpseWelded = true; playerCorpseCarrierId = hauler.id;
                  w.events.push({ t: w.t, e: 'hero_hull_bolted', id: hauler.id, gun: c.gunName });
                }
              }
            }
          }
        }
      }
    }

    // Leave at the pile when the single-cost planner itself stays in the pile ring.
    // Laden ships bank their bolted hulls; when under fire with the pile finished and nothing loose,
    // unladen ships can also leave with what they already gathered (zero timers, zero mode switches).
    const sortedNow = hulls.filter(c => !c.armed && c.sorted).length;
    if (pile && bankScale > 0) {
      for (const s of team) {
        const nw = s.welds?.length ?? 0;
        const heroFar = !w.hero.alive || dist(s, w.hero) >= 40;
        const canLeaveEmpty = useEmptyLeave && nw === 0 && sortedNow >= 2 && everAttacked && heroFar;
        const isTowing = w.tethers.some(r => r.a === s && r.b.rank === 'salvage');
        if (s.alive && (nw > 0 || canLeaveEmpty) && !isTowing && dist(s, pile) <= pile.r) {
          const m = minds.get(s.id), endPt = m?.path?.[m.path.length - 1];
          if (endPt && Math.hypot(endPt.x - pile.x, endPt.y - pile.y) <= pile.r + 1.5) {
            const carryingTrophy = (s.welds ?? []).some(x => x.isTrophy);
            s.banked = true; s.alive = false;
            bankedHulls += nw; bankedShips++;
            if (carryingTrophy) playerCorpseBanked = true;
            departures.push({ t0: w.t, x: s.x, y: s.y, yaw: s.yaw, nw, trophy: carryingTrophy });
            w.tethers = w.tethers.filter(r => r.a !== s && r.b !== s);
            w.events.push({ t: w.t, e: 'bank_haul', id: s.id, hulls: nw, trophy: carryingTrophy, x: s.x, y: s.y });
          }
        }
      }
    }
  }

  // ---------- ONE CONTINUOUS EXPECTED-HULLS POTENTIAL H(q) ----------
  function makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, mates, myTowHull, gunAllowed) {
    const nWelds = s.welds?.length ?? 0, myMass = s.d.mass / MASS_UNIT;
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    const vuln = Math.min(3.5, 1 / ((0.22 + 0.78 * hpFrac) ** 2));
    const slotsOpen = nWelds < WELD_SLOTS.length, heroAlive = w.hero.alive, host = heroAlive ? lastHostility : 0;
    const frontShieldCover = (gunAllowed && nWelds > 0) ? clamp(0.45 + 0.22 * (nWelds - 1), 0, 0.88) : 0;
    const gunMult = 1 + 0.65 * nWelds;
    const effRange = Math.max(s.gun.range, ...(s.welds ?? []).map(x => x.enableGun ? x.gun.range : 0));
    const optR = Math.min(34, effRange * 0.56);
    const mateTowByHull = new Map();
    for (const r of w.tethers) if (r.b.rank === 'salvage' && r.b.alive && r.a !== s && r.a.alive && r.a.side === 1) mateTowByHull.set(r.b.id, r.a);

    const fireAt = (px, py, ex, ey, range, spreadOk, mult = 1) => {
      const r = Math.hypot(px - ex, py - ey) || 1e-6;
      if (r > range * 1.02) return 0;
      const opt = Math.min(34, range * 0.56), sig = Math.max(10, range * 0.35);
      return Math.exp(-0.5 * ((r - opt) / sig) ** 2) * mult * spreadOk;
    };

    return (q, k, t) => {
      const ex = heroAlive ? p.x + p.vx * t : (pile?.x ?? 0);
      const ey = heroAlive ? p.y + p.vy * t : (pile?.y ?? 0);
      const rx = q.x - ex, ry = q.y - ey, rH = heroAlive ? (Math.hypot(rx, ry) || 1e-6) : 999;
      const angH = Math.atan2(ry, rx);

      let crowd = 0, mateFireSum = 0;
      for (const om of mates) {
        const gp = om.path[Math.min(k, om.path.length - 1)];
        const da = wrap(angH - Math.atan2(gp.y - ey, gp.x - ex)) / 0.78;
        crowd += Math.exp(-0.5 * da * da);
        if (!om.noseFree && !om.towing && heroAlive) mateFireSum += fireAt(gp.x, gp.y, ex, ey, om.range, 1, om.gunMult);
      }
      const spreadOk = 1 / (1 + 0.55 * crowd);
      // Heavy welded ships close slower (sqrt(myMass)); bolted guns raise in-range firepower, not chase speed.
      const tEngage = Math.max(0, rH - optR) * Math.sqrt(myMass) / 26;
      const reachP = (myTowHull || !heroAlive) ? 0 : 0.55 * Math.exp(-0.46 * tEngage) * spreadOk;
      const activeFire = (myTowHull || !gunAllowed || !heroAlive) ? 0 : 0.65 * fireAt(q.x, q.y, ex, ey, effRange, spreadOk, gunMult);
      const myFire = reachP + activeFire;

      let eLoose = 0, bestLooseP = 0, bestAnyP = 0;
      for (const c of activeHulls) {
        const towedByMe = myTowHull === c, mateHauler = mateTowByHull.get(c.id) ?? null;
        const heroTowingC = heroAlive && w.tethers.some(r => r.a === w.hero && r.b === c);
        const canTake = !heroTowingC && (!c.armed || slotsOpen);
        const cSp = Math.hypot(c.vx, c.vy);
        let cx = c.x + c.vx * t, cy = c.y + c.vy * t, estTowed = c.towedDist;
        if (towedByMe) {
          const pullFrac = clamp((Math.hypot(q.x - c.x, q.y - c.y) - 5.2) / 9, 0, 0.9);
          cx = c.x + (q.x - c.x) * pullFrac; cy = c.y + (q.y - c.y) * pullFrac;
          estTowed += Math.hypot(cx - c.x, cy - c.y);
        } else if (mateHauler) {
          const gp = minds.get(mateHauler.id)?.path?.[Math.min(k, 9)];
          if (gp) { cx = 0.55 * c.x + 0.45 * gp.x; cy = 0.55 * c.y + 0.45 * gp.y; }
        }
        const dHeroC = heroAlive ? Math.hypot(ex - cx, ey - cy) : 999;
        let pCatch = 1.0;
        if (towedByMe) {
          const ax = (!c.armed || !heroAlive) && pile ? (pile.x - cx) : (cx - ex);
          const ay = (!c.armed || !heroAlive) && pile ? (pile.y - cy) : (cy - ey);
          const aL = Math.hypot(ax, ay) || 1, qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
          pCatch = Math.exp(-0.26 * (1 - (ax * qx + ay * qy) / (aL * qL)));
        } else if (!mateHauler) {
          // Poisson team catch probability: stationary hulls (cSp~0, beta=3.2) saturate with 1 hauler;
          // fast escaping hulls (cSp~25-30, tauFree>>14, beta~0.55) need forward-thrust pursuit across 3-4 ships.
          const tauFree = 16 + 1.25 * cSp, tauMe = gunAllowed ? 14 : tauFree;
          const beta = 3.2 / (1 + cSp / 6.0);
          const tx = cx + c.vx * 0.45, ty = cy + c.vy * 0.45;
          let rate = canTake ? Math.exp(-Math.hypot(q.x - tx, q.y - ty) / tauMe) : 0;
          for (const om of mates) if (!om.towing && (!c.armed || om.slotsOpen)) {
            const gp = om.path[Math.min(k, om.path.length - 1)];
            rate += Math.exp(-Math.hypot(gp.x - tx, gp.y - ty) / (om.noseFree ? tauFree : 14));
          }
          pCatch = 1 - Math.exp(-beta * rate);
        }

        let dHaul = 0;
        if (!c.armed && pile) {
          const exC = cx + ((!towedByMe && !mateHauler) ? c.vx * 1.0 : 0);
          const eyC = cy + ((!towedByMe && !mateHauler) ? c.vy * 1.0 : 0);
          dHaul = Math.max(0, Math.hypot(exC - pile.x, eyC - pile.y) - (pile.r - 1.5));
        } else {
          const remPull = Math.max(0, (heroAlive ? TOW_DIST : 4.0) - estTowed);
          const remClear = heroAlive ? Math.max(0, CLEAR_R - dHeroC) : 0;
          dHaul = Math.max(remPull, remClear) + 0.35 * Math.min(remPull, remClear);
        }

        let interpose = 1.0, escort = 0;
        if (useScreen && !towedByMe && heroAlive) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          const perp = Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj));
          interpose = 1.0 + 0.75 * Math.exp(-perp / 14);
          escort = 0.85 * Math.exp(-Math.hypot(q.x - (ex + 0.65 * hx), q.y - (ey + 0.65 * hy)) / 14);
        }
        // Only screen haulers against a foe actually firing at the pack; against non-firing intruders, sprint to recover hulls!
        const haulThreat = clamp(packHarm / 18, 0, 1);
        const lambdaC = haulThreat * THREAT_LAMBDA * Math.exp(-dHeroC / 28) / (1 + 1.65 * (mateFireSum + activeFire * interpose + escort));
        const haulFrac = 1 / (1 + (BASE_DECAY + lambdaC) * (dHaul / 16));
        const pDeliver = haulFrac * pCatch;
        eLoose += c.value * HULL_VAL_SCALE * pDeliver;
        if (!mateHauler) {
          bestAnyP = Math.max(bestAnyP, pDeliver);
          if (c.armed && slotsOpen) bestLooseP = Math.max(bestLooseP, pDeliver);
        }
      }

      const dHeroPile = (heroAlive && pile) ? Math.hypot(ex - pile.x, ey - pile.y) : 0;
      const heroHullVal = 2.4 * Math.exp(-Math.max(0, dHeroPile - 45) / 120);
      const pKillHero = heroAlive ? (1 - Math.exp(-0.58 * (mateFireSum + myFire))) : 0;
      const eHero = host * heroHullVal * pKillHero;

      const noseOff = heroAlive ? Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48 : 3;
      const inNose = heroAlive ? Math.exp(-0.5 * noseOff * noseOff) : 0;
      const lambdaSelf = host * THREAT_LAMBDA * (0.12 + 0.88 * inNose) * Math.exp(-rH / 16) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
      const eSelf = Math.min(1.6, myMass) * Math.exp(-lambdaSelf * 0.9);

      // Expected hulls from leaving with what we hold vs staying for one more hull.
      let eBank = 0;
      if (pile && bankScale > 0 && !myTowHull) {
        const carriedVal = nWelds ? s.welds.reduce((a, x) => a + (x.value ?? 1.0), 0) : 0;
        const pMore = (slotsOpen && heroAlive) ? clamp(hpFrac * Math.max(bestLooseP, host * pKillHero * 1.35), 0, 1) : 0;
        let bankAdv = 0;
        if (nWelds > 0) {
          bankAdv = Math.max(0, carriedVal - (slotsOpen ? (carriedVal + 1.0) * pMore : 0));
        } else if (useEmptyLeave && sortedNow >= 2 && everAttacked) {
          // Leave with the gathered pile only when the attacker stays well outside gun range and no easy loose hull remains.
          const share = sortedNow / Math.max(1, activeTeam.length);
          const pMoreAny = heroAlive ? clamp(hpFrac * Math.max(bestAnyP, host * pKillHero * 1.35), 0, 1) : 0;
          const outOfRange = Math.exp(-Math.max(0, Math.max(42, effRange * 1.30) - rH) / 4.5);
          bankAdv = Math.max(0, (1.0 + share) * (1 - 1.75 * pMoreAny) * outOfRange);
        }
        if (bankAdv > 0) {
          const dPile = Math.hypot(q.x - pile.x, q.y - pile.y);
          const progPile = 0.55 * Math.exp(-dPile / 22) + 0.45 / (1 + dPile / 90);
          const lambdaHome = host * THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
          eBank = bankScale * bankAdv * HULL_VAL_SCALE * progPile * Math.exp(-lambdaHome * 1.2);
        }
      }

      const eIdle = (useIdlePile && pile && !activeHulls.length)
        ? (1 - host) * 0.65 * Math.exp(-Math.max(0, Math.hypot(q.x - pile.x, q.y - pile.y) - 14) / 22) : 0;
      let heroAvoid = 0;
      if (heroAlive && s.seesFoe) {
        const gH = rH - (s.d.radius + w.hero.d.radius);
        if (host < 0.28) {
          if (gH < 2.4) heroAvoid = 250;
          else if (gH < 9.0) heroAvoid = 55 * ((9.0 - gH) / 6.6) ** 2;
        } else {
          if (gH < 1.4) heroAvoid = 180;
          else if (gH < 3.5) heroAvoid = 4.5 * (3.5 - gH) / 2.1;
        }
      }
      return -6.0 * (eLoose + eHero + eSelf + eBank + eIdle) + safety(q, k, s, rocks, mates) + heroAvoid;
    };
  }

  return {
    name: 'shoal:' + arg,
    stats: () => ({
      weldsCompleted, sortedDerelicts: hulls.filter(c => !c.armed && c.sorted).length, sortEvents: sortedDerelicts,
      bankedHulls, bankedShips, shieldBlocks, corpseBlocks, shotsFiredAtHero,
      hostility: +lastHostility.toFixed(3), packHarm: +packHarm.toFixed(1),
      playerCorpseSpawned, playerCorpseRoped, playerCorpseWelded, playerCorpseBanked, playerCorpseCarrierId,
      pile, homeDock: pile, hulls, cousins: hulls, weldLog, departures,
    }),

    act(w, team) {
      initWorldState(w, team);
      handlePlayerTrawl(w);
      syncShipsAndHostility(w, team);
      resolvePhysicalShields(w, team);
      tickHullsAndWelds(w, team);

      const activeHulls = hulls.filter(c => c.alive && (c.armed || !c.sorted));
      const sortedNow = hulls.filter(c => !c.armed && c.sorted).length;
      const activeTeam = team.filter(s => s.alive);
      if (activeTeam.length === 0 && bankedShips > 0 && w.hero.alive && !w.verdict) {
        w.verdict = 'They left with their salvage';
      }
      const heroAlive = w.hero.alive;

      for (const s of activeTeam) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        const p = perceive(w, s);
        let myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage') ?? null;
        const slotsOpen = (s.welds?.length ?? 0) < WELD_SLOTS.length;

        if (!myTow && m.hCd <= 0) {
          const freeHull = activeHulls
            .filter(c => (!c.armed || slotsOpen) && dist(s, c) < 9.5 && !w.tethers.some(r => r.b === c && r.a.side === 1))
            .sort((a, b) => b.value - a.value || dist(s, a) - dist(s, b))[0];
          if (freeHull) {
            myTow = tether(w, s, freeHull, { len: 6.5, reel: 0.4, min: 5, snap: 13.5, seconds: 35 });
            if (freeHull.isTrophy && !w.hero.alive) playerCorpseRoped = true;
            m.hCd = 2.0;
          }
        }

        // Wonder's sight-stare weight: saturates to 1.0 by 50 u once sighted (accounting for 0.42 s reaction delay).
        const dSP = Math.hypot(p.x - s.x, p.y - s.y);
        const fresh = clamp(1 - Math.max(0, (p.age ?? 0) - 0.50) / 1.2, 0, 1);
        const stareW = (useStare && heroAlive) ? clamp((72 - dSP) / 14, 0, 1) * fresh : 0;
        const calmFactor = clamp(1 - (lastHostility - 0.30) / 0.20, 0, 1);
        const freeStare = stareW * calmFactor;

        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const mates = activeTeam.filter(o => o !== s).map(o => {
            const om = minds.get(o.id);
            if (!om?.path) return null;
            return {
              path: om.path, noseFree: om.noseFree,
              towing: w.tethers.some(r => r.a === o && r.b.rank === 'salvage'),
              slotsOpen: (o.welds?.length ?? 0) < WELD_SLOTS.length,
              range: Math.max(o.gun.range, ...(o.welds ?? []).map(x => x.enableGun ? x.gun.range : 0)),
              gunMult: 1 + 0.65 * (o.welds?.length ?? 0),
            };
          }).filter(Boolean);

          const costHero = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, mates, myTow?.b ?? null, true);
          const costFree = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, mates, myTow?.b ?? null, false);
          const faceHero = (q, t) => heroAlive ? headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y) : headingOf((pile?.x ?? 0) - q.x, (pile?.y ?? 0) - q.y);

          const eps = 3.0, qBase = { x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw };
          const gx = -(costFree({ ...qBase, x: s.x + eps }, 0, 0.3) - costFree({ ...qBase, x: s.x - eps }, 0, 0.3)) / (2 * eps);
          const gy = -(costFree({ ...qBase, y: s.y + eps }, 0, 0.3) - costFree({ ...qBase, y: s.y - eps }, 0, 0.3)) / (2 * eps);
          const gL = Math.hypot(gx, gy);
          const sprintTarget = gL > 1e-4 ? { x: s.x + (gx / gL) * 40, y: s.y + (gy / gL) * 40 } : (pile ?? { x: p.x, y: p.y });
          const faceFree = (q, t) => {
            const fw = headingOf(sprintTarget.x - q.x, sprintTarget.y - q.y);
            if (!useStare || freeStare <= 0.05) return fw;
            const fh = headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);
            return wrap(fw + freeStare * wrap(fh - fw));
          };

          const solHero = m.planHero.solve(w, s, costHero, faceHero);
          const solFree = useDualPlan ? m.planFree.solve(w, s, costFree, faceFree) : { cost: Infinity };

          let dropWins = false;
          if (myTow && !myTow.b.winching) {
            const costNoTow = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, mates, null, heroAlive);
            const solNoTow = m.planHero.solve(w, s, costNoTow, heroAlive ? faceHero : faceFree);
            if (solNoTow.cost + 0.7 < Math.min(solHero.cost, solFree.cost)) {
              m.dropTimer += 0.12;
              if (!useDropTimer || m.dropTimer >= 0.36) {
                w.tethers = w.tethers.filter(r => r !== myTow); myTow = null;
                m.out = solNoTow; m.path = solNoTow.path; m.noseFree = !heroAlive; m.dropTimer = 0; dropWins = true;
              }
            } else m.dropTimer = Math.max(0, m.dropTimer - 0.06);
          }

          if (!dropWins) {
            const freeBias = !heroAlive ? -2.0 : (m.noseFree ? -0.15 : 0.15);
            if (useDualPlan && solFree.cost + freeBias < solHero.cost) {
              m.out = solFree; m.path = solFree.path; m.noseFree = true; m.freeAimPoint = sprintTarget;
            } else {
              m.out = solHero; m.path = solHero.path; m.noseFree = false; m.freeAimPoint = sprintTarget;
            }
          }
        }

        if (myTow && myTow.b.winching) {
          const c = myTow.b, nextSlot = WELD_SLOTS[s.welds?.length ?? 0];
          const wantYaw = wrap(headingOf(c.x - s.x, c.y - s.y) - (nextSlot ? headingOf(nextSlot.lx, nextSlot.ly) : 0));
          const fn = nose(s), rxN = Math.cos(s.yaw), ryN = Math.sin(s.yaw);
          const dvx = c.vx - s.vx, dvy = c.vy - s.vy;
          s.cmd.thrust = clamp((dvx * fn.x + dvy * fn.y) * 0.12, -0.6, 0.6);
          s.cmd.strafe = clamp((dvx * rxN + dvy * ryN) * 0.12, -0.6, 0.6);
          s.cmd.yaw = aimYaw(s, wantYaw); s.cmd.fire = false; s._noseFree = true;
          continue;
        }

        s._noseFree = m.noseFree;
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        const workPt = m.freeAimPoint ?? pile ?? { x: s.x, y: s.y };
        const wx = workPt.x - s.x, wy = workPt.y - s.y, wL = Math.hypot(wx, wy) || 1;
        s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;

        if (!heroAlive) {
          s.cmd.yaw = aimYaw(s, headingOf(wx, wy));
          s.cmd.fire = false;
        } else {
          const g = s.gun, L = lead(s, p, g.speed), hx = L.x - s.x, hy = L.y - s.y, hL = Math.hypot(hx, hy) || 1;
          const wHost = m.noseFree ? 0 : clamp(lastHostility * 1.35, 0, 1) ** 2;
          const wAim = m.noseFree ? freeStare : Math.max(stareW, wHost);
          const ax = (1 - wAim) * (wx / wL) + wAim * (hx / hL);
          const ay = (1 - wAim) * (wy / wL) + wAim * (hy / hL);
          s.cmd.yaw = aimYaw(s, Math.hypot(ax, ay) > 1e-4 ? headingOf(ax, ay) : headingOf(hx, hy));

          const D = Math.hypot(p.x - s.x, p.y - s.y), headH = headingOf(hx, hy);
          const canShoot = lastHostility > 0.28 && !m.noseFree && !myTow;
          let ok = canShoot && s.seesFoe && D < g.range * 0.95 && Math.abs(wrap(headH - s.yaw)) < Math.max(3.5 * RAD, Math.atan(1.6 / Math.max(1, D))) && clearLine(w, s, p);
          if (ok) {
            const n = nose(s);
            for (const o of activeTeam) if (o !== s) {
              const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y;
              if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { ok = false; break; }
            }
            if (ok) for (const c of hulls) if (c.alive) {
              const cx = c.x - s.x, cy = c.y - s.y, al = cx * n.x + cy * n.y;
              if (al > 0 && al < D && Math.abs(cx * n.y - cy * n.x) < c.d.radius + 0.6) { ok = false; break; }
            }
          }
          s.cmd.fire = ok;
          if (lastHostility <= 0.28) s._noseFree = true;
        }

        const shotsBefore = w.shots.length;
        if (s.cmd.fire) shotsFiredAtHero++;
        if (s.welds?.length && heroAlive && !s._noseFree && lastHostility > 0.28) {
          for (const wld of s.welds) tickBoltedGun(w, s, wld, p);
        }
        if (w.shots.length > shotsBefore) shotsFiredAtHero += (w.shots.length - shotsBefore);
      }
    },

    scene(ctx, w, { X, Y, s: scale }) {
      attachPlayInput(w, ctx, X, Y, scale);
      ctx.save();
      if (pile) {
        ctx.strokeStyle = 'rgba(255,180,84,0.62)'; ctx.fillStyle = 'rgba(255,180,84,0.07)';
        ctx.lineWidth = 2; ctx.setLineDash([7, 5]);
        ctx.beginPath(); ctx.arc(X(pile.x), Y(pile.y), pile.r * scale, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
        ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(255,180,84,0.78)'; ctx.font = '11px system-ui'; ctx.textAlign = 'center';
        const sortedN = hulls.filter(c => !c.armed && c.sorted).length;
        ctx.fillText(bankedHulls ? `SHOAL PILE (${sortedN} sorted · ${bankedHulls} banked)` : `SHOAL PILE (${sortedN} sorted)`, X(pile.x), Y(pile.y) - pile.r * scale - 6);
        ctx.textAlign = 'left';
      }
      // Visible departure rings so the player clearly sees ships leaving with their salvage
      for (const d of departures) {
        const age = w.t - d.t0;
        if (age < 0 || age > 2.0) continue;
        const a = 1 - age / 2.0;
        ctx.strokeStyle = `rgba(255,210,127,${(a * 0.85).toFixed(2)})`; ctx.lineWidth = 2.5 * a;
        ctx.beginPath(); ctx.arc(X(d.x), Y(d.y), (1.5 + age * 5.5) * scale, 0, Math.PI * 2); ctx.stroke();
      }
      // Player Trawl harpoon rope, throw arrow, and 3 ammo pips
      const h = w.hero, pTow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (pTow && h.alive) {
        const b = pTow.b;
        ctx.strokeStyle = pTow.left < 1.0 ? '#ff6b6b' : '#7fd4ff'; ctx.lineWidth = 2.2;
        ctx.beginPath(); ctx.moveTo(X(h.x), Y(h.y)); ctx.lineTo(X(b.x), Y(b.y)); ctx.stroke();
        if (w._shoalUi?.cursor) {
          const cur = w._shoalUi.cursor, dx = cur.x - b.x, dy = cur.y - b.y, L = Math.hypot(dx, dy) || 1;
          ctx.strokeStyle = '#ffd27f'; ctx.lineWidth = 2;
          ctx.beginPath(); ctx.moveTo(X(b.x + dx / L * 2), Y(b.y + dy / L * 2)); ctx.lineTo(X(b.x + dx / L * 4.6), Y(b.y + dy / L * 4.6)); ctx.stroke();
        }
      }
      if (h.alive) {
        const ready = TRAWL.ammoMax - trawlReloads.length;
        for (let i = 0; i < TRAWL.ammoMax; i++) {
          ctx.fillStyle = i < ready ? '#7fd4ff' : '#334155';
          ctx.beginPath(); ctx.arc(X(h.x + (i - 1) * 0.65), Y(h.y - 2.1), Math.max(2, 0.16 * scale), 0, Math.PI * 2); ctx.fill();
        }
      }
      for (const c of hulls) {
        if (!c.alive) continue;
        ctx.save(); ctx.translate(X(c.x), Y(c.y)); ctx.rotate(-c.yaw);
        const rr = c.d.radius * 0.82 * scale, shape = c.isTrophy ? HERO_HULL : VAL_HULL;
        ctx.fillStyle = c.hitFlash > 0 ? '#fff' : (c.isTrophy ? '#58d5ff' : (c.armed ? '#8e78b8' : (c.sorted ? '#6b604e' : '#7b8798')));
        ctx.strokeStyle = c.isTrophy ? '#fff' : (c.sorted ? '#ffb454' : '#181c28'); ctx.lineWidth = c.isTrophy ? 2 : 1.4;
        ctx.beginPath(); shape.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr)); ctx.closePath(); ctx.fill(); ctx.stroke();
        ctx.restore();
      }
      for (const sh of w.ships) {
        if (!sh.alive || !sh.welds?.length) continue;
        for (const wld of sh.welds) {
          const wp = weldWorldPos(sh, wld);
          ctx.strokeStyle = '#ffb454'; ctx.lineWidth = Math.max(2, 0.35 * scale);
          ctx.beginPath(); ctx.moveTo(X(sh.x), Y(sh.y)); ctx.lineTo(X(wp.x), Y(wp.y)); ctx.stroke();
          ctx.save(); ctx.translate(X(wp.x), Y(wp.y)); ctx.rotate(-sh.yaw);
          const rr = wld.r * (wld.isTrophy ? 0.9 : 0.78) * scale, shape = wld.isTrophy ? HERO_HULL : VAL_HULL;
          ctx.fillStyle = wld.flash > 0 ? '#fff' : (wld.isTrophy ? '#58d5ff' : '#7c6a9c');
          ctx.strokeStyle = wld.flash > 0 ? '#fff' : '#ffb454'; ctx.lineWidth = wld.flash > 0 ? 2.6 : 1.6;
          ctx.beginPath(); shape.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr)); ctx.closePath(); ctx.fill(); ctx.stroke();
          ctx.restore();
        }
      }
      ctx.restore();
    },

    draw(ctx, w, { X, Y }) {
      ctx.save(); ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id);
        if (!m || !sh.alive) continue;
        const nw = sh.welds?.length ?? 0;
        ctx.fillStyle = lastHostility <= 0.28 ? '#7ee787' : (nw ? '#ffb454' : '#7fd4ff');
        ctx.fillText(`${lastHostility <= 0.28 ? 'SORT' : (m.noseFree ? 'HAUL' : 'FIGHT')}${nw ? ` [${nw}x ${sh.d.mass.toFixed(0)}t]` : ''}`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
