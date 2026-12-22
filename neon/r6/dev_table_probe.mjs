// Dev probe on 16 dev seeds (620001..620016) mirroring lead/table.mjs exactly for Shoal!
// Diagnoses why burn gets 39% and throw gets 53%, and tests shoal_r6 vs noTheft vs R5 baseline.
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw, wrap, rocksNear, clearLine, tether, makePlanner, safety } from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import ablate from '../../lead/neon5/shoal_ablate.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 620001 + i);
const free = (w, s, g = 4) => {
  for (const k of rocksNear(w, s, 3)) {
    const L = dist(s, k) || 1;
    s.x = k.x + (s.x - k.x) / L * (k.r + g);
    s.y = k.y + (s.y - k.y) / L * (k.r + g);
  }
  return s;
};

function runTableJob(seed, mkBrain, pilotName) {
  const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = rng(seed * 4099 + 5), h = w.hero;
  h.gun.dmg *= 0.5;
  w.hullsStopShots = true;
  w.briefing = { ...w.briefing, t: -1e4 };
  w.ships.filter(s => s.side === 1).forEach(s => {
    const b = r() * 6.283, R = 8 + 24 * r();
    s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283;
    s.known = null; s.seen.length = 0; free(w, s);
  });
  h.x = 900; h.y = 900;
  const b = mkBrain();
  b.act(w, foes(w));
  const st0 = b.stats();
  const C = { x: st0.pile.x, y: st0.pile.y };
  const hulls = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
  w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });

  const a = r() * 6.283;
  h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
  const a0 = a + Math.PI;
  const stops = [0.9, 3.14, -0.9].map((d, i) => {
    const R = i === 1 ? 10 : 30, p = { x: C.x + Math.cos(a0 + d) * R, y: C.y + Math.sin(a0 + d) * R, got: 0 };
    return free(w, p, 5);
  });
  const J = {
    stops, i: 0, done: false,
    tick() {
      const s = stops[J.i];
      if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; }
      else if (dist(h, C) > 85) J.done = true;
      return J.done;
    },
    goal(_, q) {
      const s = stops[J.i];
      if (s) return { x: s.x, y: s.y, stop: true };
      const L = dist(q, C) || 1;
      return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false };
    },
  };
  let due = 16, n = 0;
  const land = () => {
    if (w.t < due) return;
    if (foes(w).length > 3) { due = w.t + 1; return; }
    due = w.t + 16; n++;
    const q = r() * 6.283;
    for (let i = 0; i < 2; i++) {
      const g = q + (i - 0.5) * 8 / 55;
      const isR = i === 0 && n % 3 === 0;
      const s = makeShip(w, 100 + n * 2 + i, 1, isR ? 'rival' : 'minion', ...FACTIONS.shoal[isR ? 'rival' : 'minion'], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g)));
      free(w, s); w.ships.push(s);
    }
  };

  const S = { w, b, C, J, hulls, thrown: 0 };
  let rawBot;
  if (pilotName === 'burn') {
    rawBot = worker(J.goal, {});
  } else if (pilotName === 'throw') {
    const inner = worker(J.goal, {});
    let ammo = 3, load = 0, T = null, at = 0;
    rawBot = {
      act(w, h) {
        inner.act(w, h);
        if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; }
        if (T) {
          if (!w.tethers.includes(T)) T = null;
          else if (w.t - at > 0.5) {
            const G = J.goal(w, h), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1;
            const v = webThrow(c, h, { x: c.x + x / L * 50, y: c.y + y / L * 50 });
            c.vx += v.x; c.vy += v.y;
            w.tethers = w.tethers.filter(q => q !== T);
            S.thrown++; T = null;
          }
          return;
        }
        if (!ammo || J.i > 2) return;
        const c = S.hulls().filter(c => dist(c, h) < 25 && clearLine(w, h, c) && !w.tethers.some(q => q.b === c)).sort((p, q) => dist(p, h) - dist(q, h))[0];
        if (!c) return;
        T = tether(w, h, c); at = w.t; ammo--;
      },
    };
  } else if (pilotName === 'noseaway') {
    const plan = makePlanner({ samples: 40 });
    let o = { thrust: 0, strafe: 0 };
    rawBot = {
      act(w, h) {
        const G = J.goal(w, h), P = [...J.stops, C];
        let hd = 0, top = -1;
        for (let i = 0; i < 16; i++) {
          const ang = i * 0.3927;
          const m = Math.min(...P.map(p => Math.abs(wrap(headingOf(p.x - h.x, p.y - h.y) - ang)))) - 0.15 * Math.abs(wrap(ang - h.yaw));
          if (m > top) { top = m; hd = ang; }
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

  const p = late(rawBot);
  let availAtStop1 = null;
  while (w.t < 150 && w.hero.alive) {
    land();
    p.act(w, w.hero);
    b.act(w, foes(w));
    step(w);
    if (availAtStop1 === null && dist(h, C) < 35) availAtStop1 = hulls().length;
    if (J.tick()) break;
  }
  return {
    ok: J.done && w.hero.alive,
    dead: !w.hero.alive,
    hullLeft: Math.max(0, w.hero.hull),
    taken: w.hero.taken,
    thrown: S.thrown,
    availAt35: availAtStop1 ?? 0,
    stops: J.i,
    t: w.t,
  };
}

for (const [label, mk] of [
  ['R5_noHelp', () => ablate('shoal', { noHelp: true })],
  ['R6_curr  ', () => shoalR6('shoal', {})],
  ['R6_noThft', () => shoalR6('shoal', { noTheft: true })],
]) {
  for (const pil of ['burn', 'throw', 'noseaway']) {
    const rows = SEEDS.map(s => runTableJob(s, mk, pil));
    const ok = rows.filter(x => x.ok).length;
    const dead = rows.filter(x => x.dead).length;
    const hull = rows.reduce((a, x) => a + x.hullLeft, 0) / rows.length;
    const dmg = rows.reduce((a, x) => a + x.taken, 0) / rows.length;
    const thr = rows.reduce((a, x) => a + x.thrown, 0) / rows.length;
    const av = rows.reduce((a, x) => a + x.availAt35, 0) / rows.length;
    console.log(`${label} ${pil.padEnd(8)} ok=${(100 * ok / rows.length).toFixed(0).padStart(3)}% (${ok}/${rows.length}) dead=${dead} hull=${hull.toFixed(1).padStart(5)} dmg=${dmg.toFixed(1).padStart(5)} thrown=${thr.toFixed(2)} avail35=${av.toFixed(2)}`);
  }
}
