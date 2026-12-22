// Shoal Scavengers: one continuous expected-hulls potential H(q), no goodwill score,
// readable sight-stare nose on actual-hull guarding, zero-timer haul-out when nothing
// is left to gain, physical dead-hull welding, and E-key Trawl harpoon in play.html.
import {
  DT, SHIPS, GUNS, makePlanner, safety, perceive, tether, rocksNear, hurt,
  dist, headingOf, aimYaw, clamp, nose, wrap, clearLine, lead, rng
} from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos, tickBoltedGun, ripBossPlate, WELD_SLOTS, TOW_DIST, CLEAR_R } from '../r6/weld_phys.mjs';
import { TRAWL, trawlHook, trawlThrow, applyTrawlDrag, pickTrawlTarget } from '../r6/trawl_util.mjs';

export const variants = [
  {
    arg: 'shoal',
    label: 'Shoal · Scavengers (Harpoon)',
    note: 'They want hulls. Press E to hook a wreck or armoured carrier, E again to throw it or rip a bolted hull off. Pass quietly, throw them scrap to slip away, or strip their armour.',
    ships: 'shoal',
    bump: 'game',
    heals: 'all',
    friends: 'game',
  },
  {
    arg: 'shoal_trophy',
    label: 'Shoal · Scavengers (Your Last Wreck)',
    note: 'Your cyan hull from your last death is drifting nearby. Press E to hook and throw hulls or rip bolted plates off; back off and they bolt your own gun onto their prow.',
    ships: 'shoal',
    bump: 'game',
    heals: 'all',
    friends: 'game',
  },
];

const HERO_HULL = [[0, 1.7], [1.3, -1], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1]];
const VAL_HULL = [[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]];
const RAD = Math.PI / 180, MASS_UNIT = 215, THREAT_LAMBDA = 0.38, BASE_DECAY = 0.28, HULL_VAL_SCALE = 4.6, PILE_R = 10.5;
const knock = (w, s, dv) => { const d = Math.max(0, dv - 5) * 3; return s === w.hero ? Math.min(40, d) : d; };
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

const hullValue = (gunName, armed) => !armed ? 0.92 : 1.0 + (GUNS[gunName] ? Math.max(0, (GUNS[gunName].range - 30) / 28) : 0);

function makeLooseHull(id, { x, y, vx = 0, vy = 0, yaw = 0, cls = 'ValisMinion', gunName = null, armed = false, isTrophy = false, mass = 215, inertia = 100, radius = 1.12 }) {
  return {
    id, side: 2, rank: 'salvage', kind: isTrophy ? 'trophy' : (armed ? 'cousin' : 'derelict'),
    armed, isTrophy, cls, gunName, value: hullValue(gunName, armed), inertia,
    alive: true, welded: false, sorted: false, towedDist: 0, hitFlash: 0, winching: false, dealt: 0,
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
  st.target = w._shoalUi; st.at = win.performance.now();
  if (st.px != null && rect.width > 0 && rect.height > 0) {
    const px = (st.px - rect.left) * cv.width / rect.width, py = (st.py - rect.top) * cv.height / rect.height;
    st.cursor = { x: (px - X(0)) / scale, y: (Y(0) - py) / scale };
    w._shoalUi.cursor = st.cursor;
  }
}

function drawPoly(ctx, shape, rr, fill, stroke, lw) {
  ctx.fillStyle = fill; ctx.strokeStyle = stroke; ctx.lineWidth = lw;
  ctx.beginPath(); shape.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
  ctx.closePath(); ctx.fill(); ctx.stroke();
}

export default function shoal(arg = 'shoal', opts = {}) {
  const withTrophyStart = arg === 'shoal_trophy' || !!opts.startTrophy;
  const bankScale = opts.bankScale ?? ((opts.allowBank ?? (arg !== 'shoal_nodock')) ? 1.0 : 0.0);
  const allowRip = opts.allowRip ?? true;
  const homeSafe = opts.homeSafe ?? false;
  const rHome = opts.rHome ?? 48;
  const wantHulls = opts.wantHulls ?? true;
  const fetchFix = !!opts.fetchFix;
  const wearGun = opts.wearGun ?? true;
  const shoalWantsHeroHull = opts.shoalWantsHeroHull ?? true;
  const liveMode = opts.live ?? false;
  const hulls = [], weldLog = [], departures = [], knownAliveIds = new Set(), knownTeamIds = new Set(), minds = new Map(), trawlReloads = [], harmBy = new Map();
  let initDone = false, pile = null, lastTick = -1, lastHeroFireT = -99, nextCastT = 0, seenEvents = 0, lastMissT = -99, pendingReq = null, pendingWear = null;
  let packHarm = 0, everAttacked = false, pileAlarm = 0, theftHold = 0, lastHostility = 0;
  let playerCorpseSpawned = false, playerCorpseRoped = false, playerCorpseWelded = false, playerCorpseBanked = false, playerCorpseCarrierId = null;
  let weldsCompleted = 0, sortedDerelicts = 0, bankedHulls = 0, bankedShips = 0, shieldBlocks = 0, heroShieldBlocks = 0, corpseBlocks = 0, shotsFiredAtHero = 0;
  let heroWeldsDone = 0, shoalHeroHooks = 0, shoalHeroRips = 0;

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

  const clearRocks = (w, p, pad) => {
    for (const k of rocksNear(w, p, pad + 3)) {
      const dx = p.x - k.x, dy = p.y - k.y, L = Math.hypot(dx, dy) || 1;
      if (L < k.r + pad) { p.x = k.x + (dx / L) * (k.r + pad + 1); p.y = k.y + (dy / L) * (k.r + pad + 1); }
    }
  };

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
    for (let i = 0; i < (opts.derelicts ?? 3); i++) {
      const a = baseAng + (i - 1) * 1.15 + (rand() - 0.5) * 0.45, rad = 18 + rand() * 13;
      const pt = { x: pile.x + Math.cos(a + Math.PI) * rad, y: pile.y + Math.sin(a + Math.PI) * rad };
      if (Math.hypot(pt.x, pt.y) < 28) { const L = Math.hypot(pt.x, pt.y) || 1; pt.x = (pt.x / L) * 30; pt.y = (pt.y / L) * 30; }
      clearRocks(w, pt, 2.5);
      hulls.push(makeLooseHull(500 + i, { x: pt.x, y: pt.y, yaw: rand() * 6.28, armed: false }));
    }
    if (withTrophyStart) {
      const hDef = SHIPS[w.hero.cls] ?? SHIPS.Vanguard, pt = { x: Math.cos(baseAng) * 21, y: Math.sin(baseAng) * 21 };
      clearRocks(w, pt, 3.5);
      hulls.push(makeLooseHull(901, {
        x: pt.x, y: pt.y, yaw: headingOf(-pt.x, -pt.y), cls: w.hero.cls, gunName: opts.trophyGun ?? w.hero.gun.name,
        armed: true, isTrophy: true, mass: hDef.mass, inertia: hDef.inertia, radius: hDef.radius * 1.12,
      }));
    }
    opts.onInit?.(w, team, hulls);
  }

  function handlePlayerTrawl(w) {
    while (trawlReloads.length && trawlReloads[0] <= w.t) trawlReloads.shift();
    const req = pendingReq ?? w._shoalUi?.request;
    pendingReq = null;
    if (w._shoalUi?.request) w._shoalUi.request = null;
    if (req && w.hero.alive) {
      const active = w.tethers.find(r => r.a === w.hero && r.isTrawl);
      if (active) {
        if (allowRip && active.b.welds?.length) {
          w.tethers = w.tethers.filter(r => r !== active);
          ripBossPlate(w, active.b, hulls, req);
          if (fetchFix) getMind(active.b).hCd = 1.4;
          harmBy.set(w.hero.id, Math.max(harmBy.get(w.hero.id) ?? 0, 22));
          everAttacked = true;
        } else {
          trawlThrow(w, active, req);
        }
      } else if (trawlReloads.length < TRAWL.ammoMax && w.t >= nextCastT) {
        trawlReloads.push(Math.max(w.t, trawlReloads.at(-1) ?? 0) + TRAWL.reloadSec);
        nextCastT = w.t + TRAWL.castCd;
        const tgt = pickTrawlTarget(w, w.hero, req, hulls.filter(c => c.alive), req.pad);
        if (tgt) {
          trawlHook(w, w.hero, tgt);
          if (tgt.side === 1) { harmBy.set(w.hero.id, Math.max(harmBy.get(w.hero.id) ?? 0, 22)); everAttacked = true; }
        } else {
          lastMissT = w.t;
          w.events.push({ t: w.t, e: 'trawl_miss', x: req.x, y: req.y });
        }
      }
    }
    const wReq = pendingWear;
    pendingWear = null;
    if (wReq && w.hero.alive) {
      const h = w.hero;
      const activeWear = w.tethers.find(r => r.a === h && r.isWearWinch);
      if (h.welds?.length) {
        // Second press while wearing a hull jettisons it toward cursor (exact same shear physics)
        w.tethers = w.tethers.filter(r => !(r.a === h && r.isWearWinch));
        ripBossPlate(w, h, hulls, wReq);
      } else if (!activeWear && trawlReloads.length < TRAWL.ammoMax && w.t >= nextCastT) {
        trawlReloads.push(Math.max(w.t, trawlReloads.at(-1) ?? 0) + TRAWL.reloadSec);
        nextCastT = w.t + TRAWL.castCd;
        const loose = hulls.filter(c => c.alive);
        const tgt = pickTrawlTarget(w, h, wReq, loose, wReq.pad ?? 4.5);
        if (tgt && tgt.rank === 'salvage') {
          // Cut any Shoal tow rope if player steals it with wear-winch
          w.tethers = w.tethers.filter(r => !(r.b === tgt && r.a.side === 1));
          const r = tether(w, h, tgt, { len: Math.max(2.0, dist(h, tgt)), reel: 11.0, min: 1.4, stiffness: 8500, damping: 3000, maxForce: 18000, snap: 14, seconds: 6.5 });
          r.isTrawl = true; r.isWearWinch = true;
          tgt.winching = true; tgt.d.maxSpeed = 38;
        } else {
          lastMissT = w.t;
          w.events.push({ t: w.t, e: 'trawl_miss', x: wReq.x, y: wReq.y });
        }
      }
    }
  }

  function syncShipsAndHostility(w, team) {
    for (const s of team) knownTeamIds.add(s.id);
    for (const [id, v] of harmBy) {
      const nv = v * Math.exp(-DT / 16);
      if (nv < 0.05) harmBy.delete(id); else harmBy.set(id, nv);
    }
    if (w.hero.alive && w.hero.cmd.fire) lastHeroFireT = w.t;
    for (; seenEvents < w.events.length; seenEvents++) {
      const e = w.events[seenEvents];
      if (e.e !== 'hit' || e.by < 0 || !knownTeamIds.has(e.id) || knownTeamIds.has(e.by)) continue;
      if (hulls.some(c => c.id === e.by)) continue;
      const byShip = w.ships.find(q => q.id === e.by);
      if (byShip && (byShip.side === 2 || byShip.rank === 'salvage' || byShip.fixture)) continue;
      if (e.by === 0 && (w.t - lastHeroFireT) >= 2.2) continue;
      harmBy.set(e.by, (harmBy.get(e.by) ?? 0) + e.dmg);
    }
    packHarm = harmBy.get(w.hero?.id ?? -1) ?? 0;
    if (packHarm > 4) everAttacked = true;

    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (s.alive) knownAliveIds.add(s.id);
      else if (knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        if (!s.banked) hulls.push(makeLooseHull(200 + s.id, {
          x: s.x, y: s.y, vx: s.vx * 0.4, vy: s.vy * 0.4, yaw: s.yaw, cls: s.cls, gunName: s.gun.name,
          armed: true, mass: s.d.mass, inertia: s.d.inertia, radius: s.d.radius * 1.12,
        }));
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
    let hullIntr = 0;
    if (pile) for (const c of hulls) if (c.alive && c.sorted) hullIntr += 0.65 * Math.exp(-Math.max(0, dist(h, c) - 8.5) / 2.6);
    pileAlarm = clamp(pileAlarm * Math.exp(-DT / 2.8) + clamp(hullIntr, 0, 1) * DT * 3.5, 0, 1);

    let theft = 0;
    if (pile) {
      const hTow = w.tethers.find(r => r.a === h && hulls.includes(r.b));
      if (hTow) {
        const b = hTow.b, px = pile.x - b.x, py = pile.y - b.y, pL = Math.hypot(px, py) || 1;
        const dir = Math.max((b.vx * px + b.vy * py) / pL, (h.vx * px + h.vy * py) / pL);
        theftHold = dir < -2.2 ? clamp(theftHold + DT / 1.25, 0, 1) : Math.max(0, theftHold - DT * 1.5);
        theft = theftHold;
      } else theftHold = 0;
    }
    if (shoalWantsHeroHull && (h.welds?.length ?? 0) > 0) {
      theftHold = 1;
      theft = 1;
    }
    if (h.cmd.fire && team.some(s => dist(s, h) < 58)) {
      const hn = nose(h);
      for (const s of team) {
        const dx = s.x - h.x, dy = s.y - h.y, d = Math.hypot(dx, dy) || 1;
        if (d < 58 && (dx * hn.x + dy * hn.y) / d > 0.90) {
          harmBy.set(h.id, Math.max(harmBy.get(h.id) ?? 0, 20));
          packHarm = harmBy.get(h.id); everAttacked = true; break;
        }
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
      const shieldHolders = w.hero.alive && w.hero.welds?.length ? [...team, w.hero] : team;
      for (const s of shieldHolders) {
        if (!s.welds?.length || b.by === s) continue;
        if (b.by.side === s.side && w.friends !== 'game') continue;
        const tShip = segHitT(b.x, b.y, x2, y2, s.x, s.y, s.d.radius);
        let bestT = Infinity, hitW = null;
        for (const wld of s.welds) if (wld.enableShield) {
          const wp = weldWorldPos(s, wld), tw = segHitT(b.x, b.y, x2, y2, wp.x, wp.y, wld.r);
          if (tw < bestT) { bestT = tw; hitW = wld; }
        }
        if (hitW && bestT <= 1 && bestT <= tShip) {
          hitW.flash = 0.16;
          if (s === w.hero) heroShieldBlocks++; else shieldBlocks++;
          blocked = true;
          w.events.push({ t: w.t, e: 'weld_block', id: s.id, slot: hitW.slotName, friendly: b.by.side === s.side }); break;
        }
      }
      if (!blocked) for (const c of liveH) if (segHitT(b.x, b.y, x2, y2, c.x, c.y, c.d.radius + 0.35) <= 1) {
        c.hitFlash = 0.14; corpseBlocks++; blocked = true; break;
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
      const hauler = towedBy.get(c.id), ox = c.x, oy = c.y;
      const heroWinch = w.tethers.find(r => r.a === w.hero && r.isWearWinch && r.b === c);
      if (!hauler && !heroWinch) { c.winching = false; c.d.maxSpeed = 32; }
      c.vx = c.vx * drag + c.pullX * DT; c.vy = c.vy * drag + c.pullY * DT;
      const sp = Math.hypot(c.vx, c.vy);
      if (sp > c.d.maxSpeed) { c.vx *= c.d.maxSpeed / sp; c.vy *= c.d.maxSpeed / sp; }
      c.x += c.vx * DT; c.y += c.vy * DT;

      for (const sh of w.ships) {
        if (!sh.alive || sh.side === 2 || (c.winching && (hauler === sh || (heroWinch && sh === w.hero)))) continue;
        const dx = c.x - sh.x, dy = c.y - sh.y, L = Math.hypot(dx, dy) || 1e-6, pen = sh.d.radius + c.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L, M = sh.d.mass + c.d.mass, vn = (c.vx - sh.vx) * nx + (c.vy - sh.vy) * ny;
        sh.x -= nx * pen * c.d.mass / M; sh.y -= ny * pen * c.d.mass / M;
        c.x += nx * pen * sh.d.mass / M; c.y += ny * pen * sh.d.mass / M;
        if (vn < 0) {
          const J = -1.3 * vn * sh.d.mass * c.d.mass / M;
          sh.vx -= (J / sh.d.mass) * nx; sh.vy -= (J / sh.d.mass) * ny;
          c.vx += (J / c.d.mass) * nx; c.vy += (J / c.d.mass) * ny;
          if (sh === w.hero) c.lastHeroPushT = w.t;
          if (w.bump === 'game' && w.wrecks === 'rock') hurt(w, sh, knock(w, sh, J / sh.d.mass), c);
        }
      }
      for (const rock of rocksNear(w, c, c.d.radius)) {
        const dx = c.x - rock.x, dy = c.y - rock.y, L = Math.hypot(dx, dy) || 1e-6, pen = rock.r + c.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L, vn = c.vx * nx + c.vy * ny;
        c.x += nx * pen; c.y += ny * pen;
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
      if (heroWinch && w.hero.alive && (w.hero.welds?.length ?? 0) < 1) {
        const slotPos = weldWorldPos(w.hero, WELD_SLOTS[0]);
        const snapDist = Math.hypot(c.x - slotPos.x, c.y - slotPos.y);
        if (snapDist < 6.5 && snapDist > 1e-4) {
          const fx = clamp(2200 * (slotPos.x - c.x) - 560 * (c.vx - w.hero.vx), -11000, 11000);
          const fy = clamp(2200 * (slotPos.y - c.y) - 560 * (c.vy - w.hero.vy), -11000, 11000);
          c.vx += (fx / c.d.mass) * DT; c.vy += (fy / c.d.mass) * DT;
          w.hero.vx -= (fx / w.hero.d.mass) * DT; w.hero.vy -= (fy / w.hero.d.mass) * DT;
        }
        if (snapDist <= 1.65) {
          c.alive = false; c.welded = true; c.winching = false; heroWeldsDone++;
          w.tethers = w.tethers.filter(t => t.b !== c);
          attachPhysicalWeld(w, w.hero, c, { enableShield: true, enableGun: wearGun && !!c.armed });
          const wld = w.hero.welds[w.hero.welds.length - 1];
          if (wld) wld.value = c.value;
          w.events.push({ t: w.t, e: 'hero_wear_weld', id: c.id, armed: !!c.armed });
        }
      }
      if (hauler && c.armed) {
        c.towedDist += Math.hypot(c.x - ox, c.y - oy);
        if (c.towedDist >= (w.hero.alive ? TOW_DIST : 4.0) && (!w.hero.alive || dist(c, w.hero) >= CLEAR_R)) {
          if ((hauler.welds?.length ?? 0) >= WELD_SLOTS.length) {
            if (pile && dist(c, pile) <= pile.r) {
              c.alive = false; bankedHulls++;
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

      if (w.hero.alive && w.hero.welds?.length) {
        for (const wld of w.hero.welds) tickBoltedGun(w, w.hero, wld, null);
        // Check Shoal counter-rip tethers pulling the hull off the hero's nose!
        for (let i = w.tethers.length - 1; i >= 0; i--) {
          const r = w.tethers[i];
          if (!r.pullingHeroHull) continue;
          if (!r.a.alive || !w.hero.welds?.length) { w.tethers.splice(i, 1); continue; }
          if (r.pull > 5500) r.ripCharge = (r.ripCharge ?? 0) + DT;
          if ((r.ripCharge ?? 0) >= 0.85) {
            const sh = r.a;
            w.tethers.splice(i, 1);
            if (ripBossPlate(w, w.hero, hulls, sh)) {
              shoalHeroRips++;
              const freed = hulls[hulls.length - 1];
              if (freed) {
                const nt = tether(w, sh, freed, { len: Math.max(6.5, dist(sh, freed)), reel: 1.0, min: 5.5, snap: 14, seconds: 35 });
                getMind(sh).hCd = 2.0;
                w.events.push({ t: w.t, e: 'shoal_rip_hero_hull', by: sh.id, hullId: freed.id });
              }
            }
          }
        }
      }
    const sortedNow = hulls.filter(c => !c.armed && c.sorted).length;
    const homeSafeExit = !homeSafe || !w.hero.alive || lastHostility <= 0.28 || dist(w.hero, pile) > rHome;
    if (pile && bankScale > 0 && homeSafeExit) {
      for (const s of team) {
        const nw = s.welds?.length ?? 0;
        const canLeaveEmpty = nw === 0 && sortedNow >= 2 && everAttacked && (!w.hero.alive || dist(s, w.hero) >= 40);
        const isTowing = w.tethers.some(r => r.a === s && r.b.rank === 'salvage');
        if (s.alive && (nw > 0 || canLeaveEmpty) && !isTowing && dist(s, pile) <= pile.r) {
          const endPt = minds.get(s.id)?.path?.at(-1);
          if (endPt && Math.hypot(endPt.x - pile.x, endPt.y - pile.y) <= pile.r + 1.5) {
            const carryingTrophy = (s.welds ?? []).some(x => x.isTrophy);
            s.banked = true; s.alive = false; bankedHulls += nw; bankedShips++;
            if (carryingTrophy) playerCorpseBanked = true;
            departures.push({ t0: w.t, x: s.x, y: s.y, yaw: s.yaw, nw, trophy: carryingTrophy });
            w.tethers = w.tethers.filter(r => r.a !== s && r.b !== s);
            w.events.push({ t: w.t, e: 'bank_haul', id: s.id, hulls: nw, trophy: carryingTrophy, x: s.x, y: s.y });
          }
        }
      }
    }
  }

  function makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, wrecks, mates, myTowHull, gunAllowed) {
    const nWelds = s.welds?.length ?? 0, myMass = s.d.mass / MASS_UNIT;
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    const vuln = Math.min(3.5, 1 / ((0.22 + 0.78 * hpFrac) ** 2));
    const slotsOpen = nWelds < WELD_SLOTS.length, heroAlive = w.hero.alive, host = heroAlive ? lastHostility : 0;
    const frontShieldCover = (gunAllowed && nWelds > 0) ? clamp(0.45 + 0.22 * (nWelds - 1), 0, 0.88) : 0;
    const gunMult = 1 + 0.65 * nWelds;
    const effRange = Math.max(s.gun.range, ...(s.welds ?? []).map(x => x.enableGun ? x.gun.range : 0));
    const optR = Math.min(34, effRange * 0.56);
    const heroRange = heroAlive ? (w.hero.gun?.range ?? 58) : 0;
    const gun2 = (heroAlive && w.hero.gun) ? (w.hero.gun.dmg * 2.0 / Math.max(0.05, w.hero.gun.rate)) : 0;
    const myHp = Math.max(1, s.hull + s.shield);
    const noseFlip = liveMode === 'wrong' ? Math.PI : 0;
    const mateTowByHull = new Map();
    for (const r of w.tethers) if (r.b.rank === 'salvage' && r.b.alive && r.a !== s && r.a.alive && r.a.side === 1) mateTowByHull.set(r.b.id, r.a);
    const wreckObs = wrecks.map(c => {
      const mh = mateTowByHull.get(c.id);
      return { x: c.x, y: c.y, r: c.d.radius, src: c, mh, mPath: mh ? minds.get(mh.id)?.path : null };
    });
    const obs = [...rocks, ...wreckObs];

    const heroHasShield = shoalWantsHeroHull && heroAlive && (w.hero.welds?.length ?? 0) > 0;
    const heroCarriedVal = heroHasShield ? w.hero.welds.reduce((a, x) => a + (x.value ?? 1.0), 0) : 0;
    const fireAt = (px, py, ex, ey, range, spreadOk, mult = 1) => {
      const r = Math.hypot(px - ex, py - ey) || 1e-6;
      if (r > range * 1.02) return 0;
      let baseF = Math.exp(-0.5 * ((r - Math.min(34, range * 0.56)) / Math.max(10, range * 0.35)) ** 2) * mult * spreadOk;
      if (heroHasShield) {
        // Hero's prow plate covers front ~72 deg arc (cos > 0.78); shots into hero's nose are blocked, flanking pays full!
        const hfx = -Math.sin(p.yaw), hfy = Math.cos(p.yaw);
        const cosFront = ((px - ex) * hfx + (py - ey) * hfy) / r;
        const blk = clamp((cosFront - 0.62) / 0.24, 0, 1);
        baseF *= (1 - 0.85 * blk);
      }
      return baseF;
    };

    return (q, k, t) => {
      for (const wr of wreckObs) {
        if (wr.mPath) {
          const gp = wr.mPath[Math.min(k, wr.mPath.length - 1)];
          wr.x = wr.src.x + (gp.x - wr.mh.x) * 0.78;
          wr.y = wr.src.y + (gp.y - wr.mh.y) * 0.78;
        } else {
          wr.x = wr.src.x + wr.src.vx * t * 0.8;
          wr.y = wr.src.y + wr.src.vy * t * 0.8;
        }
      }
      const ex = heroAlive ? p.x + p.vx * t : (pile?.x ?? 0), ey = heroAlive ? p.y + p.vy * t : (pile?.y ?? 0);
      const rx = q.x - ex, ry = q.y - ey, rH = heroAlive ? (Math.hypot(rx, ry) || 1e-6) : 999, angH = Math.atan2(ry, rx);

      let crowd = 0, mateFireSum = 0;
      for (const om of mates) {
        const gp = om.path[Math.min(k, om.path.length - 1)], da = wrap(angH - Math.atan2(gp.y - ey, gp.x - ex)) / 0.78;
        crowd += Math.exp(-0.5 * da * da);
        if (!om.noseFree && !om.towing && heroAlive) mateFireSum += fireAt(gp.x, gp.y, ex, ey, om.range, 1, om.gunMult);
      }
      const spreadOk = 1 / (1 + 0.55 * crowd);
      const reachP = (myTowHull || !heroAlive) ? 0 : 0.55 * Math.exp(-0.46 * Math.max(0, rH - optR) * Math.sqrt(myMass) / 26) * spreadOk;
      const activeFire = (myTowHull || !gunAllowed || !heroAlive) ? 0 : 0.65 * fireAt(q.x, q.y, ex, ey, effRange, spreadOk, gunMult);
      const myFire = reachP + activeFire;

      let eLoose = 0, eMyLoose = 0, eMateLoose = 0, bestLooseP = 0, bestAnyP = 0;
      for (const c of activeHulls) {
        const towedByMe = myTowHull === c, mateHauler = mateTowByHull.get(c.id) ?? null;
        const canTake = !(heroAlive && w.tethers.some(r => r.a === w.hero && r.b === c)) && (!c.armed || slotsOpen);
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
          const isArmedFetch = fetchFix && c.armed && slotsOpen;
          const tauFree = isArmedFetch ? 28 : (16 + 1.25 * cSp);
          const tauMe = gunAllowed ? 14 : tauFree;
          const beta = isArmedFetch ? 3.4 : (3.2 / (1 + cSp / 6.0));
          const leadT = isArmedFetch ? 0.90 : 0.45;
          const tx = cx + c.vx * leadT, ty = cy + c.vy * leadT;
          let rate = canTake ? Math.exp(-Math.hypot(q.x - tx, q.y - ty) / tauMe) : 0;
          for (const om of mates) if (!om.towing && (!c.armed || om.slotsOpen)) {
            const gp = om.path[Math.min(k, om.path.length - 1)];
            rate += Math.exp(-Math.hypot(gp.x - tx, gp.y - ty) / (om.noseFree ? tauFree : 14));
          }
          pCatch = 1 - Math.exp(-beta * rate);
        }
        let dHaul = 0;
        if (!c.armed && pile) {
          const exC = cx + ((!towedByMe && !mateHauler) ? c.vx : 0), eyC = cy + ((!towedByMe && !mateHauler) ? c.vy : 0);
          dHaul = Math.max(0, Math.hypot(exC - pile.x, eyC - pile.y) - (pile.r - 1.5));
        } else {
          const remPull = Math.max(0, (heroAlive ? TOW_DIST : 4.0) - estTowed), remClear = heroAlive ? Math.max(0, CLEAR_R - dHeroC) : 0;
          dHaul = Math.max(remPull, remClear) + 0.35 * Math.min(remPull, remClear);
        }
        let interpose = 1.0, escort = 0;
        if (!towedByMe && heroAlive) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          interpose = 1.0 + 0.75 * Math.exp(-Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj)) / 14);
          escort = 0.85 * Math.exp(-Math.hypot(q.x - (ex + 0.65 * hx), q.y - (ey + 0.65 * hy)) / 14);
        }
        const lambdaC = clamp(packHarm / 18, 0, 1) * THREAT_LAMBDA * Math.exp(-dHeroC / 28) / (1 + 1.65 * (mateFireSum + activeFire * interpose + escort));
        const dScale = (fetchFix && c.armed) ? 26 : 16;
        const pDeliver = pCatch / (1 + (BASE_DECAY + lambdaC) * (dHaul / dScale));
        const hullE = c.value * HULL_VAL_SCALE * pDeliver;
        eLoose += hullE;
        if (mateHauler) eMateLoose += hullE; else eMyLoose += hullE;
        if (!mateHauler) { bestAnyP = Math.max(bestAnyP, pDeliver); if (c.armed && slotsOpen) bestLooseP = Math.max(bestLooseP, pDeliver); }
      }

      const dHeroPile = (heroAlive && pile) ? Math.hypot(ex - pile.x, ey - pile.y) : 999;
      const useHomeSafe = homeSafe && bankScale > 0;
      const pHomeSafe = (useHomeSafe && heroAlive && pile) ? 1 / (1 + host * Math.exp((rHome - dHeroPile) / 7)) : 1;
      const carriedVal = nWelds ? s.welds.reduce((a, x) => a + (x.value ?? 1.0), 0) : 0;
      const pKillHero = heroAlive ? (1 - Math.exp(-0.58 * (mateFireSum + myFire))) : 0;
      const eHero = host * (2.4 + (useHomeSafe ? carriedVal * (1 - pHomeSafe) : 0) + (heroHasShield ? heroCarriedVal * 1.4 : 0)) * Math.exp(-Math.max(0, dHeroPile - 45) / 120) * pKillHero;
      // If hero is wearing one of Shoal's hulls, an open-slot Shoal wants to close in and yank it off their nose (or pull away once tethered!)
      let eHeroHull = 0;
      if (heroHasShield && !myTowHull) {
        const pullingHero = w.tethers.some(r => r.a === s && r.pullingHeroHull);
        if (pullingHero) {
          // Pull AWAY from hero to shear the bolted hull off their nose!
          eHeroHull = heroCarriedVal * HULL_VAL_SCALE * clamp((rH - 4.5) / 9, 0, 1.15);
        } else if (slotsOpen && !w.tethers.some(r => r.pullingHeroHull)) {
          // Close to < 9.5 u (ideally from hero's side/flank!) to hook the bolted hull off their nose
          const hfx = -Math.sin(p.yaw), hfy = Math.cos(p.yaw);
          const flankBonus = 1 - 0.35 * clamp(((q.x - ex) * hfx + (q.y - ey) * hfy) / rH, 0, 1);
          eHeroHull = heroCarriedVal * HULL_VAL_SCALE * 0.72 * Math.exp(-Math.max(0, rH - 6.5) / 18) * flankBonus;
        }
      }
      const noseOff = heroAlive ? Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48 : 3, inNose = heroAlive ? Math.exp(-0.5 * noseOff * noseOff) : 0;
      const lambdaSelf = host * THREAT_LAMBDA * (0.12 + 0.88 * inNose) * Math.exp(-rH / 16) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
      const eSelf = Math.min(1.6, myMass) * Math.exp(-lambdaSelf * 0.9);

      let eBank = 0;
      if (pile && bankScale > 0 && !myTowHull) {
        const effHp = homeSafe ? clamp(hpFrac / (1 - 0.65 * frontShieldCover), 0, 1) : hpFrac;
        const fieldOp = homeSafe
          ? clamp(host * (pKillHero * 1.35 + 0.48 * Math.min(1.5, mateFireSum + myFire)), 0, 1)
          : host * pKillHero * 1.35;
        const pMore = (slotsOpen && heroAlive) ? clamp(effHp * Math.max(bestLooseP, fieldOp), 0, 1) : 0;
        let bankAdv = 0;
        if (nWelds > 0) bankAdv = Math.max(0, carriedVal - (slotsOpen ? (carriedVal + 1.0) * pMore : 0));
        else if (sortedNow >= 2 && everAttacked) {
          const pMoreAny = heroAlive ? clamp(hpFrac * Math.max(bestAnyP, host * pKillHero * 1.35), 0, 1) : 0;
          const outOfRange = Math.exp(-Math.max(0, Math.max(42, effRange * 1.30) - rH) / 4.5);
          bankAdv = Math.max(0, (1.0 + sortedNow / Math.max(1, activeTeam.length)) * (1 - 1.75 * pMoreAny) * outOfRange);
        }
        if (bankAdv > 0) {
          const dPile = Math.hypot(q.x - pile.x, q.y - pile.y);
          const progPile = 0.55 * Math.exp(-dPile / 22) + 0.45 / (1 + dPile / 90);
          const lambdaHome = host * THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
          eBank = bankScale * bankAdv * HULL_VAL_SCALE * progPile * pHomeSafe * Math.exp(-lambdaHome * 1.2);
        }
      }

      const eIdle = (pile && !activeHulls.length) ? (1 - host) * 0.65 * Math.exp(-Math.max(0, Math.hypot(q.x - pile.x, q.y - pile.y) - 14) / 22) : 0;
      let H = eLoose + eHero + eHeroHull + eSelf + eBank + eIdle;
      if (liveMode) {
        let clear = 1;
        const threatW = liveMode === 'shot' ? clamp(packHarm / 18, 0, 1) : host;
        if (heroAlive && threatW > 0 && rH < heroRange) {
          const L = rH * rH;
          for (const o of rocks) {
            const a = clamp(((o.x - ex) * rx + (o.y - ey) * ry) / L, 0, 1);
            if ((ex + rx * a - o.x) ** 2 + (ey + ry * a - o.y) ** 2 < o.r * o.r) { clear = 0; break; }
          }
        }
        const o = wrap(headingOf(rx, ry) - p.yaw + noseFlip) / 0.5;
        const pLive = (heroAlive && threatW > 0 && rH < heroRange)
          ? Math.exp(-threatW * clear * Math.exp(-0.5 * o * o) / (1 + (rH / 30) ** 2) * (1 - frontShieldCover) * gun2 / myHp)
          : 1;
        const rawBank = (pile && bankScale > 0 && !myTowHull && eBank > 0) ? (eBank / Math.max(1e-6, Math.exp(-host * THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum) * 1.2))) : 0;
        const selfVal = Math.min(1.6, myMass);
        if (liveMode === 'marg' || liveMode === 'marg_wrong') {
          const oM = wrap(headingOf(rx, ry) - p.yaw + (liveMode === 'marg_wrong' ? Math.PI : 0)) / 0.5;
          const pM = (heroAlive && host > 0 && rH < heroRange) ? Math.exp(-host * clear * Math.exp(-0.5 * oM * oM) / (1 + (rH / 30) ** 2) * (1 - frontShieldCover) * gun2 / myHp) : 1;
          H = pM * (eMyLoose + eHero + selfVal + rawBank) + eMateLoose + eIdle;
        } else {
          H = pLive * (eLoose + eHero + selfVal + rawBank) + eIdle;
        }
      }
      let heroAvoid = 0;
      if (heroAlive && s.seesFoe) {
        const gH = rH - (s.d.radius + w.hero.d.radius);
        if (host < 0.28) heroAvoid = gH < 2.4 ? 250 : (gH < 9.0 ? 55 * ((9.0 - gH) / 6.6) ** 2 : 0);
        else heroAvoid = gH < 1.4 ? 180 : (gH < 3.5 ? 4.5 * (3.5 - gH) / 2.1 : 0);
      }
      return -6.0 * H + safety(q, k, s, obs, mates) + heroAvoid;
    };
  }

  return {
    name: 'shoal:' + arg,
    harm: id => harmBy.get(id) ?? 0,
    press: cur => { pendingReq = cur; },
    wear: cur => { pendingWear = cur; },
    stats: () => ({
      weldsCompleted, sortedDerelicts: hulls.filter(c => !c.armed && c.sorted).length, sortEvents: sortedDerelicts,
      bankedHulls, bankedShips, shieldBlocks, heroShieldBlocks, corpseBlocks, shotsFiredAtHero,
      heroWeldsDone, shoalHeroHooks, shoalHeroRips,
      hostility: +lastHostility.toFixed(3), packHarm: +packHarm.toFixed(1),
      playerCorpseSpawned, playerCorpseRoped, playerCorpseWelded, playerCorpseBanked, playerCorpseCarrierId,
      pile, homeDock: pile, hulls, cousins: hulls, weldLog, departures,
    }),

    act(w, team) {
      initWorldState(w, team); handlePlayerTrawl(w); syncShipsAndHostility(w, team);
      resolvePhysicalShields(w, team); tickHullsAndWelds(w, team);
      const activeHulls = wantHulls ? hulls.filter(c => c.alive && (c.armed || !c.sorted)) : [];
        if (w.hero.alive && w.hero.welds?.length) {
        for (const wld of w.hero.welds) tickBoltedGun(w, w.hero, wld, null);
        // Check Shoal counter-rip tethers pulling the hull off the hero's nose!
        for (let i = w.tethers.length - 1; i >= 0; i--) {
          const r = w.tethers[i];
          if (!r.pullingHeroHull) continue;
          if (!r.a.alive || !w.hero.welds?.length) { w.tethers.splice(i, 1); continue; }
          if (r.pull > 5500) r.ripCharge = (r.ripCharge ?? 0) + DT;
          if ((r.ripCharge ?? 0) >= 0.85) {
            const sh = r.a;
            w.tethers.splice(i, 1);
            if (ripBossPlate(w, w.hero, hulls, sh)) {
              shoalHeroRips++;
              const freed = hulls[hulls.length - 1];
              if (freed) {
                const nt = tether(w, sh, freed, { len: Math.max(6.5, dist(sh, freed)), reel: 1.0, min: 5.5, snap: 14, seconds: 35 });
                getMind(sh).hCd = 2.0;
                w.events.push({ t: w.t, e: 'shoal_rip_hero_hull', by: sh.id, hullId: freed.id });
              }
            }
          }
        }
      }
    const sortedNow = hulls.filter(c => !c.armed && c.sorted).length;
      const activeTeam = team.filter(s => s.alive), heroAlive = w.hero.alive;
      if (!activeTeam.length && bankedShips > 0 && heroAlive && !w.verdict) w.verdict = 'They left with their salvage';

      for (const s of activeTeam) {
        const m = getMind(s), p = perceive(w, s), slotsOpen = (s.welds?.length ?? 0) < WELD_SLOTS.length;
        m.hCd = Math.max(0, m.hCd - DT);
        let myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage') ?? null;

        if (!myTow && m.hCd <= 0) {
          const latchR = fetchFix ? 18.0 : 9.5;
          const freeHull = activeHulls
            .filter(c => (!c.armed || slotsOpen) && dist(s, c) < (c.armed ? latchR : 9.5) && (!fetchFix || clearLine(w, s, c)) && !w.tethers.some(r => r.b === c && r.a.side === 1))
            .sort((a, b) => b.value - a.value || dist(s, a) - dist(s, b))[0];
          if (freeHull) {
            const initLen = fetchFix ? Math.max(7.5, dist(s, freeHull)) : 6.5;
            myTow = tether(w, s, freeHull, {
              len: initLen,
              reel: fetchFix ? 4.5 : 0.4,
              min: fetchFix ? 6.0 : 5,
              stiffness: fetchFix ? 6500 : 5000,
              snap: fetchFix ? 18.0 : 13.5,
              seconds: 35,
            });
            if (freeHull.isTrophy && !heroAlive) playerCorpseRoped = true;
            m.hCd = 2.0;
          } else if (shoalWantsHeroHull && heroAlive && (w.hero.welds?.length ?? 0) > 0 && slotsOpen && dist(s, w.hero) < 9.5 && !w.tethers.some(r => r.pullingHeroHull)) {
            const r = tether(w, s, w.hero, { len: Math.max(5.5, dist(s, w.hero)), reel: 0.4, min: 5, snap: 13.5, seconds: 6.5 });
            r.pullingHeroHull = true; r.ripCharge = 0;
            shoalHeroHooks++;
            m.hCd = 2.5;
          }
        }

        const dSP = Math.hypot(p.x - s.x, p.y - s.y);
        const stareW = heroAlive ? clamp((72 - dSP) / 14, 0, 1) * clamp(1 - Math.max(0, (p.age ?? 0) - 0.50) / 1.2, 0, 1) : 0;
        const chasingArmed = fetchFix && activeHulls.some(c => c.armed);
        const freeStare = chasingArmed ? 0 : stareW * clamp(1 - (lastHostility - 0.30) / 0.20, 0, 1);

        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40);
          const wrecks = [
            ...hulls.filter(c => c.alive && !(c.winching && myTow?.b === c) && dist(s, c) < 40),
            ...w.ships.filter(o => o.alive && o.side === 2 && dist(s, o) < 40),
          ];
          const mates = activeTeam.filter(o => o !== s).map(o => {
            const om = minds.get(o.id);
            return om?.path ? {
              path: om.path, noseFree: om.noseFree, towing: w.tethers.some(r => r.a === o && r.b.rank === 'salvage'),
              slotsOpen: (o.welds?.length ?? 0) < WELD_SLOTS.length,
              range: Math.max(o.gun.range, ...(o.welds ?? []).map(x => x.enableGun ? x.gun.range : 0)),
              gunMult: 1 + 0.65 * (o.welds?.length ?? 0),
            } : null;
          }).filter(Boolean);

          const costHero = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, wrecks, mates, myTow?.b ?? null, true);
          const costFree = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, wrecks, mates, myTow?.b ?? null, false);
          const faceHero = (q, t) => heroAlive ? headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y) : headingOf((pile?.x ?? 0) - q.x, (pile?.y ?? 0) - q.y);
          const eps = 3.0, qBase = { x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw };
          const gx = -(costFree({ ...qBase, x: s.x + eps }, 0, 0.3) - costFree({ ...qBase, x: s.x - eps }, 0, 0.3)) / (2 * eps);
          const gy = -(costFree({ ...qBase, y: s.y + eps }, 0, 0.3) - costFree({ ...qBase, y: s.y - eps }, 0, 0.3)) / (2 * eps);
          const gL = Math.hypot(gx, gy);
          const sprintTarget = gL > 1e-4 ? { x: s.x + (gx / gL) * 40, y: s.y + (gy / gL) * 40 } : (pile ?? { x: p.x, y: p.y });
          const faceFree = (q, t) => {
            const fw = headingOf(sprintTarget.x - q.x, sprintTarget.y - q.y);
            return freeStare <= 0.05 ? fw : wrap(fw + freeStare * wrap(headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y) - fw));
          };

          const solHero = m.planHero.solve(w, s, costHero, faceHero), solFree = m.planFree.solve(w, s, costFree, faceFree);
          let dropWins = false;
          if (myTow && !myTow.b.winching) {
            const costNoTow = makeCost(w, s, activeTeam, activeHulls, sortedNow, p, rocks, wrecks, mates, null, heroAlive);
            const solNoTow = m.planHero.solve(w, s, costNoTow, heroAlive ? faceHero : faceFree);
            if (solNoTow.cost + 0.7 < Math.min(solHero.cost, solFree.cost)) {
              if ((m.dropTimer += 0.12) >= 0.36) {
                w.tethers = w.tethers.filter(r => r !== myTow); myTow = null;
                m.out = solNoTow; m.path = solNoTow.path; m.noseFree = !heroAlive; m.dropTimer = 0; dropWins = true;
              }
            } else m.dropTimer = Math.max(0, m.dropTimer - 0.06);
          }
          if (!dropWins) {
            const pickFree = solFree.cost + (!heroAlive ? -2.0 : (m.noseFree ? -0.15 : 0.15)) < solHero.cost;
            m.out = pickFree ? solFree : solHero; m.path = m.out.path; m.noseFree = pickFree; m.freeAimPoint = sprintTarget;
          }
        }

        if (myTow?.b.winching) {
          const c = myTow.b, nextSlot = WELD_SLOTS[s.welds?.length ?? 0], fn = nose(s), rxN = Math.cos(s.yaw), ryN = Math.sin(s.yaw);
          const dvx = c.vx - s.vx, dvy = c.vy - s.vy;
          s.cmd.thrust = clamp((dvx * fn.x + dvy * fn.y) * 0.12, -0.6, 0.6);
          s.cmd.strafe = clamp((dvx * rxN + dvy * ryN) * 0.12, -0.6, 0.6);
          s.cmd.yaw = aimYaw(s, wrap(headingOf(c.x - s.x, c.y - s.y) - (nextSlot ? headingOf(nextSlot.lx, nextSlot.ly) : 0)));
          s.cmd.fire = false; s._noseFree = true; continue;
        }

        s._noseFree = m.noseFree; s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        const workPt = m.freeAimPoint ?? pile ?? { x: s.x, y: s.y }, wx = workPt.x - s.x, wy = workPt.y - s.y, wL = Math.hypot(wx, wy) || 1;
        s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;

        if (!heroAlive) { s.cmd.yaw = aimYaw(s, headingOf(wx, wy)); s.cmd.fire = false; }
        else {
          const g = s.gun, L = lead(s, p, g.speed), hx = L.x - s.x, hy = L.y - s.y, hL = Math.hypot(hx, hy) || 1;
          const wAim = m.noseFree ? freeStare : Math.max(stareW, clamp(lastHostility * 1.35, 0, 1) ** 2);
          const ax = (1 - wAim) * (wx / wL) + wAim * (hx / hL), ay = (1 - wAim) * (wy / wL) + wAim * (hy / hL);
          s.cmd.yaw = aimYaw(s, Math.hypot(ax, ay) > 1e-4 ? headingOf(ax, ay) : headingOf(hx, hy));

          const D = Math.hypot(p.x - s.x, p.y - s.y), headH = headingOf(hx, hy);
          let ok = lastHostility > 0.28 && !m.noseFree && !myTow && s.seesFoe && D < g.range * 0.95 &&
            Math.abs(wrap(headH - s.yaw)) < Math.max(3.5 * RAD, Math.atan(1.6 / Math.max(1, D))) && clearLine(w, s, p);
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
        if (s.welds?.length && heroAlive && !s._noseFree && lastHostility > 0.28) for (const wld of s.welds) tickBoltedGun(w, s, wld, p);
        if (w.shots.length > shotsBefore) shotsFiredAtHero += w.shots.length - shotsBefore;
      }
      applyTrawlDrag(w);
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
      for (const d of departures) {
        const age = w.t - d.t0; if (age < 0 || age > 2.0) continue;
        ctx.strokeStyle = `rgba(255,210,127,${((1 - age / 2) * 0.85).toFixed(2)})`; ctx.lineWidth = 2.5 * (1 - age / 2);
        ctx.beginPath(); ctx.arc(X(d.x), Y(d.y), (1.5 + age * 5.5) * scale, 0, Math.PI * 2); ctx.stroke();
      }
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
        if (!pTow && ready > 0 && w._shoalUi?.cursor) {
          const hov = pickTrawlTarget(w, h, w._shoalUi.cursor, hulls.filter(c => c.alive));
          if (hov) {
            ctx.strokeStyle = (allowRip && hov.welds?.length) ? '#ffd27f' : '#7fd4ff'; ctx.lineWidth = 1.8;
            ctx.beginPath(); ctx.arc(X(hov.x), Y(hov.y), ((hov.d?.radius ?? 1.2) + 1.4) * scale, 0, Math.PI * 2); ctx.stroke();
          }
        }
        if (w.t - lastMissT < 0.8) {
          ctx.fillStyle = '#ff9d6b'; ctx.font = '11px system-ui'; ctx.textAlign = 'center';
          ctx.fillText('missed', X(h.x), Y(h.y) + 24); ctx.textAlign = 'left';
        }
      }
      for (const c of hulls) {
        if (!c.alive) continue;
        ctx.save(); ctx.translate(X(c.x), Y(c.y)); ctx.rotate(-c.yaw);
        drawPoly(ctx, c.isTrophy ? HERO_HULL : VAL_HULL, c.d.radius * 0.82 * scale,
          c.hitFlash > 0 ? '#fff' : (c.isTrophy ? '#58d5ff' : (c.armed ? '#8e78b8' : (c.sorted ? '#6b604e' : '#7b8798'))),
          c.isTrophy ? '#fff' : (c.sorted ? '#ffb454' : '#181c28'), c.isTrophy ? 2 : 1.4);
        ctx.restore();
      }
      for (const sh of w.ships) if (sh.alive && sh.welds?.length) for (const wld of sh.welds) {
        const wp = weldWorldPos(sh, wld);
        ctx.strokeStyle = '#ffb454'; ctx.lineWidth = Math.max(2, 0.35 * scale);
        ctx.beginPath(); ctx.moveTo(X(sh.x), Y(sh.y)); ctx.lineTo(X(wp.x), Y(wp.y)); ctx.stroke();
        ctx.save(); ctx.translate(X(wp.x), Y(wp.y)); ctx.rotate(-sh.yaw);
        drawPoly(ctx, wld.isTrophy ? HERO_HULL : VAL_HULL, wld.r * (wld.isTrophy ? 0.9 : 0.78) * scale,
          wld.flash > 0 ? '#fff' : (wld.isTrophy ? '#58d5ff' : '#7c6a9c'),
          wld.flash > 0 ? '#fff' : '#ffb454', wld.flash > 0 ? 2.6 : 1.6);
        ctx.restore();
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
