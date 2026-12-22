// Round 6 Held-Out Block F (seeds 626001..626048, n=48): Lead's exact 3-stop & Sit jobs
// comparing frozen Shoal (R6) vs Round 5 Shoal (noHelp) vs Today's Shoal across burn, throw, noseaway.
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw, wrap, rocksNear, clearLine, tether, makePlanner, safety } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import ablateR5 from '../../lead/neon5/shoal_ablate.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { HANDS, brush } from '../../opus/r4/why.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';
import { newcombe, pct, mean } from './stats.mjs';

const SEEDS48 = Array.from({ length: 48 }, (_, i) => 626001 + i);
const free = (w, s, g = 4) => {
  for (const k of rocksNear(w, s, 3)) {
    const L = dist(s, k) || 1;
    s.x = k.x + (s.x - k.x) / L * (k.r + g);
    s.y = k.y + (s.y - k.y) / L * (k.r + g);
  }
  return s;
};

function makeScene(seed, mkBrain, jobKind) {
  const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = rng(seed * 4099 + 5), h = w.hero;
  h.gun.dmg *= 0.5; w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
  w.ships.filter(s => s.side === 1).forEach(s => {
    const b = r() * 6.283, R = 8 + 24 * r();
    s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283;
    s.known = null; s.seen.length = 0; free(w, s);
  });
  let C = { x: 0, y: 0 }, b, hulls;
  h.x = 900; h.y = 900;
  if (mkBrain === 'today') {
    const W = [];
    for (let i = 0; i < 3; i++) {
      const a = r() * 6.283, R = 16 + 10 * r();
      const s = makeShip(w, 900 + i, 2, 'wreck', 'Vanguard', 'Lasers', Math.cos(a) * R, Math.sin(a) * R, 0);
      s.d = { ...s.d, hull: 1e6, shield: 0, regenRate: 0 }; s.hull = 1e6; s.shield = 0; s.fixture = true;
      free(w, s); w.ships.push(s); W.push(s);
    }
    hulls = () => W; b = today('shoal');
  } else {
    b = mkBrain(); b.act(w, foes(w));
    const st = b.stats(); C = { x: st.pile.x, y: st.pile.y };
    hulls = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
    w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
  }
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

function runCell(seeds, mkBrain, jobKind, pilName) {
  let ok = 0, dead = 0; const hullsLeft = [], dmgs = [], ts = [], thrown = [];
  for (const seed of seeds) {
    const S = makeScene(seed, mkBrain, jobKind), { w, b, J } = S;
    if (pilName === 'behind_best10') w.hero.gun.dmg *= 2;
    const raw = pilName === 'throw' ? thrower(S, worker(J.goal, {}))
      : pilName === 'noseaway' ? holster(S)
        : pilName === 'behind' ? fighter(S, null)
          : pilName === 'behind_best10' ? fighter(S, HANDS.best10)
            : worker(J.goal, {});
    const p = pilName === 'behind_best10' ? brush(late(raw), 5) : late(raw);
    while (w.t < 150 && w.hero.alive) {
      S.land(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (J.tick()) break;
    }
    if (J.done && w.hero.alive) ok++;
    if (!w.hero.alive) dead++;
    hullsLeft.push(w.hero.alive ? w.hero.hull : 0);
    dmgs.push(w.hero.taken); ts.push(w.t); thrown.push(S.thrown ?? 0);
  }
  const n = seeds.length;
  return { n, ok, okPct: pct(ok, n), deadPct: pct(dead, n), hullLeft: mean(hullsLeft), dmg: mean(dmgs), sec: mean(ts), thrown: mean(thrown) };
}

const part = process.argv[2] ?? 'all';
const arms = [
  ['shoal_r6', () => shoalR6('shoal', {})],
  ['shoal_r5_nohelp', () => ablateR5('shoal', { noHelp: true })],
  ['today', 'today'],
];
const out = { seeds: '626001..626048', part, rows: {} };
console.log(`=== Held-Out Block F (${part}): Lead's 3-Stop & Sit Jobs (626001..626048, n=48) ===`);
for (const [armName, mk] of arms) {
  if (part !== 'all' && !part.split(',').includes(armName)) continue;
  out.rows[armName] = {};
  for (const job of ['3stop', 'sit']) {
    out.rows[armName][job] = {};
    for (const pil of ['burn', 'throw', 'noseaway', 'behind', 'behind_best10']) {
      if (job === 'sit' && !['burn', 'throw'].includes(pil)) continue;
      const r = runCell(SEEDS48, mk, job, pil);
      out.rows[armName][job][pil] = r;
      console.log(armName.padEnd(16), job.padEnd(6), pil.padEnd(9), `ok=${String(r.okPct).padStart(5)}% (${r.ok}/48) hull=${String(r.hullLeft).padStart(5)} dmg=${String(r.dmg).padStart(5)} thr=${r.thrown}`);
    }
  }
}
if (out.rows.shoal_r6) {
  const r6 = out.rows.shoal_r6;
  console.log('3stop throw vs burn CI     :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].burn.ok, 48));
  console.log('3stop throw vs noseaway CI :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].noseaway.ok, 48));
  console.log('sit   throw vs burn CI     :', newcombe(r6.sit.throw.ok, 48, r6.sit.burn.ok, 48));
}
fs.writeFileSync(new URL(`./blockF_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
console.log(`Saved blockF_${part}.json`);
