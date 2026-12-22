// Petri: a small deterministic fight sandbox with the game's flight model. No dependencies, no wall clock.
import { SHIPS, GUNS, AIM, FACTIONS } from './ships.mjs';
export { SHIPS, GUNS, AIM, FACTIONS };

export const DT = 0.02;
const RAD = Math.PI / 180;
export const SIGHT = 70;

export function rng(seed) {
  let a = seed >>> 0;
  const next = () => { a = (a + 0x6D2B79F5) >>> 0; let t = a; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  next.gauss = () => Math.sqrt(-2 * Math.log(1 - next())) * Math.cos(2 * Math.PI * next());
  return next;
}
export const wrap = a => a - 2 * Math.PI * Math.round(a / (2 * Math.PI));
export const clamp = (x, a, b) => x < a ? a : x > b ? b : x;
export const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
/** Heading whose nose points along (dx, dy). Forward is (-sin yaw, cos yaw), as in the game. */
export const headingOf = (dx, dy) => Math.atan2(-dx, dy);
export const nose = s => ({ x: -Math.sin(s.yaw), y: Math.cos(s.yaw) });

// ---------- rocks: an endless field, generated per cell from the seed ----------
const CELL = 14;
function cellRocks(w, cx, cy) {
  const key = cx + ',' + cy;
  let rocks = w.cells.get(key);
  if (rocks) return rocks;
  const r = rng((Math.imul(cx, 73856093) ^ Math.imul(cy, 19349663) ^ Math.imul(w.seed + 1, 83492791)) >>> 0);
  r(); rocks = [];
  if (r() < w.density) {
    const rad = 1.4 + 4.2 * r() * r();
    const x = (cx + 0.2 + 0.6 * r()) * CELL, y = (cy + 0.2 + 0.6 * r()) * CELL;
    if (Math.hypot(x, y) > 16 + rad) rocks.push({ x, y, r: rad });
  }
  w.cells.set(key, rocks);
  return rocks;
}
export function rocksNear(w, p, reach) {
  const out = [];
  if (w.density <= 0) return out;
  const x0 = Math.floor((p.x - reach) / CELL), x1 = Math.floor((p.x + reach) / CELL);
  const y0 = Math.floor((p.y - reach) / CELL), y1 = Math.floor((p.y + reach) / CELL);
  for (let cx = x0; cx <= x1; cx++) for (let cy = y0; cy <= y1; cy++)
    for (const k of cellRocks(w, cx, cy)) if (Math.hypot(k.x - p.x, k.y - p.y) - k.r < reach) out.push(k);
  return out;
}
const segHits = (ax, ay, bx, by, k, pad = 0) => {
  const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9;
  const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1);
  const ex = ax + dx * t - k.x, ey = ay + dy * t - k.y;
  return ex * ex + ey * ey < (k.r + pad) * (k.r + pad);
};
export function clearLine(w, a, b) {
  const mid = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
  for (const k of rocksNear(w, mid, dist(a, b) / 2 + 1)) if (segHits(a.x, a.y, b.x, b.y, k)) return false;
  return true;
}

// ---------- world ----------
export function makeShip(w, id, side, rank, cls, gun, x, y, yaw) {
  const d = SHIPS[cls];
  return {
    id, side, rank, cls, d, x, y, vx: 0, vy: 0, yaw, yawRate: 0,
    hull: d.hull, shield: d.shield, sinceHit: 99, alive: true, cloaked: false, seesFoe: false,
    gun: { ...GUNS[gun], name: gun, wait: 0, heatNow: 0, locked: false, sinceShot: 9, left: GUNS[gun].ammo ?? 0, reloading: 0, charging: 0 },
    cmd: { thrust: 0, strafe: 0, yaw: 0, fire: false }, dash: 0, surge: 0, pullX: 0, pullY: 0,
    aim: { ...AIM[rank === 'minion' ? 'minion' : 'rival'], tracked: 0, wx: 0, loose: w.aimLoose }, dealt: 0, taken: 0,
    rand: rng(w.seed * 7919 + 104729 * (id + 1)), seen: [], known: null,
  };
}
/** team: {faction, minions, rivals} or a list of [rank, shipClass, gun]. The hero is ships[0]. */
// Rules that match the shipped game, off unless asked for, so old runs repeat exactly. Pass them in, or set PETRI_BUMP=game, PETRI_WRECKS=soft|rock, PETRI_HEALS=all.
// friends: 'game' (or PETRI_FRIENDS=game): a shot that meets a friend stops there and hurts them, as shipped. AI gunners already hold fire while a friend is in the way.
const ENV = globalThis.process?.env ?? {};
/** The game's bump rule (CollisionDamageLaw): 3 damage for every unit of knock past 5. Rocks at 1.2 of closing speed; the hero never loses more than 40 to one rock. */
const knock = (w, s, dv) => { const d = Math.max(0, dv - 5) * 3; return s === w.hero ? Math.min(40, d) : d; };
export function createWorld({ seed = 1, density = 0.35, hero = 'Vanguard', heroGun = 'Lasers', team = { faction: 'shoal', minions: 4, rivals: 1 }, range = 45, aimLoose = 1.8, heals = true, hullsStopShots = false, bump = ENV.PETRI_BUMP, wrecks = ENV.PETRI_WRECKS ?? 'soft', friends = ENV.PETRI_FRIENDS } = {}) {
  if (ENV.PETRI_HEALS) heals = ENV.PETRI_HEALS;
  const w = { aimLoose, heals, hullsStopShots, bump, wrecks, friends, seed, density, t: 0, tick: 0, rand: rng(seed * 7919 + 13), cells: new Map(), ships: [], shots: [], events: [], tethers: [], shotId: 0 };
  w.ships.push(makeShip(w, 0, 0, 'hero', hero, heroGun, 0, 0, 0));
  const list = Array.isArray(team) ? team : [
    ...Array(team.rivals ?? 1).fill(0).map(() => ['rival', ...FACTIONS[team.faction].rival]),
    ...Array(team.minions ?? 4).fill(0).map(() => ['minion', ...FACTIONS[team.faction].minion])];
  const bearing = w.rand() * 2 * Math.PI;
  list.forEach(([rank, cls, gun], i) => {
    const a = bearing + (i - (list.length - 1) / 2) * 0.16;
    const x = Math.cos(a) * range, y = Math.sin(a) * range;
    const s = makeShip(w, i + 1, 1, rank, cls, gun, x, y, headingOf(-x, -y));
    for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); }
    w.ships.push(s);
  });
  w.hero = w.ships[0];
  w.briefing = { t: 0, x: 0, y: 0, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  return w;
}
export const foes = w => w.ships.filter(s => s.side === 1 && s.alive);
/** A brain may set w.verdict to a short sentence to win without killing anyone, and w.goesOn when more of them are on the way. */
export const over = w => !!w.verdict || !w.hero.alive || !w.goesOn && !w.ships.some(s => s.side === 1 && s.alive);

// ---------- flight: the game's own integrator ----------
export function integrate(s, thrust, strafe, yawIn, d, dt, ax = 0, ay = 0, cap = d.maxSpeed) {
  const sin = Math.sin(s.yaw), cos = Math.cos(s.yaw);
  const sp = Math.min(1, Math.hypot(s.vx, s.vy) / d.maxSpeed);
  const f = (thrust >= 0 ? d.fwd : d.rev) * thrust / d.mass;
  const l = (d.maxStrafe + (d.minStrafe - d.maxStrafe) * sp) * strafe / d.mass;
  const drag = 1 / (1 + d.linearDrag * dt);
  s.vx = s.vx * drag + (-sin * f + cos * l + ax) * dt;
  s.vy = s.vy * drag + (cos * f + sin * l + ay) * dt;
  const v = Math.hypot(s.vx, s.vy);
  if (v > cap) { s.vx *= cap / v; s.vy *= cap / v; }
  s.x += s.vx * dt; s.y += s.vy * dt;
  const maxR = d.maxYawRate * RAD;
  s.yawRate = clamp(s.yawRate / (1 + d.angularDrag * dt) + d.yawTorque / d.inertia * yawIn * dt, -maxR, maxR);
  s.yaw = wrap(s.yaw + s.yawRate * dt);
}
/** Yaw input that brings the nose to a heading, the game's braking-limited servo. */
export function aimYaw(s, heading, rate = 0, d = s.d) {
  const err = wrap(heading - s.yaw), a = d.yawTorque / d.inertia * 0.21;
  const approach = Math.min(Math.sqrt(2 * a * Math.abs(err)), 8 * Math.abs(err));
  const maxR = d.maxYawRate * RAD;
  const want = clamp(rate + Math.sign(err) * approach, -maxR, maxR);
  return clamp(d.inertia * (d.angularDrag * want + (want - s.yawRate) / 0.06) / d.yawTorque, -1, 1);
}
/** Point to shoot at so a bullet of this speed meets the target. */
export function lead(from, to, speed) {
  if (!speed) return { x: to.x, y: to.y };
  const rx = to.x - from.x, ry = to.y - from.y, vx = to.vx - from.vx, vy = to.vy - from.vy;
  let t = Math.hypot(rx, ry) / speed;
  for (let i = 0; i < 3; i++) t = Math.hypot(rx + vx * t, ry + vy * t) / speed;
  return { x: to.x + vx * t, y: to.y + vy * t };
}
/** The hero as this ship last saw them: its newest sighting older than its reaction delay, carried forward in a straight line for at most 1.5 s. `age` is how stale it is. */
export function perceive(w, s) {
  while (s.seen.length && w.t - s.seen[0].t >= s.aim.delay - 1e-9) s.known = s.seen.shift();
  const h = s.known ?? w.briefing, age = w.t - h.t, go = Math.min(age, 1.5);
  return { x: h.x + h.vx * go, y: h.y + h.vy * go, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate, age };
}

// ---------- combat ----------
export function hurt(w, s, dmg, by) {
  if (!s.alive || dmg <= 0) return;
  s.sinceHit = 0; s.taken += dmg;
  if (by) by.dealt += dmg;
  const a = Math.min(s.shield, dmg);
  s.shield -= a; s.hull -= dmg - a;
  w.events.push({ t: w.t, e: 'hit', id: s.id, by: by?.id ?? -1, dmg });
  if (s.hull <= 0) { s.alive = false; w.events.push({ t: w.t, e: 'kill', id: s.id, by: by?.id ?? -1, x: s.x, y: s.y });
    if (w.heals && by === w.hero && (w.heals === 'all' ? s.side !== 2 : s.side === 1)) by.hull = Math.min(by.d.hull, by.hull + (s.rank === 'minion' ? 10 : 40)); }
}
function tickGun(w, s) {
  const g = s.gun;
  g.wait = Math.max(0, g.wait - DT); g.sinceShot += DT;
  if (g.kind === 'heat' && g.sinceShot > g.delay) { g.heatNow = Math.max(0, g.heatNow - g.cool * DT); if (g.heatNow === 0) g.locked = false; }
  if (g.reloading > 0 && (g.reloading -= DT) <= 0) g.left = g.ammo;
  if (g.kind === 'rail') {
    if (g.charging > 0) {
      g.charging += DT;
      if (g.charging >= g.charge) {
        const n = nose(s), end = { x: s.x + n.x * g.range, y: s.y + n.y * g.range };
        let best = 1, hit = null;
        for (const o of w.ships) if (o.alive && o.side !== s.side && segHits(s.x, s.y, end.x, end.y, { x: o.x, y: o.y, r: o.d.radius })) { const f = dist(s, o) / g.range; if (f < best) { best = f; hit = o; } }
        if (hit && clearLine(w, s, hit)) hurt(w, hit, g.dmg, s);
        w.events.push({ t: w.t, e: 'beam', id: s.id, x: s.x, y: s.y, x2: s.x + n.x * g.range * best, y2: s.y + n.y * g.range * best });
        g.charging = 0; g.wait = g.rate;
      }
    } else if (s.cmd.fire && g.wait <= 0) { g.charging = DT; w.events.push({ t: w.t, e: 'charge', id: s.id }); }
    return;
  }
  if (!s.cmd.fire || g.wait > 0 || g.locked || g.reloading > 0) return;
  const a = s.yaw + (g.spread ? (s.rand() - 0.5) * g.spread * RAD : 0);
  const nx = -Math.sin(a), ny = Math.cos(a);
  w.shots.push({ id: w.shotId++, x: s.x + nx * s.d.radius, y: s.y + ny * s.d.radius, vx: nx * g.speed + s.vx, vy: ny * g.speed + s.vy, left: g.range / g.speed, dmg: g.dmg, by: s });
  g.wait = g.rate; g.sinceShot = 0; s.cloaked = false;
  if (g.kind === 'heat') { g.heatNow += g.heat; if (g.heatNow >= 100) { g.locked = true; w.events.push({ t: w.t, e: 'overheat', id: s.id }); } }
  else if (--g.left <= 0) g.reloading = g.reload;
}
/** Default trigger finger: points at the perceived lead point with the pilot's wander, fires when lined up, clear of rock and of friends. Sets cmd.yaw and cmd.fire. */
export function gunner(w, s, { hold = false, faceOnly = false } = {}) {
  const p = perceive(w, s), g = s.gun, A = s.aim;
  A.tracked = s.seesFoe ? A.tracked + DT : 0;
  A.wx += (-A.wx * DT / 0.5) + Math.sqrt(2 * DT / 0.5) * s.rand.gauss();
  const size = (A.start + (A.wander - A.start) * Math.min(1, A.tracked / A.tighten)) * A.loose * RAD;
  const L = lead(s, p, g.speed), head = headingOf(L.x - s.x, L.y - s.y) + A.wx * size;
  s.cmd.yaw = aimYaw(s, head);
  const D = dist(s, p), off = Math.abs(wrap(head - s.yaw)), n = nose(s);
  let ok = !hold && !faceOnly && s.seesFoe && D < g.range * 0.95 && off < Math.max(3 * RAD, Math.atan(1.6 / D));
  if (ok) for (const o of w.ships) if (o.alive && o.side === s.side && o !== s) {
    const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y;
    if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { ok = false; break; }
  }
  s.cmd.fire = ok || (g.kind === 'rail' && g.charging > 0);
}
/** Hook b to a with a rope. It pulls only when stretched past `len`, reels in, and snaps when overstretched, old, or dragged across a rock for 0.25 s. Defaults are the game's harpoon trawl. `slip` makes it a fishing reel: past that stretch it pays out line instead of snapping. */
export function tether(w, a, b, { len = dist(a, b), reel = 3.5, min = 9, stiffness = 5000, damping = 1800, maxForce = 14000, snap = 10, slip = Infinity, seconds = 6.5 } = {}) {
  const r = { a, b, len, reel, min, stiffness, damping, maxForce, snap, slip, left: seconds, pull: 0 };
  w.tethers.push(r); w.events.push({ t: w.t, e: 'hook', id: b.id, by: a.id }); return r;
}
function tetherForces(w) {
  for (const s of w.ships) s.pullX = s.pullY = 0;
  w.tethers = w.tethers.filter(r => {
    const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
    r.len = Math.max(r.min, r.len - r.reel * DT); r.left -= DT;
    if (L - r.len > r.slip) r.len = L - r.slip;
    r.rub = clearLine(w, r.a, r.b) ? 0 : (r.rub ?? 0) + DT;
    if (!r.a.alive || !r.b.alive || r.left <= 0 || L - r.len > r.snap || r.rub > 0.25) { w.events.push({ t: w.t, e: 'snap', id: r.b.id, by: r.a.id }); return false; }
    const nx = dx / L, ny = dy / L, sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
    r.pull = L > r.len ? clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce) : 0;
    r.a.pullX += nx * r.pull / r.a.d.mass; r.a.pullY += ny * r.pull / r.a.d.mass; r.b.pullX -= nx * r.pull / r.b.d.mass; r.b.pullY -= ny * r.pull / r.b.d.mass;
    return true;
  });
}
/** The Vanguard's keystone: a burst along (dx, dy) that lifts the speed cap for 0.4 s. */
export function dash(w, s, dx, dy) {
  if (s.dash > 0) return false;
  const L = Math.hypot(dx, dy) || 1, dv = 9000 / s.d.mass; s.vx += dx / L * dv; s.vy += dy / L * dv; s.dash = 5; s.surge = 0.4;
  w.events.push({ t: w.t, e: 'dash', id: s.id }); return true;
}

export function step(w) {
  const h = w.hero;
  tetherForces(w);
  for (const s of w.ships) if (s.alive) {
    const c = s.cmd;
    integrate(s, clamp(c.thrust, -1, 1), clamp(c.strafe, -1, 1), clamp(c.yaw, -1, 1), s.d, DT, s.pullX, s.pullY, s.surge > 0 ? s.d.maxSpeed * 1.7 : s.d.maxSpeed);
    s.surge = Math.max(0, s.surge - DT);
    s.dash = Math.max(0, s.dash - DT); s.sinceHit += DT;
    if (s.sinceHit > s.d.regenDelay) s.shield = Math.min(s.d.shield, s.shield + s.d.regenRate * DT);
    for (const k of rocksNear(w, s, s.d.radius)) {
      const dx = s.x - k.x, dy = s.y - k.y, L = Math.hypot(dx, dy) || 1e-6, nx = dx / L, ny = dy / L, pen = k.r + s.d.radius - L;
      if (pen <= 0) continue;
      s.x += nx * pen; s.y += ny * pen;
      const vn = s.vx * nx + s.vy * ny;
      if (vn < 0) { s.vx -= 1.4 * vn * nx; s.vy -= 1.4 * vn * ny; if (w.bump === 'game') hurt(w, s, knock(w, s, -1.2 * vn), null); else if (vn < -4) hurt(w, s, Math.min(30, 0.06 * vn * vn), null); }
    }
  }
  for (let i = 0; i < w.ships.length; i++) for (let j = i + 1; j < w.ships.length; j++) {
    const a = w.ships[i], b = w.ships[j]; if (!a.alive || !b.alive) continue;
    const dx = b.x - a.x, dy = b.y - a.y, L = Math.hypot(dx, dy) || 1e-6, pen = a.d.radius + b.d.radius - L; if (pen <= 0) continue;
    const nx = dx / L, ny = dy / L, M = a.d.mass + b.d.mass, vn = (b.vx - a.vx) * nx + (b.vy - a.vy) * ny;
    a.x -= nx * pen * b.d.mass / M; a.y -= ny * pen * b.d.mass / M; b.x += nx * pen * a.d.mass / M; b.y += ny * pen * a.d.mass / M;
    if (vn < 0) { const J = -1.3 * vn * a.d.mass * b.d.mass / M; a.vx -= J / a.d.mass * nx; a.vy -= J / a.d.mass * ny; b.vx += J / b.d.mass * nx; b.vy += J / b.d.mass * ny;
      if (w.bump === 'game') { if (w.wrecks === 'rock' && (a.side === 2) !== (b.side === 2)) { hurt(w, a, knock(w, a, J / a.d.mass), b); hurt(w, b, knock(w, b, J / b.d.mass), a); } }
      else if (vn < -4) { const e = Math.min(30, 0.05 * vn * vn); hurt(w, a, e * 2 * b.d.mass / M, b); hurt(w, b, e * 2 * a.d.mass / M, a); } }
  }
  for (const s of w.ships) if (s.alive) tickGun(w, s);
  const keep = [];
  for (const b of w.shots) {
    const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT; let gone = (b.left -= DT) <= 0;
    if (!gone) for (const o of w.ships) if (o.alive && o.side !== b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { hurt(w, o, b.dmg, b.by); gone = true; break; }
    if (!gone && w.friends === 'game') for (const o of w.ships) if (o.alive && o !== b.by && o.side === b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { hurt(w, o, b.dmg, b.by); gone = true; break; }
    if (!gone && w.hullsStopShots) for (const o of w.ships) if (o.alive && o !== b.by && o.side === b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { gone = true; w.events.push({ t: w.t, e: 'block', id: o.id, by: b.by.id }); break; }
    if (!gone) for (const k of rocksNear(w, { x: x2, y: y2 }, 1)) if (segHits(b.x, b.y, x2, y2, k)) { gone = true; break; }
    b.x = x2; b.y = y2; if (!gone) keep.push(b);
  }
  w.shots = keep;
  for (const s of w.ships) if (s.side === 1 && s.alive) {
    if ((w.tick + s.id) % 5 === 0) s.seesFoe = !h.cloaked && dist(s, h) < SIGHT && clearLine(w, s, h);
    if (s.seesFoe) s.seen.push({ t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate });
  }
  w.t += DT; w.tick++;
}

// ---------- planner: the same shape as the game's sampling MPC, with any cost you like ----------
/** solve(world, ship, cost) returns {thrust, strafe, yaw, path}. cost(s, k, t, u) scores predicted state s at step k; the last step counts `terminal` times. */
export function makePlanner({ samples = 48, steps = 10, dt = 0.17, knots = 3, noise = 0.6, terminal = 4, freeYaw = false } = {}) {
  let best = null; const N = 3 * knots;
  const at = (u, k, c) => { const f = k / (steps - 1) * (knots - 1), i = Math.min(knots - 2, Math.floor(f)), r = f - i; return u[i * 3 + c] * (1 - r) + u[(i + 1) * 3 + c] * r; };
  const s = { x: 0, y: 0, vx: 0, vy: 0, yaw: 0, yawRate: 0 }, u = { thrust: 0, strafe: 0, yaw: 0 };
  const roll = (ship, tape, cost, face, path) => {
    s.x = ship.x; s.y = ship.y; s.vx = ship.vx; s.vy = ship.vy; s.yaw = ship.yaw; s.yawRate = ship.yawRate;
    let J = 0;
    for (let k = 0; k < steps; k++) {
      u.thrust = clamp(at(tape, k, 0), -1, 1); u.strafe = clamp(at(tape, k, 1), -1, 1);
      // Half steps for yaw keep the servo stable at a coarse rollout step.
      for (let h = 0; h < 2; h++) { u.yaw = face ? aimYaw(s, face(s, (k + h / 2) * dt), 0, ship.d) : clamp(at(tape, k, 2), -1, 1); integrate(s, u.thrust, u.strafe, u.yaw, ship.d, dt / 2); }
      J += cost(s, k, (k + 1) * dt, u) * (k === steps - 1 ? terminal : 1);
      if (path) path.push({ x: s.x, y: s.y, vx: s.vx, vy: s.vy });
    }
    return J;
  };
  return { steps, dt,
    /** face(s, t) gives the heading the nose will hold in the prediction; leave it out with freeYaw to plan yaw too. */
    solve(w, ship, cost, face) {
      const tapes = [];
      if (best) tapes.push(best);
      tapes.push(new Float64Array(N));
      for (const [a, b] of [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [1, -1]]) { const t = new Float64Array(N); for (let i = 0; i < knots; i++) { t[i * 3] = a; t[i * 3 + 1] = b; } tapes.push(t); }
      let J = Infinity, win = null;
      const test = t => { const c = roll(ship, t, cost, freeYaw ? null : face); if (c < J) { J = c; win = t; } };
      tapes.forEach(test);
      while (tapes.length < samples) { const base = win, t = new Float64Array(N); for (let i = 0; i < N; i++) t[i] = clamp(base[i] + noise * ship.rand.gauss(), -1.2, 1.2); tapes.push(t); test(t); }
      best = win; const path = []; roll(ship, win, cost, freeYaw ? null : face, path);
      return { thrust: clamp(win[0], -1, 1), strafe: clamp(win[1], -1, 1), yaw: clamp(win[2], -1, 1), path, cost: J };
    } };
}
/** Cost of flying into rock or wingmen, for use inside your own cost. rocks: rocksNear(w, ship, 40). mates: [{path}] of shared plans. */
export function safety(s, k, ship, rocks, mates) {
  let c = 0;
  for (const r of rocks) { const g = Math.hypot(s.x - r.x, s.y - r.y) - r.r - ship.d.radius; if (g < 0.3) c += 400; else if (g < 3.5) c += 6 * (3.5 - g) / 3.5; }
  for (const m of mates) { const p = m.path?.[k]; if (!p) continue; const g = Math.hypot(s.x - p.x, s.y - p.y); if (g < 2.4) c += 200; else if (g < 5) c += 4 * (5 - g) / 2.6; }
  return c;
}

// ---------- running a fight ----------
/** brain.act(w, team) and bot.act(w, hero) set each ship's cmd every tick. */
export function fight({ world, brain, bot, seconds = 90, trace = 0 }) {
  const w = world, frames = [];
  while (w.t < seconds && !over(w)) {
    bot.act(w, w.hero); brain.act(w, foes(w)); step(w);
    if (trace && w.tick % trace === 0) frames.push({ t: +w.t.toFixed(2), s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0] : null) });
  }
  const h = w.hero;
  return { won: h.alive && over(w) && !w.verdict, verdict: w.verdict ?? null, died: !h.alive, t: +w.t.toFixed(2), taken: +h.taken.toFixed(1), dealt: +h.dealt.toFixed(1), kills: w.ships.filter(s => s.side === 1 && !s.alive).length, enemies: w.ships.length - 1, frames, events: w.events };
}
