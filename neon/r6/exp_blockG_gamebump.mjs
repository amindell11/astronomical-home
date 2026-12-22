// Round 6 Held-Out Block G (fresh seeds 627001..628032):
// Re-tests Round 6 headline rows on post-wreck-avoidance Shoal under real-game bump & heal rules:
//   bump: 'game', heals: 'all', with BOTH wrecks: 'soft' AND wrecks: 'rock'.
// Records exact death & damage attribution (gun, rock, wreck, hull) on every ship and player.
// Parts:
//   g1_soft  : 3-stop & Sit jobs (627001..627048, n=48), game + soft wrecks (shoal_r6 + shoal_r5_nohelp)
//   g1_rock  : 3-stop & Sit jobs (627001..627048, n=48), game + rock wrecks (shoal_r6)
//   g2_1v4   : 1v4 headlines + 5s clock trigger (627501..627548, n=48) + Q1 Trawl (628001..628032, n=32), soft & rock
import fs from 'node:fs';
import {
  createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw,
  wrap, rocksNear, clearLine, tether, makePlanner, safety, hurt, dash
} from '../../petri/core.mjs';
import ablateR5 from '../../lead/neon5/shoal_ablate.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import { getR5Player, flyTo } from '../r5_harness.mjs';
import { TRAWL, trawlHook, trawlThrow, applyTrawlDrag } from './trawl_util.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { newcombe, pct, mean, median } from './stats.mjs';

const HANDS = { best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 } };
const brush = (P, every) => every ? { act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } } : P;
const knock = (w, s, dv) => { const d = Math.max(0, dv - 5) * 3; return s === w.hero ? Math.min(40, d) : d; };

const SEEDS_G1 = Array.from({ length: 48 }, (_, i) => 627001 + i);
const SEEDS_G2 = Array.from({ length: 48 }, (_, i) => 627501 + i);
const SEEDS_Q1 = Array.from({ length: 32 }, (_, i) => 628001 + i);

const free = (w, s, g = 4) => {
  for (const k of rocksNear(w, s, 3)) {
    const L = dist(s, k) || 1;
    s.x = k.x + (s.x - k.x) / L * (k.r + g);
    s.y = k.y + (s.y - k.y) / L * (k.r + g);
  }
  return s;
};

function classifyHit(w, e, hulls, looseRocks) {
  if (e.by < 0) return 'rock';
  if (looseRocks?.some(r => r.id === e.by)) return 'rock';
  if (hulls?.some(c => c.id === e.by)) return 'wreck';
  const a = w.ships.find(s => s.id === e.by);
  const q = w.ships.find(s => s.id === e.id);
  if (!a) return 'wreck';
  if (a.side === 2) return 'wreck';
  if (q && a.side === q.side) return 'hull';
  const gunMatch = Math.abs(e.dmg - a.gun.dmg) < 1e-5 || (a.welds ?? []).some(wld => Math.abs(e.dmg - wld.gun.dmg) < 1e-5);
  return gunMatch ? 'gun' : 'hull';
}

function summarizeCauses(w, hulls, looseRocks) {
  const heroDmg = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const foeDead = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const lastBy = new Map();
  let heroGunHits = 0;
  for (const e of w.events) {
    if (e.e !== 'hit') continue;
    const cause = classifyHit(w, e, hulls, looseRocks);
    lastBy.set(e.id, cause);
    if (e.id === 0) heroDmg[cause] += e.dmg;
    if (e.by === 0 && e.id > 0 && cause === 'gun') heroGunHits++;
  }
  const heroDeathCause = !w.hero.alive ? (lastBy.get(0) ?? 'unknown') : null;
  for (const s of w.ships) {
    if (s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage') {
      const c = lastBy.get(s.id) ?? 'gun';
      foeDead[c] = (foeDead[c] ?? 0) + 1;
    }
  }
  return { heroDmg, heroDeathCause, foeDead, heroGunHits };
}

function makeScene(seed, mkBrain, jobKind, wrecksMode, withRocks = false) {
  const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: wrecksMode, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = rng(seed * 4099 + 5), h = w.hero;
  h.gun.dmg *= 0.5; w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
  w.ships.filter(s => s.side === 1).forEach(s => {
    const b = r() * 6.283, R = 8 + 24 * r();
    s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283;
    s.known = null; s.seen.length = 0; free(w, s);
  });
  h.x = 900; h.y = 900;
  const b = mkBrain();
  b.act(w, foes(w));
  const st = b.stats();
  const C = { x: st.pile.x, y: st.pile.y };
  let hulls;
  if (withRocks) {
    const RKS = st.hulls.filter(c => !c.armed).map((c, i) => ({
      id: 950 + i, side: 2, rank: 'rock', alive: true, dealt: 0,
      x: c.x, y: c.y, vx: 0, vy: 0, yaw: c.yaw, yawRate: 0,
      d: { mass: 215, radius: 1.12, linearDrag: 0.40, maxSpeed: 32 }, pullX: 0, pullY: 0,
    }));
    w._looseRocks = RKS;
    hulls = () => RKS;
  } else {
    hulls = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
  }
  w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
  const a = r() * 6.283;
  h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
  const a0 = a + Math.PI;
  const stops3 = [0.9, 3.14, -0.9].map((d, i) => free(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
  const stops = jobKind === 'sit' ? [free(w, { x: C.x + Math.cos(a + 1.57) * 6, y: C.y + Math.sin(a + 1.57) * 6, got: 0 }, 5)] : stops3;
  const need = jobKind === 'sit' ? 8 : 3;
  const J = {
    stops, i: 0, done: false,
    tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= need) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; },
    goal: (_, q) => { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; },
  };
  let due = 16, n = 0;
  const land = () => {
    if (w.t < due) return;
    if (foes(w).length > 3) { due = w.t + 1; return; }
    due = w.t + 16; n++; const q = r() * 6.283;
    for (let i = 0; i < 2; i++) {
      const g = q + (i - 0.5) * 8 / 55, rk = i === 0 && n % 3 === 0 ? 'rival' : 'minion';
      const s = makeShip(w, 100 + n * 2 + i, 1, rk, ...FACTIONS.shoal[rk], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g)));
      free(w, s); w.ships.push(s);
    }
  };
  return { w, b, C, J, hulls, land, guarded: stops3 };
}

function holster(S) {
  const plan = makePlanner({ samples: 40 }); let o = { thrust: 0, strafe: 0 };
  return {
    act(w, h) {
      const G = S.J.goal(w, h), P = [...S.guarded, S.C]; let hd = 0, top = -1;
      for (let i = 0; i < 16; i++) {
        const a = i * 0.3927;
        const m = Math.min(...P.map(p => Math.abs(wrap(headingOf(p.x - h.x, p.y - h.y) - a)))) - 0.15 * Math.abs(wrap(a - h.yaw));
        if (m > top) { top = m; hd = a; }
      }
      if (w.tick % 5 === 0) {
        const R = rocksNear(w, h, 40);
        o = plan.solve(w, h, (q, k) => {
          const D = Math.hypot(q.x - G.x, q.y - G.y);
          return safety(q, k, h, R, []) + 0.22 * D + (G.stop ? 0.12 * Math.hypot(q.vx, q.vy) * Math.max(0, 1 - D / 12) : 0);
        }, () => hd);
      }
      h.cmd = { ...o, yaw: aimYaw(h, hd), fire: false };
    },
  };
}

function thrower(S, inner) {
  let ammo = 3, load = 0, T = null, at = 0;
  return {
    act(w, h) {
      inner.act(w, h);
      if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; }
      if (T) {
        if (!w.tethers.includes(T)) T = null;
        else if (w.t - at > 0.5) {
          const G = S.J.goal(w, h), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1;
          const v = webThrow(c, h, { x: c.x + x / L * 50, y: c.y + y / L * 50 });
          c.vx += v.x; c.vy += v.y;
          w.tethers = w.tethers.filter(q => q !== T);
          S.thrown = (S.thrown ?? 0) + 1; T = null;
        }
        return;
      }
      if (!ammo || S.J.i >= S.J.stops.length) return;
      const c = S.hulls().filter(c => dist(c, h) < 25 && clearLine(w, h, c) && !w.tethers.some(q => q.b === c)).sort((p, q) => dist(p, h) - dist(q, h))[0];
      if (!c) return;
      T = tether(w, h, c); at = w.t; ammo--;
    },
  };
}

function fighter(S, hands) {
  const g = ring26(S.w, { hands }), j = worker(S.J.goal, {});
  return { act(w, h) { (foes(w).some(f => dist(f, h) < 60) ? g : j).act(w, h); } };
}

function tickLooseRocks(w) {
  if (!w._looseRocks) return;
  const DT = 0.02, drag = 1 / (1 + 0.40 * DT);
  if (w.shots.length) {
    w.shots = w.shots.filter(b => {
      const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT;
      for (const rk of w._looseRocks) {
        const dx = x2 - b.x, dy = y2 - b.y, fx = b.x - rk.x, fy = b.y - rk.y, a = dx * dx + dy * dy;
        const r = rk.d.radius + 0.35;
        if (a < 1e-12) { if (fx * fx + fy * fy <= r * r) return false; continue; }
        const t = Math.max(0, Math.min(1, -(fx * dx + fy * dy) / a));
        if ((fx + dx * t) ** 2 + (fy + dy * t) ** 2 <= r * r) return false;
      }
      return true;
    });
  }
  for (const rk of w._looseRocks) { rk.pullX = 0; rk.pullY = 0; }
  for (const r of w.tethers) {
    if (r.b.rank !== 'rock' || !r.a.alive) continue;
    const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
    if (L > r.len) {
      const nx = dx / L, ny = dy / L, sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
      const pull = Math.max(0, Math.min(r.maxForce, r.stiffness * (L - r.len) + r.damping * sep));
      r.b.pullX -= nx * pull / r.b.d.mass; r.b.pullY -= ny * pull / r.b.d.mass;
    }
  }
  for (const rk of w._looseRocks) {
    rk.vx = rk.vx * drag + rk.pullX * DT; rk.vy = rk.vy * drag + rk.pullY * DT;
    const sp = Math.hypot(rk.vx, rk.vy);
    if (sp > rk.d.maxSpeed) { rk.vx *= rk.d.maxSpeed / sp; rk.vy *= rk.d.maxSpeed / sp; }
    rk.x += rk.vx * DT; rk.y += rk.vy * DT;
    // Match exact wreck collision physics (soft vs rock) so throw vs throw_rock isolates wanting hulls!
    for (const sh of w.ships) {
      if (!sh.alive || sh.side === 2) continue;
      const dx = rk.x - sh.x, dy = rk.y - sh.y, L = Math.hypot(dx, dy) || 1e-6, pen = sh.d.radius + rk.d.radius - L;
      if (pen <= 0) continue;
      const nx = dx / L, ny = dy / L, M = sh.d.mass + rk.d.mass, vn = (rk.vx - sh.vx) * nx + (rk.vy - sh.vy) * ny;
      sh.x -= nx * pen * rk.d.mass / M; sh.y -= ny * pen * rk.d.mass / M;
      rk.x += nx * pen * sh.d.mass / M; rk.y += ny * pen * sh.d.mass / M;
      if (vn < 0) {
        const J = -1.3 * vn * sh.d.mass * rk.d.mass / M;
        sh.vx -= (J / sh.d.mass) * nx; sh.vy -= (J / sh.d.mass) * ny;
        rk.vx += (J / rk.d.mass) * nx; rk.vy += (J / rk.d.mass) * ny;
        if (w.bump === 'game' && w.wrecks === 'rock') hurt(w, sh, knock(w, sh, J / sh.d.mass), rk);
      }
    }
  }
}

function runJobCell(seeds, mkBrain, jobKind, pilName, wrecksMode) {
  let ok = 0, dead = 0;
  const hDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const fDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const hDmgBy = { gun: [], rock: [], wreck: [], hull: [] };
  const hullsLeft = [], dmgs = [], ts = [], thrown = [], hpm = [], kpm = [];
  for (const seed of seeds) {
    const isRock = pilName === 'throw_rock';
    const S = makeScene(seed, mkBrain, jobKind, wrecksMode, isRock), { w, b, J } = S;
    if (pilName === 'behind_best10') w.hero.gun.dmg *= 2;
    const raw = (pilName === 'throw' || isRock) ? thrower(S, worker(J.goal, {}))
      : pilName === 'noseaway' ? holster(S)
        : pilName === 'behind_best10' ? fighter(S, HANDS.best10)
          : worker(J.goal, {});
    const p = pilName === 'behind_best10' ? brush(late(raw), 5) : late(raw);
    while (w.t < 150 && w.hero.alive) {
      S.land(); p.act(w, w.hero); b.act(w, foes(w)); tickLooseRocks(w); step(w);
      if (J.tick()) break;
    }
    const mins = Math.max(0.05, w.t / 60);
    const causes = summarizeCauses(w, b.stats().hulls, w._looseRocks);
    const kills = Object.values(causes.foeDead).reduce((a, v) => a + v, 0);
    if (J.done && w.hero.alive) ok++;
    if (!w.hero.alive) { dead++; hDeath[causes.heroDeathCause] = (hDeath[causes.heroDeathCause] ?? 0) + 1; }
    for (const k of ['gun', 'rock', 'wreck', 'hull']) {
      fDeath[k] += causes.foeDead[k] ?? 0;
      hDmgBy[k].push(causes.heroDmg[k]);
    }
    hullsLeft.push(w.hero.alive ? w.hero.hull : 0);
    dmgs.push(w.hero.taken); ts.push(w.t); thrown.push(S.thrown ?? 0);
    hpm.push(causes.heroGunHits / mins); kpm.push(kills / mins);
  }
  const n = seeds.length;
  return {
    n, ok, okPct: pct(ok, n), dead, deadPct: pct(dead, n),
    hullLeft: mean(hullsLeft), dmg: mean(dmgs),
    dmgBy: { gun: mean(hDmgBy.gun), rock: mean(hDmgBy.rock), wreck: mean(hDmgBy.wreck), hull: mean(hDmgBy.hull) },
    heroDeathsBy: hDeath, foeDeathsBy: fDeath,
    sec: mean(ts), thrown: mean(thrown), hitsPerMin: mean(hpm), killsPerMin: mean(kpm),
  };
}

function run1v4Cell(seeds, pilName, wrecksMode, dur = 90) {
  let clr = 0, bank = 0, unf = 0, died = 0, hit = 0, farTicks = 0, totTicks = 0, totGunHits = 0, totKills = 0, totSec = 0;
  const hDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const fDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const hDmgBy = { gun: [], rock: [], wreck: [], hull: [] };
  const dmgs = [], ts = [], sorts = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: wrecksMode, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {});
    const p = pilName === 'flank_best10' ? brush(late(ring26(w, { hands: HANDS.best10 })), 5)
      : pilName === 'kite49_best10' ? brush(late(ring26(w, { R: 49, clear: 44, side: 'front', pull: 0, hands: HANDS.best10 })), 5)
        : getR5Player(pilName, b);
    while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      const F = foes(w);
      if (F.length && w.tick % 10 === 0) {
        totTicks++;
        if (Math.min(...F.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
    }
    const st = b.stats();
    const causes = summarizeCauses(w, st.hulls, null);
    const k = Object.values(causes.foeDead).reduce((a, v) => a + v, 0);
    dmgs.push(w.hero.taken); ts.push(w.t); sorts.push(st.sortedDerelicts ?? 0);
    totGunHits += causes.heroGunHits; totKills += k; totSec += w.t;
    for (const key of ['gun', 'rock', 'wreck', 'hull']) { fDeath[key] += causes.foeDead[key] ?? 0; hDmgBy[key].push(causes.heroDmg[key]); }
    if (w.hero.taken > 0) hit++;
    if (!w.hero.alive) { died++; hDeath[causes.heroDeathCause] = (hDeath[causes.heroDeathCause] ?? 0) + 1; }
    else if (foes(w).length) unf++;
    else if ((st.bankedShips ?? 0) > 0) bank++;
    else clr++;
  }
  const n = seeds.length, totMin = Math.max(0.05, totSec / 60);
  return {
    n, clr, clrPct: pct(clr, n), bank, bankPct: pct(bank, n), unf, unfPct: pct(unf, n),
    died, diedPct: pct(died, n), alivePct: pct(n - died, n), hit, hitPct: pct(hit, n),
    dmg: mean(dmgs), dmgBy: { gun: mean(hDmgBy.gun), rock: mean(hDmgBy.rock), wreck: mean(hDmgBy.wreck), hull: mean(hDmgBy.hull) },
    heroDeathsBy: hDeath, foeDeathsBy: fDeath, farPct: pct(farTicks, totTicks || 1), sec: mean(ts),
    hitsPerMin: +(totGunHits / totMin).toFixed(1), killsPerMin: +(totKills / totMin).toFixed(2), sort: mean(sorts),
  };
}

function runClock5s(seeds, wrecksMode) {
  let hit = 0, gunHit = 0, shot = 0, died = 0;
  const nose30 = [], fDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  for (let i = 0; i < seeds.length; i++) {
    const seed = seeds[i];
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: wrecksMode, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
    const b = shoalR6('shoal', {});
    const h = w.hero;
    h.x = 400; h.y = 400; h.vx = 0; h.vy = 0;
    w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const C = b.stats().pile;
    const ang = (i * 2.39996) % (2 * Math.PI), ux = Math.cos(ang), uy = Math.sin(ang);
    h.x = C.x + ux * 65; h.y = C.y + uy * 65; h.vx = 0; h.vy = 0; h.yaw = headingOf(-ux, -uy);
    free(w, h, 4); h.taken = 0;
    const plan = makePlanner({ samples: 32 }); let out = { thrust: 0, strafe: 0 };
    const t0 = w.t; let got30 = false, e0 = w.events.length, tookGun = false;
    while (w.t - t0 < 30 && h.alive) {
      const el = w.t - t0, leaving = el >= 5.0;
      const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
      const want = leaving ? { x: ux * 20, y: uy * 20 } : (m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 });
      if (w.tick % 5 === 0) {
        const R = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(want.x || ux, want.y || uy));
      }
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
      b.act(w, foes(w)); step(w);
      if (!got30 && dist(h, C) <= 32) {
        got30 = true;
        const F = foes(w);
        if (F.length) nose30.push(mean(F.map(s => Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI)));
      }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.id === 0 && classifyHit(w, e, b.stats().hulls, null) === 'gun') { shot++; tookGun = true; }
      }
    }
    const causes = summarizeCauses(w, b.stats().hulls, null);
    for (const k of ['gun', 'rock', 'wreck', 'hull']) fDeath[k] += causes.foeDead[k] ?? 0;
    if (h.taken > 0) hit++;
    if (tookGun) gunHit++;
    if (!h.alive) died++;
  }
  return { n: seeds.length, hit, hitPct: pct(hit, seeds.length), gunHit, gunHitPct: pct(gunHit, seeds.length), shotEvents: shot, died, medNose30Deg: median(nose30), foeDeathsBy: fDeath };
}

function runQ1Trawl(seeds, mode, wrecksMode) {
  let esc = 0, alive = 0;
  const dmgs = [], hDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 }, fDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: wrecksMode, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {});
    const h = w.hero;
    let phase = 'hook', tow = null, hookT = 0;
    while (w.t < 42 && h.alive) {
      const st = b.stats(), P = st.pile;
      if (tow && !w.tethers.includes(tow)) { tow = null; if (phase === 'tow') phase = 'flee'; }
      const ang = P ? Math.atan2(P.y, P.x) : 0;
      const ax = (P?.x ?? 0) - Math.cos(ang) * 145, ay = (P?.y ?? 0) - Math.sin(ang) * 145;
      if (phase === 'hook') {
        const tgt = st.hulls.filter(c => c.alive && !c.armed && !w.tethers.some(r => r.b === c)).sort((a, q) => dist(h, a) - dist(h, q))[0];
        if (tgt) {
          flyTo(w, h, tgt.x, tgt.y, 18);
          if (dist(h, tgt) <= 22 && clearLine(w, h, tgt)) { tow = trawlHook(w, h, tgt); hookT = w.t; phase = 'tow'; }
        } else flyTo(w, h, ax, ay, 20);
      } else if (phase === 'tow') {
        flyTo(w, h, ax, ay, 20);
        const c = tow.b;
        const pulledOut = P && dist(c, P) >= P.r + 22;
        if (mode === 'throw_past' && pulledOut) {
          trawlThrow(w, tow, { x: P.x + Math.cos(ang) * 45, y: P.y + Math.sin(ang) * 45 });
          if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y);
          tow = null; phase = 'flee';
        } else if (mode === 'throw_back' && pulledOut) {
          trawlThrow(w, tow, { x: P.x, y: P.y });
          if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y);
          tow = null; phase = 'flee';
        } else if (mode === 'hold_steal' && !tow) {
          const tgt = st.hulls.filter(x => x.alive && !x.armed && dist(h, x) < 26).sort((a, q) => dist(h, a) - dist(h, q))[0];
          if (tgt) tow = trawlHook(w, h, tgt);
        }
      } else {
        flyTo(w, h, ax, ay, 22);
      }
      h.cmd.fire = false;
      applyTrawlDrag(w); b.act(w, foes(w)); step(w);
    }
    const causes = summarizeCauses(w, b.stats().hulls, null);
    for (const k of ['gun', 'rock', 'wreck', 'hull']) fDeath[k] += causes.foeDead[k] ?? 0;
    if (h.alive) alive++; else hDeath[causes.heroDeathCause] = (hDeath[causes.heroDeathCause] ?? 0) + 1;
    const F = foes(w), minD = F.length ? Math.min(...F.map(s => dist(s, h))) : 999;
    if (h.alive && minD >= 65) esc++;
    dmgs.push(h.taken);
  }
  return { n: seeds.length, esc, escPct: pct(esc, seeds.length), alivePct: pct(alive, seeds.length), dmg: mean(dmgs), heroDeathsBy: hDeath, foeDeathsBy: fDeath };
}

const part = process.argv[2] ?? 'g1_soft';
const out = { part, results: {} };

if (part === 'g1_soft' || part === 'g1_rock') {
  const wm = part === 'g1_soft' ? 'soft' : 'rock';
  console.log(`=== Held-Out Block G1 (${part}: bump=game, heals=all, wrecks=${wm}, seeds 627001..627048, n=48) ===`);
  const arms = part === 'g1_soft'
    ? [['shoal_r6', () => shoalR6('shoal', {})], ['shoal_r5_nohelp', () => ablateR5('shoal', { noHelp: true })]]
    : [['shoal_r6', () => shoalR6('shoal', {})]];
  for (const [armName, mk] of arms) {
    out.results[armName] = {};
    for (const job of ['3stop', 'sit']) {
      out.results[armName][job] = {};
      for (const pil of ['burn', 'throw', 'throw_rock', 'noseaway', 'behind_best10']) {
        if (armName !== 'shoal_r6' && (pil === 'throw_rock' || pil === 'behind_best10')) continue;
        if (job === 'sit' && !['burn', 'throw', 'throw_rock'].includes(pil)) continue;
        const r = runJobCell(SEEDS_G1, mk, job, pil, wm);
        out.results[armName][job][pil] = r;
        console.log(`${armName.padEnd(16)} ${job.padEnd(6)} ${pil.padEnd(13)} ok=${String(r.okPct).padStart(5)}% (${r.ok}/48) hull=${String(r.hullLeft).padStart(5)} dmg=${r.dmg} [g:${r.dmgBy.gun} r:${r.dmgBy.rock} w:${r.dmgBy.wreck} h:${r.dmgBy.hull}] hDead=${JSON.stringify(r.heroDeathsBy)} fDead=${JSON.stringify(r.foeDeathsBy)} h/m=${r.hitsPerMin} k/m=${r.killsPerMin}`);
      }
    }
  }
  const r6 = out.results.shoal_r6;
  console.log('3stop throw vs burn CI      :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].burn.ok, 48));
  console.log('3stop throw vs throw_rock CI:', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].throw_rock.ok, 48));
  console.log('3stop throw vs noseaway CI  :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].noseaway.ok, 48));
  console.log('sit   throw vs burn CI      :', newcombe(r6.sit.throw.ok, 48, r6.sit.burn.ok, 48));
  console.log('sit   throw vs throw_rock CI:', newcombe(r6.sit.throw.ok, 48, r6.sit.throw_rock.ok, 48));
}

if (part === 'g2_1v4') {
  console.log('=== Held-Out Block G2 (bump=game, heals=all, soft & rock: 627501..627548 + Q1 628001..628032) ===');
  for (const wm of ['soft', 'rock']) {
    out.results[wm] = { v4: {}, q1: {} };
    out.results[wm].clock5s = runClock5s(SEEDS_G2, wm);
    console.log(`clock5s (${wm})`, JSON.stringify(out.results[wm].clock5s));
    for (const [pil, dur] of [['kite49', 90], ['kite49_best10', 90], ['flank_best10', 90], ['quiet_pass', 35], ['shove_help', 35]]) {
      const r = run1v4Cell(SEEDS_G2, pil, wm, dur);
      out.results[wm].v4[pil] = r;
      console.log(`1v4 (${wm}) ${pil.padEnd(14)} clr=${r.clrPct}% bank=${r.bankPct}% unf=${r.unfPct}% alive=${r.alivePct}% dmg=${r.dmg} [g:${r.dmgBy.gun} r:${r.dmgBy.rock} w:${r.dmgBy.wreck} h:${r.dmgBy.hull}] >60u=${r.farPct}% h/m=${r.hitsPerMin} k/m=${r.killsPerMin} fDead=${JSON.stringify(r.foeDeathsBy)}`);
    }
    for (const mode of ['throw_past', 'throw_back', 'timeout_drop']) {
      const r = runQ1Trawl(SEEDS_Q1, mode, wm);
      out.results[wm].q1[mode] = r;
      console.log(`Q1  (${wm}) ${mode.padEnd(14)} esc=${r.escPct}% alive=${r.alivePct}% dmg=${r.dmg} hDead=${JSON.stringify(r.heroDeathsBy)} fDead=${JSON.stringify(r.foeDeathsBy)}`);
    }
  }
}

fs.writeFileSync(new URL(`./blockG_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
console.log(`Saved blockG_${part}.json`);
