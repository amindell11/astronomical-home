// Shoal — One Want, A Whole Life ("They want hulls.")
// Built from a single continuous expected-hulls potential H(q) — no roles, no phases, no mode switches:
//   - Before you arrive: roping derelict wrecks into their salvage pile near a rock.
//   - You arrive quietly: they keep sorting hulls and leave you alone unless you crowd their pile,
//     steal a wreck, or shoot them. Noses swing smoothly onto an intruder as hull-risk climbs.
//     Helping bring a wreck to their pile builds hull-flux goodwill; firing or stealing wipes it instantly.
//   - You kill one: that dead ship is a hull — survivors rope it, winch it into physical contact
//     (~1.2 u), and bolt it onto prow / shoulders (projectile shield + original gun + real mass &
//     parallel-axis inertia; zero stat upgrades).
//   - Greed falls out of capacity fill (carriedVal / 3)^2 & hull wear in the exact same hull units:
//     healthy 1- or 2-hull ships stay greedy for more when loose hulls remain (letting 3-hull bosses
//     assemble organically in endless fights), while a full 3-hull boss, wounded carrier, or abandoned
//     2-hull carrier hauls its stack back to the pile and exits once its own planner chooses to stay there.
//   - They kill you: your cyan ship is the highest-value hull on the field (because of your gun).
//     In the ten seconds after you die, survivors swarm your wreck, bolt your cyan hull onto their
//     prow, and haul it back to their pile.
import {
  DT, SHIPS, GUNS, makePlanner, safety, perceive, gunner, tether, rocksNear,
  dist, headingOf, aimYaw, clamp, nose, wrap, clearLine, lead, rng
} from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos, tickBoltedGun, WELD_SLOTS, TOW_DIST, CLEAR_R } from '../../neon/brains/scrap_weld.mjs';

export const variants = [
  {
    arg: 'shoal',
    label: 'Shoal · Scavengers',
    note: 'They want hulls. Pass quietly or shove a wreck into their pile to avoid a fight; feed them a wreck to slip away; or fight before a survivor bolts three dead mates into a shield boss.',
    ships: 'shoal',
  },
  {
    arg: 'shoal_trophy',
    label: 'Shoal · Scavengers (Your Last Wreck)',
    note: 'Same pack, with your cyan ship from your last death drifting nearby. Back off and they bolt your own gun and armor onto their prow.',
    ships: 'shoal',
  },
];

const HERO_HULL = [[0, 1.7], [1.3, -1.0], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1.0]];
const VAL_HULL = [[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]];

const MASS_UNIT = 215;
const THREAT_LAMBDA = 0.38;
const BASE_DECAY = 0.30;
const HULL_VAL_SCALE = 3.8;
const PILE_R = 10.5;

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

// Hull value in Valis-hull equivalents: weapon range raises value (your 58 u Laser hull is worth 2.0x!)
function hullValue(gunName, armed) {
  if (!armed) return 0.92;
  const g = GUNS[gunName];
  const rangeBonus = g ? Math.max(0, (g.range - 30) / 28) : 0;
  return 1.0 + rangeBonus;
}

function makeLooseHull(id, { x, y, vx = 0, vy = 0, yaw = 0, cls = 'ValisMinion', gunName = null, armed = false, isTrophy = false, mass = 215, inertia = 100, radius = 1.12 }) {
  return {
    id,
    side: 2,
    rank: 'salvage',
    kind: isTrophy ? 'trophy' : (armed ? 'cousin' : 'derelict'),
    armed,
    isTrophy,
    cls,
    gunName,
    value: hullValue(gunName, armed),
    inertia,
    alive: true,
    welded: false,
    sorted: false,
    towedDist: 0,
    hitFlash: 0,
    winching: false,
    x, y, vx, vy, yaw, yawRate: 0,
    d: { mass, radius, linearDrag: 0.40, maxSpeed: 24 },
    pullX: 0, pullY: 0,
  };
}

export default function shoal(arg = 'shoal', opts = {}) {
  const withTrophyStart = arg === 'shoal_trophy' || !!opts.startTrophy;
  const allowBank = opts.allowBank ?? (arg !== 'shoal_nodock');
  const bankScale = opts.bankScale ?? (allowBank ? 1.0 : 0.0);

  const hulls = [];
  const knownAliveIds = new Set();
  let prevHeroDealt = 0;
  let lastHeroFireT = -99;
  let initDone = false;
  let pile = null;
  let lastTick = -1;

  // Continuous observable hull-flux accounting (no mode flag: decays smoothly over time)
  let packHarm = 0;         // recent hull/shield damage player inflicted on Shoal ships
  let helpGoodwill = 0;     // recent hull delivery credit earned by towing wrecks into Shoal pile
  let lastHostility = 0;
  let playerCorpseSpawned = false;
  let playerCorpseRoped = false;
  let playerCorpseWelded = false;
  let playerCorpseBanked = false;
  let playerCorpseCarrierId = null;

  let weldsCompleted = 0;
  let sortedDerelicts = 0;
  let bankedHulls = 0;
  let bankedShips = 0;
  let shieldBlocks = 0;
  let corpseBlocks = 0;
  let shotsFiredAtHero = 0;
  const weldLog = [];
  const minds = new Map();

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        planHero: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        planFree: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        out: { thrust: 0, strafe: 0 },
        path: null,
        noseFree: false,
        freeAimPoint: null,
        hCd: 0,
        dropTimer: 0,
      };
      minds.set(s.id, m);
    }
    return m;
  };

  function initWorldState(w, team) {
    if (initDone || !team.length) return;
    initDone = true;
    let mx = 0, my = 0;
    for (const s of team) { mx += s.x; my += s.y; }
    mx /= team.length; my /= team.length;
    const baseAng = Math.atan2(my, mx);

    // Place Shoal salvage pile near a rock on their side (>= 52 u from player start at origin)
    const rocks = rocksNear(w, { x: mx, y: my }, 42).filter(r => Math.hypot(r.x, r.y) >= 48);
    let px = Math.cos(baseAng) * 58, py = Math.sin(baseAng) * 58;
    if (rocks.length) {
      const anchor = rocks.reduce((b, r) => !b || Math.hypot(r.x - px, r.y - py) < Math.hypot(b.x - px, b.y - py) ? r : b, null);
      const ax = mx - anchor.x, ay = my - anchor.y, aL = Math.hypot(ax, ay) || 1;
      px = anchor.x + (ax / aL) * (anchor.r + 7);
      py = anchor.y + (ay / aL) * (anchor.r + 7);
    }
    if (Math.hypot(px, py) < 52) {
      const L = Math.hypot(px, py) || 1;
      px = (px / L) * 56;
      py = (py / L) * 56;
    }
    for (const k of rocksNear(w, { x: px, y: py }, PILE_R + 4)) {
      const dx = px - k.x, dy = py - k.y, L = Math.hypot(dx, dy) || 1;
      if (L < k.r + 4.5) { px = k.x + (dx / L) * (k.r + 5.5); py = k.y + (dy / L) * (k.r + 5.5); }
    }
    pile = { x: px, y: py, r: PILE_R };

    // Spawn 3 initial derelict wrecks scattered 18..31 u around the pile (>= 28 u from player start)
    const rand = rng(w.seed * 31337 + 19);
    const nDerelicts = opts.derelicts ?? 3;
    for (let i = 0; i < nDerelicts; i++) {
      const a = baseAng + (i - 1) * 1.15 + (rand() - 0.5) * 0.45;
      const rad = 18 + rand() * 13;
      let wx = px + Math.cos(a + Math.PI) * rad;
      let wy = py + Math.sin(a + Math.PI) * rad;
      if (Math.hypot(wx, wy) < 28) {
        const L = Math.hypot(wx, wy) || 1;
        wx = (wx / L) * 30;
        wy = (wy / L) * 30;
      }
      for (const k of rocksNear(w, { x: wx, y: wy }, 5)) {
        const dx = wx - k.x, dy = wy - k.y, L = Math.hypot(dx, dy) || 1;
        if (L < k.r + 2.5) { wx = k.x + (dx / L) * (k.r + 3.5); wy = k.y + (dy / L) * (k.r + 3.5); }
      }
      hulls.push(makeLooseHull(500 + i, { x: wx, y: wy, yaw: rand() * 6.28, armed: false }));
    }

    // Optional: your previous dead cyan Vanguard drifting 21 u out toward the pack
    if (withTrophyStart) {
      const hDef = SHIPS[w.hero.cls] ?? SHIPS.Vanguard;
      let tx = Math.cos(baseAng) * 21, ty = Math.sin(baseAng) * 21;
      for (const k of rocksNear(w, { x: tx, y: ty }, 6)) {
        const dx = tx - k.x, dy = ty - k.y, L = Math.hypot(dx, dy) || 1;
        if (L < k.r + 3.5) { tx = k.x + (dx / L) * (k.r + 4.5); ty = k.y + (dy / L) * (k.r + 4.5); }
      }
      hulls.push(makeLooseHull(901, {
        x: tx, y: ty, yaw: headingOf(-tx, -ty),
        cls: w.hero.cls, gunName: opts.trophyGun ?? w.hero.gun.name,
        armed: true, isTrophy: true, mass: hDef.mass, inertia: hDef.inertia, radius: hDef.radius * 1.12,
      }));
    }
  }

  function syncShipsAndHostility(w, team) {
    // 1. Track newly arrived reinforcements, damage ACTUALLY dealt by the player's gunfire/deliberate ram,
    //    and dead Shoal ships becoming armed loose hulls.
    packHarm = Math.max(0, packHarm * Math.exp(-DT / 16));
    helpGoodwill = Math.max(0, helpGoodwill * Math.exp(-DT / 18));
    if (w.hero.alive && w.hero.cmd.fire) lastHeroFireT = w.t;
    const dealtDelta = Math.max(0, (w.hero.dealt ?? 0) - prevHeroDealt);
    prevHeroDealt = w.hero.dealt ?? 0;
    const recentShot = (w.t - lastHeroFireT) < 1.5;
    if ((recentShot && dealtDelta > 0.25) || (dealtDelta > 18 && helpGoodwill < 0.2)) {
      packHarm += dealtDelta;
      helpGoodwill = 0; // harming a Shoal ship wipes goodwill immediately
    }
    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (s.alive) {
        knownAliveIds.add(s.id);
      } else if (knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        if (!s.banked) {
          hulls.push(makeLooseHull(200 + s.id, {
            x: s.x, y: s.y, vx: s.vx * 0.4, vy: s.vy * 0.4, yaw: s.yaw,
            cls: s.cls, gunName: s.gun.name, armed: true, isTrophy: false,
            mass: s.d.mass, inertia: s.d.inertia, radius: s.d.radius * 1.12,
          }));
        }
      }
    }

    // 2. When the player dies, YOUR ship becomes the highest-value hull on the field!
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

    // 3. Continuous observable hull-risk = P(this stranger is costing us hulls right now)
    if (!w.hero.alive) {
      lastHostility = 0;
      return;
    }
    const h = w.hero;
    const dPile = pile ? dist(h, pile) : 999;
    const intrusion = Math.exp(-Math.max(0, dPile - 14) / 9);

    // Check if the player is towing OR physically nose-shoving one of our loose hulls toward or away from the pile!
    let theft = 0, helpNow = 0;
    const hTow = w.tethers.find(r => r.a === h && hulls.includes(r.b));
    const pushedHull = !hTow
      ? hulls.find(c => c.alive && c.lastHeroPushT != null && (w.t - c.lastHeroPushT) < 2.2)
      : null;
    const activeInteract = hTow ? hTow.b : pushedHull;
    if (activeInteract && pile) {
      const b = activeInteract;
      if (hTow) b.lastHeroTowT = w.t;
      const px = pile.x - b.x, py = pile.y - b.y, pL = Math.hypot(px, py) || 1;
      const vToward = (b.vx * px + b.vy * py) / pL;
      const hToward = hTow ? (h.vx * px + h.vy * py) / pL : -99;
      const dir = Math.max(vToward, hToward);
      if (dir > 1.0) {
        helpNow = clamp((dir - 1.0) / 5.5, 0, 1.5);
        if (packHarm < 3) helpGoodwill = clamp(helpGoodwill + 1.8 * DT * helpNow, 0, 2.8);
      } else if (dir < -2.2) {
        theft = clamp((-dir - 2.2) / 6, 0, 1.0);
        helpGoodwill = 0; // dragging/punting a wreck away from the pile wipes goodwill immediately
      }
    }
    // Also detect hostile shots fired by hero near us (intent to cost us a hull even before hit!)
    if (h.cmd.fire && team.some(s => dist(s, h) < 58)) {
      const hn = nose(h);
      for (const s of team) {
        const dx = s.x - h.x, dy = s.y - h.y, d = Math.hypot(dx, dy) || 1;
        if (d < 58 && (dx * hn.x + dy * hn.y) / d > 0.90) {
          packHarm = Math.max(packHarm, 20);
          helpGoodwill = 0;
          break;
        }
      }
    }

    // Net hull-flux goodwill discounts intrusion (zeroed instantly whenever player harms Shoal or steals!)
    const effectiveHelp = opts.noHelp ? 0 : packHarm < 3 ? Math.max(helpNow, helpGoodwill) : 0;
    const netIntrusion = Math.max(0, intrusion - 0.85 * effectiveHelp);
    lastHostility = clamp(packHarm / 22 + theft + 0.95 * netIntrusion, 0, 1);
  }

  function resolvePhysicalShields(w, team) {
    if (!w.shots.length) return;
    const liveH = hulls.filter(c => c.alive);
    const keep = [];
    for (const b of w.shots) {
      const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT;
      let blocked = false;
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
      if (!blocked && liveH.length) {
        for (const c of liveH) {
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

  function tickHullsAndWelds(w, team) {
    if (w.tick === lastTick) return;
    lastTick = w.tick;

    for (const s of team) {
      if (s.welds) for (const wld of s.welds) if (wld.flash > 0) wld.flash = Math.max(0, wld.flash - DT);
    }
    for (const c of hulls) {
      c.pullX = 0; c.pullY = 0;
      if (c.hitFlash > 0) c.hitFlash = Math.max(0, c.hitFlash - DT);
    }

    const towedBy = new Map();
    const tetherByHull = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a.alive) {
        if (r.a.side === 1) {
          towedBy.set(r.b.id, r.a);
          tetherByHull.set(r.b.id, r);
        }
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

    const drag = 1 / (1 + 0.40 * DT);
    for (const c of hulls) {
      if (!c.alive) continue;
      const hauler = towedBy.get(c.id);
      if (!hauler) { c.winching = false; c.d.maxSpeed = 24; }
      const ox = c.x, oy = c.y;
      c.vx = c.vx * drag + c.pullX * DT;
      c.vy = c.vy * drag + c.pullY * DT;
      const sp = Math.hypot(c.vx, c.vy);
      if (sp > c.d.maxSpeed) { c.vx *= c.d.maxSpeed / sp; c.vy *= c.d.maxSpeed / sp; }
      c.x += c.vx * DT; c.y += c.vy * DT;
      // Physical 2-body momentum-conserving bump with hero hull (lets humans in play.html shove or punt wrecks with WASD+Space!)
      if (w.hero.alive) {
        const h = w.hero;
        const hdx = c.x - h.x, hdy = c.y - h.y, hL = Math.hypot(hdx, hdy) || 1e-6;
        const hPen = h.d.radius + c.d.radius - hL;
        if (hPen > 0) {
          const nx = hdx / hL, ny = hdy / hL;
          const M = h.d.mass + c.d.mass;
          h.x -= nx * hPen * (c.d.mass / M); h.y -= ny * hPen * (c.d.mass / M);
          c.x += nx * hPen * (h.d.mass / M); c.y += ny * hPen * (h.d.mass / M);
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
        const dx = c.x - rock.x, dy = c.y - rock.y, L = Math.hypot(dx, dy) || 1e-6;
        const pen = rock.r + c.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L;
        c.x += nx * pen; c.y += ny * pen;
        const vn = c.vx * nx + c.vy * ny;
        if (vn < 0) { c.vx -= 1.3 * vn * nx; c.vy -= 1.3 * vn * ny; }
      }

      // Check sorted status for derelict wrecks at the pile
      if (!c.armed && pile) {
        const nowIn = dist(c, pile) <= pile.r - 1.5;
        if (nowIn && !c.sorted) {
          c.sorted = true;
          sortedDerelicts++;
          const heroDelivered = (c.lastHeroTowT != null && (w.t - c.lastHeroTowT) < 3.5)
            || (c.lastHeroPushT != null && (w.t - c.lastHeroPushT) < 4.5);
          if (heroDelivered && packHarm < 3) {
            helpGoodwill = 2.8; // delivering a wreck into their pile earns lingering goodwill!
          }
          if (hauler) w.tethers = w.tethers.filter(t => t.b !== c);
          w.events.push({ t: w.t, e: 'hull_sorted', id: c.id, x: c.x, y: c.y });
        } else if (!nowIn && c.sorted && dist(c, pile) > pile.r + 2.5) {
          // Player pulled a sorted derelict back out of the pile!
          c.sorted = false;
        }
      }

      // Armed hulls (dead wingmates or YOUR dead Vanguard!) winch into physical contact and bolt onto open mounts
      if (hauler && c.armed) {
        c.towedDist += Math.hypot(c.x - ox, c.y - oy);
        const clearOfHero = !w.hero.alive || dist(c, w.hero) >= CLEAR_R;
        const needTow = w.hero.alive ? TOW_DIST : 4.0; // after hero dies, claim their hull quickly right on screen!
        if (c.towedDist >= needTow && clearOfHero) {
          const slotsOpen = (hauler.welds?.length ?? 0) < WELD_SLOTS.length;
          if (!slotsOpen) {
            if (pile && dist(c, pile) <= pile.r) {
              c.alive = false;
              bankedHulls += 1;
              w.tethers = w.tethers.filter(t => t.b !== c);
              w.events.push({ t: w.t, e: 'bank_loose_hull', id: c.id });
            }
          } else {
            c.winching = true;
            c.d.maxSpeed = 38;
            const r = tetherByHull.get(c.id);
            if (r) { r.min = 1.4; r.reel = 11.0; r.stiffness = 8500; r.damping = 3000; r.maxForce = 18000; }
            const nextSlot = WELD_SLOTS[hauler.welds?.length ?? 0];
            const slotPos = weldWorldPos(hauler, nextSlot);
            const snapDist = Math.hypot(c.x - slotPos.x, c.y - slotPos.y);
            if (snapDist < 4.5 && snapDist > 1e-4) {
              const dvx = c.vx - hauler.vx, dvy = c.vy - hauler.vy;
              const fx = clamp(1800 * (slotPos.x - c.x) - 520 * dvx, -9000, 9000);
              const fy = clamp(1800 * (slotPos.y - c.y) - 520 * dvy, -9000, 9000);
              c.vx += (fx / c.d.mass) * DT; c.vy += (fy / c.d.mass) * DT;
              hauler.vx -= (fx / hauler.d.mass) * DT; hauler.vy -= (fy / hauler.d.mass) * DT;
            }
            if (snapDist <= 1.25) {
              c.alive = false;
              c.welded = true;
              c.winching = false;
              weldsCompleted++;
              w.tethers = w.tethers.filter(t => t.b !== c);
              weldLog.push({ t: +w.t.toFixed(2), haulerId: hauler.id, count: (hauler.welds?.length ?? 0) + 1, snapDist: +snapDist.toFixed(3), isTrophy: c.isTrophy });
              attachPhysicalWeld(w, hauler, c, { enableShield: true, enableGun: true });
              const wld = hauler.welds[hauler.welds.length - 1];
              if (wld) {
                wld.value = c.value;
                if (c.isTrophy) {
                  wld.isTrophy = true;
                  wld.r = 1.25;
                  playerCorpseWelded = true;
                  playerCorpseCarrierId = hauler.id;
                  w.events.push({ t: w.t, e: 'hero_hull_bolted', id: hauler.id, gun: c.gunName });
                }
              }
            }
          }
        }
      }
    }

    // Laden ships bank their stack ONLY when inside the pile, not actively towing, AND their own single-cost planner
    // chose to stay in the pile (zero nw/hp/distance/alive thresholds!).
    if (pile && bankScale > 0) {
      for (const s of team) {
        const nw = s.welds?.length ?? 0;
        const isTowing = w.tethers.some(r => r.a === s && r.b.rank === 'salvage');
        if (s.alive && nw > 0 && !isTowing && dist(s, pile) <= pile.r) {
          const m = minds.get(s.id);
          const endPt = m?.path?.[m.path.length - 1];
          const staysInPile = endPt ? (Math.hypot(endPt.x - pile.x, endPt.y - pile.y) <= pile.r + 1.5) : false;
          if (staysInPile) {
            const carryingTrophy = s.welds.some(x => x.isTrophy);
            s.banked = true;
            s.alive = false;
            bankedHulls += nw;
            bankedShips++;
            if (carryingTrophy) playerCorpseBanked = true;
            w.tethers = w.tethers.filter(r => r.a !== s && r.b !== s);
            w.events.push({ t: w.t, e: 'bank_haul', id: s.id, hulls: nw, trophy: carryingTrophy, x: s.x, y: s.y });
          }
        }
      }
    }
  }

  // ---------- ONE CONTINUOUS EXPECTED-HULLS POTENTIAL H(q) ----------
  function makeCost(w, s, activeTeam, activeHulls, p, rocks, mates, myTowHull, gunAllowed) {
    const nWelds = s.welds?.length ?? 0;
    const myMass = s.d.mass / MASS_UNIT;
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    const vuln = Math.min(3.5, 1 / ((0.22 + 0.78 * hpFrac) ** 2));
    const slotsOpen = nWelds < WELD_SLOTS.length;
    const heroAlive = w.hero.alive;
    const host = heroAlive ? lastHostility : 0;

    const frontShieldCover = (gunAllowed && nWelds > 0) ? clamp(0.45 + 0.22 * (nWelds - 1), 0, 0.88) : 0;
    const gunMultiplier = 1 + 0.65 * nWelds;
    const effRange = Math.max(s.gun.range, ...(s.welds ?? []).map(x => x.enableGun ? x.gun.range : 0));
    const optR = Math.min(34, effRange * 0.56);
    const sigR = Math.max(10, effRange * 0.35);

    const mateTowByHull = new Map();
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive && r.a !== s && r.a.alive && r.a.side === 1) {
        mateTowByHull.set(r.b.id, r.a);
      }
    }

    const firePressureAt = (px, py, ex, ey, range, spreadOk, mult = 1) => {
      const rx = px - ex, ry = py - ey, r = Math.hypot(rx, ry) || 1e-6;
      if (r > range * 1.02) return 0;
      const opt = Math.min(34, range * 0.56);
      const sig = Math.max(10, range * 0.35);
      const inRng = Math.exp(-0.5 * ((r - opt) / sig) ** 2);
      return inRng * mult * spreadOk;
    };

    return (q, k, t) => {
      const ex = heroAlive ? p.x + p.vx * t : (pile?.x ?? 0);
      const ey = heroAlive ? p.y + p.vy * t : (pile?.y ?? 0);
      const rx = q.x - ex, ry = q.y - ey, rH = heroAlive ? (Math.hypot(rx, ry) || 1e-6) : 999;
      const angH = Math.atan2(ry, rx);

      let crowd = 0, mateFireSum = 0;
      for (const om of mates) {
        const gp = om.path[Math.min(k, om.path.length - 1)];
        const gx = gp.x - ex, gy = gp.y - ey;
        const da = wrap(angH - Math.atan2(gy, gx)) / 0.78;
        crowd += Math.exp(-0.5 * da * da);
        if (!om.noseFree && !om.towing && heroAlive) {
          mateFireSum += firePressureAt(gp.x, gp.y, ex, ey, om.range, 1.0, om.gunMult);
        }
      }
      const spreadFactor = 1 / (1 + 0.55 * crowd);

      const tEngage = Math.max(0, rH - optR) / 30;
      const reachPressure = (myTowHull || !heroAlive) ? 0 : 0.55 * Math.exp(-0.46 * tEngage) * spreadFactor * gunMultiplier;
      const activeFire = (myTowHull || !gunAllowed || !heroAlive) ? 0 : 0.65 * firePressureAt(q.x, q.y, ex, ey, effRange, spreadFactor, gunMultiplier);
      const myFire = reachPressure + activeFire;

      // 1. Expected loose hulls secured (both derelict wrecks sorted to pile AND armed dead ships welded on!)
      let eLoose = 0;
      let bestLooseP = 0;
      for (const c of activeHulls) {
        const towedByMe = myTowHull === c;
        const mateHauler = mateTowByHull.get(c.id) ?? null;
        // Skip armed hulls if we have no open slots (unless already towing to pile)
        const canTake = !c.armed || slotsOpen;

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

        const dHeroC = heroAlive ? Math.hypot(ex - cx, ey - cy) : 999;
        let dHaul = 0;
        if (!c.armed && pile) {
          // Derelict wants to reach the salvage pile
          dHaul = Math.max(0, Math.hypot(cx - pile.x, cy - pile.y) - (pile.r - 2));
        } else {
          // Armed dead ship wants TOW_DIST + CLEAR_R (or quick claim after hero dies!)
          const remPull = Math.max(0, (heroAlive ? TOW_DIST : 4.0) - estTowed);
          const remClear = heroAlive ? Math.max(0, CLEAR_R - dHeroC) : 0;
          dHaul = Math.max(remPull, remClear) + 0.35 * Math.min(remPull, remClear);
        }

        let tReach = 0;
        if (towedByMe) {
          if (!c.armed && pile) {
            const ax = pile.x - cx, ay = pile.y - cy, aL = Math.hypot(ax, ay) || 1;
            const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
            tReach = 0.28 * (1 - (ax * qx + ay * qy) / (aL * qL));
          } else if (heroAlive) {
            const ax = cx - ex, ay = cy - ey, aL = Math.hypot(ax, ay) || 1;
            const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
            tReach = 0.25 * (1 - (ax * qx + ay * qy) / (aL * qL));
          } else if (pile) {
            const ax = pile.x - cx, ay = pile.y - cy, aL = Math.hypot(ax, ay) || 1;
            const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
            tReach = 0.22 * (1 - (ax * qx + ay * qy) / (aL * qL));
          }
        } else if (mateHauler) {
          tReach = 0;
        } else {
          const tau = 4.5;
          let expSum = canTake ? Math.exp(-Math.hypot(q.x - cx, q.y - cy) / tau) : 0;
          for (const om of mates) {
            if (om.towing || (c.armed && !om.slotsOpen)) continue;
            const gp = om.path[Math.min(k, om.path.length - 1)];
            expSum += Math.exp(-Math.hypot(gp.x - cx, gp.y - cy) / tau);
          }
          const dSoftMin = expSum > 1e-12 ? Math.max(0, -tau * Math.log(expSum)) : 60;
          tReach = dSoftMin / 25;
        }

        const tTotal = tReach + dHaul / 15;
        let interpose = 1.0, escortBonus = 0;
        if (!towedByMe && heroAlive) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          const perp = Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj));
          interpose = 1.0 + 0.75 * Math.exp(-perp / 14);
          // Escort/guard the hull-side flank (65% toward hull, 35% toward threat) so packs cover fed/hauled hulls!
          const sx = ex + 0.65 * hx, sy = ey + 0.65 * hy;
          escortBonus = 0.85 * Math.exp(-Math.hypot(q.x - sx, q.y - sy) / 14);
        }
        const totalScreen = mateFireSum + activeFire * interpose + escortBonus;
        const lambdaC = host * THREAT_LAMBDA * Math.exp(-dHeroC / 28) / (1 + 1.65 * totalScreen);
        const pSecure = Math.exp(-lambdaC * tTotal);
        const pDeliver = Math.exp(-(BASE_DECAY + lambdaC) * tTotal);
        eLoose += c.value * HULL_VAL_SCALE * pDeliver;
        if (c.armed && slotsOpen && !mateHauler) bestLooseP = Math.max(bestLooseP, pSecure);
      }

      // 2. Expected player hull taken (weighted by hostility AND haul-back distance to the pile!)
      const dHeroPile = (heroAlive && pile) ? Math.hypot(ex - pile.x, ey - pile.y) : 0;
      const heroHullVal = 2.8 * Math.exp(-Math.max(0, dHeroPile - 45) / 120);
      const pKillHero = heroAlive ? (1 - Math.exp(-0.58 * (mateFireSum + myFire))) : 0;
      const eHero = host * heroHullVal * pKillHero;

      // 3. Expected own hull survival (short-range L_threat = 16 u < L_approach = 65 u -> zero >60 u stall!)
      const noseOff = heroAlive ? Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48 : 3;
      const inNose = heroAlive ? Math.exp(-0.5 * noseOff * noseOff) : 0;
      const lambdaSelf = host * THREAT_LAMBDA * (0.12 + 0.88 * inNose) * Math.exp(-rH / 16) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
      const eSelf = Math.min(1.6, myMass) * Math.exp(-lambdaSelf * 0.9);

      // 4. Pure expected-hulls greed: bankAdvantage = max(0, E[bank now] - E[stay for 1 more hull])
      //    ZERO tuned greed weights, ZERO mode switches!
      //    - Winning 1- or 2-hull ship with another hull in reach: (n+1)*pMore >= n -> bankAdvantage = 0 (stays greedy -> 3-hull boss!)
      //    - Full 3-hull boss (slotsOpen=false): bankAdvantage = 3.0 -> marches its juggernaut home to bank!
      //    - Wounded laden ship, post-death trophy carrier, or 2-hull survivor abandoned by kite49 -> banks out!
      let eBank = 0;
      if (pile && bankScale > 0 && nWelds > 0 && !myTowHull) {
        const carriedVal = s.welds.reduce((a, x) => a + (x.value ?? 1.0), 0);
        const pMore = slotsOpen ? clamp(hpFrac * Math.max(bestLooseP, host * pKillHero * 1.45), 0, 1) : 0;
        const bankAdvantage = Math.max(0, carriedVal - (slotsOpen ? (carriedVal + 1.0) * pMore : 0));
        const dPile = Math.hypot(q.x - pile.x, q.y - pile.y);
        const progPile = Math.exp(-dPile / 110);
        const lambdaHome = host * THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
        eBank = bankScale * bankAdvantage * HULL_VAL_SCALE * progPile * Math.exp(-lambdaHome * 1.2);
      }

      // Gentle cohesion around the salvage pile when completely idle (no loose hulls and low hull-risk)
      let eIdlePile = 0;
      if (pile && !activeHulls.length) {
        const dP = Math.hypot(q.x - pile.x, q.y - pile.y);
        eIdlePile = (1 - host) * 0.65 * Math.exp(-Math.max(0, dP - 14) / 22);
      }

      // Physical hull-collision avoidance against stranger's hull (keeps own hull intact, prevents grazing peaceful passersby!)
      let heroAvoid = 0;
      if (heroAlive) {
        const gH = rH - (s.d.radius + w.hero.d.radius);
        if (gH < 1.4) heroAvoid = 180;
        else if (gH < 4.0) heroAvoid = 4.5 * (4.0 - gH) / 2.6;
      }

      const H = eLoose + eHero + eSelf + eBank + eIdlePile;
      return -6.0 * H + safety(q, k, s, rocks, mates) + heroAvoid;
    };
  }

  return {
    name: 'shoal:' + arg,
    stats: () => ({
      weldsCompleted,
      sortedDerelicts: hulls.filter(c => !c.armed && c.sorted).length,
      sortEvents: sortedDerelicts,
      bankedHulls,
      bankedShips,
      shieldBlocks,
      corpseBlocks,
      shotsFiredAtHero,
      hostility: +lastHostility.toFixed(3),
      packHarm: +packHarm.toFixed(1),
      helpGoodwill: +helpGoodwill.toFixed(2),
      playerCorpseSpawned,
      playerCorpseRoped,
      playerCorpseWelded,
      playerCorpseBanked,
      playerCorpseCarrierId,
      pile,
      homeDock: pile,
      hulls,
      cousins: hulls,
      weldLog,
    }),

    act(w, team) {
      initWorldState(w, team);
      syncShipsAndHostility(w, team);
      resolvePhysicalShields(w, team);
      tickHullsAndWelds(w, team);

      const activeHulls = hulls.filter(c => c.alive && (c.armed || !c.sorted));
      const activeTeam = team.filter(s => s.alive);
      if (activeTeam.length === 0 && bankedShips > 0 && w.hero.alive && !w.verdict) {
        w.verdict = 'They hauled their salvage home';
      }
      const heroAlive = w.hero.alive;

      for (const s of activeTeam) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        const p = perceive(w, s);

        let myTow = w.tethers.find(r => r.a === s && r.b.rank === 'salvage') ?? null;
        const slotsOpen = (s.welds?.length ?? 0) < WELD_SLOTS.length;

        // Latch onto nearest untethered loose hull (derelict outside pile, dead wingmate, or dead player!)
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
              range: Math.max(o.gun.range, ...(o.welds ?? []).map(x => x.enableGun ? x.gun.range : 0)),
              gunMult: 1 + 0.65 * (o.welds?.length ?? 0),
            };
          }).filter(Boolean);

          const costHero = makeCost(w, s, activeTeam, activeHulls, p, rocks, mates, myTow?.b ?? null, true);
          const costFree = makeCost(w, s, activeTeam, activeHulls, p, rocks, mates, myTow?.b ?? null, false);

          const faceHero = (q, t) => heroAlive
            ? headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y)
            : headingOf((pile?.x ?? 0) - q.x, (pile?.y ?? 0) - q.y);

          const eps = 3.0;
          const qBase = { x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw };
          const gx = -(costFree({ ...qBase, x: s.x + eps }, 0, 0.3) - costFree({ ...qBase, x: s.x - eps }, 0, 0.3)) / (2 * eps);
          const gy = -(costFree({ ...qBase, y: s.y + eps }, 0, 0.3) - costFree({ ...qBase, y: s.y - eps }, 0, 0.3)) / (2 * eps);
          const gL = Math.hypot(gx, gy);
          const sprintTarget = gL > 1e-4
            ? { x: s.x + (gx / gL) * 40, y: s.y + (gy / gL) * 40 }
            : (pile ?? { x: p.x, y: p.y });
          const faceFree = (q) => headingOf(sprintTarget.x - q.x, sprintTarget.y - q.y);

          const solHero = m.planHero.solve(w, s, costHero, faceHero);
          const solFree = m.planFree.solve(w, s, costFree, faceFree);

          let dropWins = false;
          if (myTow && !myTow.b.winching) {
            const costNoTow = makeCost(w, s, activeTeam, activeHulls, p, rocks, mates, null, heroAlive);
            const solNoTow = m.planHero.solve(w, s, costNoTow, heroAlive ? faceHero : faceFree);
            if (solNoTow.cost + 0.7 < Math.min(solHero.cost, solFree.cost)) {
              m.dropTimer += 0.12;
              if (m.dropTimer >= 0.36) {
                w.tethers = w.tethers.filter(r => r !== myTow);
                myTow = null;
                m.out = solNoTow; m.path = solNoTow.path; m.noseFree = !heroAlive;
                m.dropTimer = 0; dropWins = true;
              }
            } else {
              m.dropTimer = Math.max(0, m.dropTimer - 0.06);
            }
          }

          if (!dropWins) {
            // Pure dual-mode choice from H(q) (no hostility threshold; small hysteresis prevents jitter)
            const freeBias = !heroAlive ? -2.0 : (m.noseFree ? -0.15 : 0.15);
            if (solFree.cost + freeBias < solHero.cost) {
              m.out = solFree; m.path = solFree.path; m.noseFree = true; m.freeAimPoint = sprintTarget;
            } else {
              m.out = solHero; m.path = solHero.path; m.noseFree = false; m.freeAimPoint = sprintTarget;
            }
          }
        }

        // Physical contact-winch alignment while bolting an armed hull onto an open mount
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
          s._noseFree = true;
          continue;
        }

        s._noseFree = m.noseFree;
        s.cmd.thrust = m.out.thrust;
        s.cmd.strafe = m.out.strafe;
        if (m.noseFree && m.freeAimPoint) {
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          s.cmd.yaw = aimYaw(s, headingOf(m.freeAimPoint.x - s.x, m.freeAimPoint.y - s.y));
          s.cmd.fire = false;
        } else if (heroAlive) {
          // Continuous nose-blend between salvage work and stranger (Wonder's R12 conversation mechanic:
          // zero mode switches — nose swings gradually onto an approaching intruder; standard alignment fires!)
          const wAim = clamp(lastHostility * 1.35, 0, 1) ** 2;
          const workPt = m.freeAimPoint ?? pile ?? { x: s.x, y: s.y };
          const wx = workPt.x - s.x, wy = workPt.y - s.y, wL = Math.hypot(wx, wy) || 1;
          const g = s.gun;
          const L = lead(s, p, g.speed);
          const hx = L.x - s.x, hy = L.y - s.y, hL = Math.hypot(hx, hy) || 1;
          const ax = (1 - wAim) * (wx / wL) + wAim * (hx / hL);
          const ay = (1 - wAim) * (wy / wL) + wAim * (hy / hL);
          const aimHead = Math.hypot(ax, ay) > 1e-4 ? headingOf(ax, ay) : headingOf(hx, hy);
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          s.cmd.yaw = aimYaw(s, aimHead);
          const D = Math.hypot(p.x - s.x, p.y - s.y);
          const headH = headingOf(hx, hy);
          // Only pull trigger when the nose has actually swung onto the stranger (weighted by wAim > 0)
          const aligned = s.seesFoe && D < g.range * 0.95 && Math.abs(wrap(headH - s.yaw)) < Math.max(3.5 * Math.PI / 180, Math.atan(1.6 / Math.max(1, D))) && clearLine(w, s, p);
          s.cmd.fire = wAim > 0.12 && aligned;
          if (wAim <= 0.12) s._noseFree = true;
        } else {
          s.cmd.yaw = 0;
          s.cmd.fire = false;
        }

        const shotsBefore = w.shots.length;
        if (s.cmd.fire) shotsFiredAtHero++;
        if (s.welds?.length && heroAlive && !s._noseFree) {
          for (const wld of s.welds) tickBoltedGun(w, s, wld, p);
        }
        if (w.shots.length > shotsBefore) shotsFiredAtHero += (w.shots.length - shotsBefore);
      }
    },

    // Always drawn in play.html: salvage pile, loose wrecks (derelicts, dead mates, your cyan hull), bolted armor & sparks
    scene(ctx, w, { X, Y, s: scale }) {
      ctx.save();
      if (pile) {
        ctx.strokeStyle = 'rgba(255,180,84,0.62)';
        ctx.fillStyle = 'rgba(255,180,84,0.07)';
        ctx.lineWidth = 2.0;
        ctx.setLineDash([7, 5]);
        ctx.beginPath();
        ctx.arc(X(pile.x), Y(pile.y), pile.r * scale, 0, Math.PI * 2);
        ctx.fill(); ctx.stroke();
        ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(255,180,84,0.78)';
        ctx.font = '11px system-ui';
        ctx.textAlign = 'center';
        const tag = bankedHulls > 0
          ? `SHOAL PILE (${hulls.filter(c => !c.armed && c.sorted).length} sorted · ${bankedHulls} banked)`
          : `SHOAL PILE (${hulls.filter(c => !c.armed && c.sorted).length} sorted)`;
        ctx.fillText(tag, X(pile.x), Y(pile.y) - pile.r * scale - 6);
        ctx.textAlign = 'left';
      }

      // Draw all loose hulls (derelicts, dead wingmates, and YOUR cyan hull!)
      for (const c of hulls) {
        if (!c.alive) continue;
        ctx.save();
        ctx.translate(X(c.x), Y(c.y));
        ctx.rotate(-c.yaw);
        const rr = c.d.radius * 0.82 * scale;
        const shape = c.isTrophy ? HERO_HULL : VAL_HULL;
        ctx.fillStyle = c.hitFlash > 0 ? '#ffffff'
          : (c.isTrophy ? '#58d5ff' : (c.armed ? '#8e78b8' : (c.sorted ? '#6b604e' : '#7b8798')));
        ctx.strokeStyle = c.isTrophy ? '#ffffff' : (c.sorted ? '#ffb454' : '#181c28');
        ctx.lineWidth = c.isTrophy ? 2.0 : 1.4;
        ctx.beginPath();
        shape.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
        ctx.closePath();
        ctx.fill(); ctx.stroke();
        ctx.restore();

        if (c.armed && c.towedDist > 0.3) {
          const prog = clamp(c.towedDist / TOW_DIST, 0, 1);
          ctx.strokeStyle = '#7ee787';
          ctx.lineWidth = 2.2;
          ctx.beginPath();
          ctx.arc(X(c.x), Y(c.y), (c.d.radius + 0.8) * scale, -Math.PI / 2, -Math.PI / 2 + prog * Math.PI * 2);
          ctx.stroke();
        }
      }

      // Draw physically bolted hulls (Valis darts or YOUR cyan Vanguard!)
      for (const sh of w.ships) {
        if (!sh.alive || !sh.welds?.length) continue;
        for (const wld of sh.welds) {
          const wp = weldWorldPos(sh, wld);
          ctx.strokeStyle = '#ffb454';
          ctx.lineWidth = Math.max(2, 0.35 * scale);
          ctx.beginPath();
          ctx.moveTo(X(sh.x), Y(sh.y));
          ctx.lineTo(X(wp.x), Y(wp.y));
          ctx.stroke();

          ctx.save();
          ctx.translate(X(wp.x), Y(wp.y));
          ctx.rotate(-sh.yaw);
          const rr = wld.r * (wld.isTrophy ? 0.90 : 0.78) * scale;
          const shape = wld.isTrophy ? HERO_HULL : VAL_HULL;
          ctx.fillStyle = wld.flash > 0 ? '#ffffff' : (wld.isTrophy ? '#58d5ff' : '#7c6a9c');
          ctx.strokeStyle = wld.flash > 0 ? '#ffffff' : '#ffb454';
          ctx.lineWidth = wld.flash > 0 ? 2.6 : 1.6;
          ctx.beginPath();
          shape.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
          ctx.closePath();
          ctx.fill(); ctx.stroke();
          if (wld.enableGun) {
            ctx.strokeStyle = wld.isTrophy ? '#9fe3ff' : '#ff7b72';
            ctx.lineWidth = Math.max(1.6, 0.30 * scale);
            ctx.beginPath();
            ctx.moveTo(0, -1.0 * rr);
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
        ctx.fillStyle = lastHostility < 0.25 ? '#7ee787' : (nw ? '#ffb454' : '#7fd4ff');
        ctx.fillText(`${lastHostility < 0.25 ? 'SORT' : (m.noseFree ? 'HAUL' : 'FIGHT')}${nw ? ` [${nw}x ${(sh.d.mass).toFixed(0)}t]` : ''}`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
