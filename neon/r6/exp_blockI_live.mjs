// Round 6 Held-Out Block I (fresh seeds 628501..628548 jobs, 628601..628648 clock5s & 1v4; bump=game, heals=all, wrecks=soft):
// Tests "a hull is only mine if I live to bring it home" (one line inside H(q), no fear score)
// against as_is (live=false) and backward-nose control (live='wrong'), with Opus best10+ / typical+ full-gun hands.
//
// PRE-REGISTERED BARS (written before running on 628501..628648):
//  (a) live lowers best10+ 3-stop completion vs as_is AND vs wrong (backward nose), both 95% CIs clear of 0 (bar: >= 15 pts).
//  (b) live does not break throw (CI vs as_is not wholly below 0) and keeps clock5s <= 5/48 (0 shots).
//  (c) against live Shoal, throw beats best10+ with 95% CI clear of 0.
import fs from 'node:fs';
import {
  createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw,
  wrap, rocksNear, clearLine, tether, makePlanner, safety
} from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import { getR5Player } from '../r5_harness.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { newcombe, pct, mean, median } from './stats.mjs';

const SEEDS_JOB = Array.from({ length: 48 }, (_, i) => 628501 + i);
const SEEDS_V4 = Array.from({ length: 48 }, (_, i) => 628601 + i);
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => every ? { act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } } : P;
const free = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };

function classifyHit(w, e, hulls) {
  if (e.by < 0) return 'rock';
  if (hulls?.some(c => c.id === e.by)) return 'wreck';
  const a = w.ships.find(s => s.id === e.by);
  const q = w.ships.find(s => s.id === e.id);
  if (!a || a.side === 2) return 'wreck';
  if (q && a.side === q.side) return 'hull';
  const gunMatch = Math.abs(e.dmg - a.gun.dmg) < 1e-5 || (a.welds ?? []).some(wld => Math.abs(e.dmg - wld.gun.dmg) < 1e-5);
  return gunMatch ? 'gun' : 'hull';
}

function summarizeCauses(w, hulls) {
  const heroDmg = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const foeDead = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const lastBy = new Map();
  let heroGunHits = 0;
  for (const e of w.events) {
    if (e.e !== 'hit') continue;
    const cause = classifyHit(w, e, hulls);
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

function runJobCell(seeds, liveMode, pilName) {
  let ok = 0, dead = 0, timeout = 0, noseN = 0, noseDegSum = 0, farN = 0, totN = 0;
  const dmgs = [], hulls = [], hms = [], kms = [];
  const dmgBy = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const hDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };
  const fDeath = { gun: 0, rock: 0, wreck: 0, hull: 0 };

  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = rng(seed * 4099 + 5), h = w.hero;
    // Full game gun damage (24) on all pilots.
    w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
    w.ships.filter(s => s.side === 1).forEach(s => { const b = r() * 6.283, R = 8 + 24 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; free(w, s); });
    h.x = 900; h.y = 900;
    const b = shoalR6('shoal', { live: liveMode });
    b.act(w, foes(w));
    const C = { x: b.stats().pile.x, y: b.stats().pile.y };
    const getH = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
    w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
    const a = r() * 6.283; h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
    const a0 = a + Math.PI, stops = [0.9, 3.14, -0.9].map((d, i) => free(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
    const J = {
      stops, i: 0, done: false,
      tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; },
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
    let pil;
    if (pilName === 'best10+' || pilName === 'typical+') {
      const g = ring26(w, { hands: HANDS[pilName.replace('+', '')] }), j = worker(J.goal, {});
      pil = brush(late({ act(w2, h2) { (foes(w2).some(f => dist(f, h2) < 60) ? g : j).act(w2, h2); } }), 5);
    } else if (pilName === 'burn') {
      pil = late(worker(J.goal, {}));
    } else if (pilName === 'throw') {
      const inner = worker(J.goal, {}); let ammo = 3, load = 0, T = null, atT = 0;
      pil = late({
        act(w2, h2) {
          inner.act(w2, h2);
          if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; }
          if (T) {
            if (!w2.tethers.includes(T)) T = null;
            else if (w2.t - atT > 0.5) {
              const G = J.goal(w2, h2), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1;
              const v = webThrow(c, h2, { x: c.x + x / L * 50, y: c.y + y / L * 50 });
              c.vx += v.x; c.vy += v.y; w2.tethers = w2.tethers.filter(q => q !== T); T = null;
            }
            return;
          }
          if (!ammo || J.i > 2) return;
          const c = getH().filter(x => dist(x, h2) < 25 && clearLine(w2, h2, x) && !w2.tethers.some(q => q.b === x)).sort((p1, p2) => dist(p1, h2) - dist(p2, h2))[0];
          if (!c) return;
          T = tether(w2, h2, c); atT = w2.t; ammo--;
        }
      });
    } else {
      const plan = makePlanner({ samples: 40 }); let o = { thrust: 0, strafe: 0 };
      pil = late({
        act(w2, h2) {
          const G = J.goal(w2, h2), P = [...stops, C]; let hd = 0, top = -1;
          for (let i = 0; i < 16; i++) {
            const ang = i * 0.3927, mv = Math.min(...P.map(pt => Math.abs(wrap(headingOf(pt.x - h2.x, pt.y - h2.y) - ang)))) - 0.15 * Math.abs(wrap(ang - h2.yaw));
            if (mv > top) { top = mv; hd = ang; }
          }
          if (w2.tick % 5 === 0) {
            const R = rocksNear(w2, h2, 40);
            o = plan.solve(w2, h2, (q, k) => {
              const D = Math.hypot(q.x - G.x, q.y - G.y);
              return safety(q, k, h2, R, []) + 0.22 * D + (G.stop ? 0.12 * Math.hypot(q.vx, q.vy) * Math.max(0, 1 - D / 12) : 0);
            }, () => hd);
          }
          h2.cmd = { ...o, yaw: aimYaw(h2, hd), fire: false };
        }
      });
    }

    while (w.t < 150 && h.alive) {
      land(); pil.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) {
        const F = foes(w); totN++;
        if (F.length && F.every(f => dist(f, h) > 60)) farN++;
        for (const f of F) if (dist(f, h) < 58) { noseN++; noseDegSum += Math.abs(wrap(headingOf(f.x - h.x, f.y - h.y) - h.yaw)) * 57.3; }
      }
      if (J.tick()) break;
    }
    const causes = summarizeCauses(w, b.stats().hulls);
    for (const k of ['gun', 'rock', 'wreck', 'hull']) { dmgBy[k] += causes.heroDmg[k]; fDeath[k] += causes.foeDead[k]; }
    if (J.done && h.alive) { ok++; hulls.push(h.hull + h.shield); }
    else { hulls.push(0); if (!h.alive) { dead++; hDeath[causes.heroDeathCause] = (hDeath[causes.heroDeathCause] ?? 0) + 1; } else timeout++; }
    dmgs.push(h.taken);
    const mins = Math.max(0.1, w.t / 60);
    const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
    hms.push(causes.heroGunHits / mins); kms.push(kills / mins);
  }
  const N = seeds.length;
  return {
    n: N, ok, okPct: pct(ok, N), dead, timeout, hull: mean(hulls), dmg: mean(dmgs),
    dmgBy: Object.fromEntries(Object.entries(dmgBy).map(([k, v]) => [k, +(v / N).toFixed(2)])),
    heroDeathsBy: hDeath, foeDeathsBy: fDeath,
    offDeg: noseN ? +(noseDegSum / noseN).toFixed(1) : 0,
    farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
    hm: mean(hms), km: mean(kms),
  };
}

function runClock5s(seeds, liveMode) {
  let hit = 0, gunHit = 0, shot = 0, died = 0; const nose30 = [];
  for (let i = 0; i < seeds.length; i++) {
    const seed = seeds[i];
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', { live: liveMode }), h = w.hero;
    h.x = 400; h.y = 400; h.vx = 0; h.vy = 0; w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const C = b.stats().pile, ang = (i * 2.39996) % (2 * Math.PI), ux = Math.cos(ang), uy = Math.sin(ang);
    h.x = C.x + ux * 65; h.y = C.y + uy * 65; h.vx = 0; h.vy = 0; h.yaw = headingOf(-ux, -uy); free(w, h, 4); h.taken = 0;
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
        got30 = true; const F = foes(w);
        if (F.length) nose30.push(mean(F.map(s => Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI)));
      }
      for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e === 'hit' && e.id === 0 && classifyHit(w, e, b.stats().hulls) === 'gun') { shot++; tookGun = true; } }
    }
    if (h.taken > 0) hit++; if (tookGun) gunHit++; if (!h.alive) died++;
  }
  return { n: seeds.length, hit, hitPct: pct(hit, seeds.length), gunHit, shot, died, medNose30Deg: median(nose30) };
}

function run1v4(seeds, liveMode, pilName) {
  let clr = 0, bank = 0, unf = 0, alive = 0, farN = 0, totN = 0;
  const dmgs = [], hms = [], kms = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', { live: liveMode }), h = w.hero;
    const p = pilName === 'flank_best10'
      ? brush(late(ring26(w, { hands: HANDS.best10 })), 5)
      : brush(late(getR5Player('kite49', b)), 5);
    while (w.t < 90 && h.alive && foes(w).length) {
      p.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
    }
    const st = b.stats(), causes = summarizeCauses(w, st.hulls);
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) bank++; else clr++; } else if (h.alive) unf++;
    dmgs.push(h.taken);
    const mins = Math.max(0.1, w.t / 60);
    const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
    hms.push(causes.heroGunHits / mins); kms.push(kills / mins);
  }
  const N = seeds.length;
  return { n: N, clrPct: pct(clr, N), bankPct: pct(bank, N), unfPct: pct(unf, N), alivePct: pct(alive, N), dmg: mean(dmgs), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1), hm: mean(hms), km: mean(kms) };
}

const part = process.argv[2] ?? 'all';
const liveArg = process.argv[3] ?? 'true';
const LIVE_MODE = liveArg === 'true' ? true : liveArg;
const WRONG_MODE = liveArg === 'marg' ? 'marg_wrong' : 'wrong';

const out = { part, liveMode: LIVE_MODE, seeds_job: '628501..628548', seeds_v4: '628601..628648', results: {} };

const armsToRun = part === 'all'
  ? [['as_is', false], ['live', LIVE_MODE], ['wrong', WRONG_MODE]]
  : part === 'p1'
    ? [['as_is', false], ['live', LIVE_MODE]]
    : part === 'p2'
      ? [['wrong', WRONG_MODE]]
      : [];

if (armsToRun.length) {
  console.log(`=== Held-Out Block I (${part}, live=${LIVE_MODE}, seeds 628501..628548, n=48, game+soft, full gun) ===`);
  for (const [name, mode] of armsToRun) {
    out.results[name] = {};
    for (const pil of ['best10+', 'typical+', 'throw', 'burn', 'noseaway']) {
      const r = runJobCell(SEEDS_JOB, mode, pil);
      out.results[name][pil] = r;
      console.log(`${name.padEnd(7)} ${pil.padEnd(9)} ok=${String(r.okPct).padStart(5)}% (${r.ok}/48) dead=${r.dead} to=${r.timeout} hull=${String(r.hull).padStart(5)} off=${r.offDeg}deg >60u=${r.farPct}% h/m=${r.hm} k/m=${r.km} hDead=${JSON.stringify(r.heroDeathsBy)}`);
    }
  }
}

if (part === 'p2' || part === 'all' || part === 'v4') {
  out.v4 = {
    clock5s_live: runClock5s(SEEDS_V4, LIVE_MODE),
    flank_best10_live: run1v4(SEEDS_V4, LIVE_MODE, 'flank_best10'),
    flank_best10_asis: run1v4(SEEDS_V4, false, 'flank_best10'),
    kite49_live: run1v4(SEEDS_V4, LIVE_MODE, 'kite49'),
  };
  console.log('clock5s_live     :', JSON.stringify(out.v4.clock5s_live));
  console.log('flank_best10_live:', JSON.stringify(out.v4.flank_best10_live));
  console.log('flank_best10_asis:', JSON.stringify(out.v4.flank_best10_asis));
  console.log('kite49_live      :', JSON.stringify(out.v4.kite49_live));
}

fs.writeFileSync(new URL(`./blockI_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
console.log(`Saved blockI_${part}.json`);
