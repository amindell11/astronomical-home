// Fast dev v3 check (620001..620016, n=16): 3-stop burn vs throw vs noseaway + Sit burn vs throw
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw, wrap, rocksNear, clearLine, tether, makePlanner, safety } from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 620001 + i);
const free = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };

function runJob(seed, pil, job = '3stop') {
  const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = rng(seed * 4099 + 5), h = w.hero;
  h.gun.dmg *= 0.5; w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
  w.ships.filter(s => s.side === 1).forEach(s => { const b = r() * 6.283, R = 8 + 24 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; free(w, s); });
  h.x = 900; h.y = 900;
  const b = shoalR6('shoal', {}); b.act(w, foes(w));
  const C = { x: b.stats().pile.x, y: b.stats().pile.y };
  const hulls = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
  w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
  const a = r() * 6.283;
  h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
  const a0 = a + Math.PI;
  const stops = job === 'sit'
    ? [free(w, { x: C.x + Math.cos(a + 1.57) * 6, y: C.y + Math.sin(a + 1.57) * 6, got: 0 }, 5)]
    : [0.9, 3.14, -0.9].map((d, i) => free(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
  const need = job === 'sit' ? 8 : 3;
  const J = {
    stops, i: 0, done: false,
    tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= need) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; },
    goal(_, q) { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; },
  };
  let due = 16, n = 0;
  const land = () => { if (w.t < due) return; if (foes(w).length > 3) { due = w.t + 1; return; } due = w.t + 16; n++; const q = r() * 6.283; for (let i = 0; i < 2; i++) { const g = q + (i - 0.5) * 8 / 55, isR = i === 0 && n % 3 === 0; const s = makeShip(w, 100 + n * 2 + i, 1, isR ? 'rival' : 'minion', ...FACTIONS.shoal[isR ? 'rival' : 'minion'], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g))); free(w, s); w.ships.push(s); } };
  let thrown = 0, rawBot;
  if (pil === 'burn') rawBot = worker(J.goal, {});
  else {
    const inner = worker(J.goal, {}); let ammo = 3, load = 0, T = null, at = 0;
    rawBot = {
      act(w, h) {
        inner.act(w, h);
        if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; }
        if (T) {
          if (!w.tethers.includes(T)) T = null;
          else if (w.t - at > 0.5) {
            const G = J.goal(w, h), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1;
            const v = webThrow(c, h, { x: c.x + x / L * 50, y: c.y + y / L * 50 });
            c.vx += v.x; c.vy += v.y; w.tethers = w.tethers.filter(q => q !== T); thrown++; T = null;
          }
          return;
        }
        if (!ammo || J.i >= J.stops.length) return;
        const c = hulls().filter(c => dist(c, h) < 25 && clearLine(w, h, c) && !w.tethers.some(q => q.b === c)).sort((p, q) => dist(p, h) - dist(q, h))[0];
        if (!c) return;
        T = tether(w, h, c); at = w.t; ammo--;
      },
    };
  }
  const p = late(rawBot);
  while (w.t < 150 && w.hero.alive) { land(); p.act(w, w.hero); b.act(w, foes(w)); step(w); if (J.tick()) break; }
  return { ok: J.done && w.hero.alive, hull: Math.max(0, w.hero.hull), dmg: w.hero.taken, thrown };
}

for (const job of ['3stop', 'sit']) {
  for (const pil of ['burn', 'throw']) {
    const rows = SEEDS.map(s => runJob(s, pil, job));
    const ok = rows.filter(x => x.ok).length;
    const hull = rows.reduce((a, x) => a + x.hull, 0) / rows.length;
    const dmg = rows.reduce((a, x) => a + x.dmg, 0) / rows.length;
    const thr = rows.reduce((a, x) => a + x.thrown, 0) / rows.length;
    console.log(`${job.padEnd(5)} ${pil.padEnd(6)} ok=${(100 * ok / rows.length).toFixed(0).padStart(3)}% (${ok}/${rows.length}) hull=${hull.toFixed(1).padStart(5)} dmg=${dmg.toFixed(1).padStart(5)} thrown=${thr.toFixed(2)}`);
  }
}
