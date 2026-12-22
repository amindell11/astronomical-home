// Round 5 Bonus Check — Real Harpoons.cs Trawl physics on fresh held-out seeds 49701..49732 (32 seeds)
// Tests frozen neon/brains/shoal.mjs with exact Harpoons.cs Trawl defaults:
// stiffness 5000, damping 1800, maxForce 14000, reel 3.5 u/s, min 9 u (stays short if hooked < 9 u),
// snap stretch 10 u, 6.5 s timeout, second-press throw at 30 u/s toward target capped at 24000/mass.
// Also tests half-thrust shooter variant (Lead) vs full-thrust shooter (Astra verified implementation).
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist, tether, dash, clamp } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import shoal from './brains/shoal.mjs';
import { flyTo } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 32 }, (_, i) => 49701 + i);

function trawlHook(w, h, c) {
  const d0 = dist(h, c);
  return tether(w, h, c, {
    len: d0,
    min: Math.min(9, d0),
    reel: 3.5,
    stiffness: 5000,
    damping: 1800,
    maxForce: 14000,
    snap: 10,
    seconds: 6.5,
  });
}

function trawlThrow(w, tow, tx, ty) {
  const c = tow.b;
  const dx = tx - c.x, dy = ty - c.y, L = Math.hypot(dx, dy) || 1;
  const desVx = (dx / L) * 30, desVy = (dy / L) * 30;
  let dvx = desVx - c.vx, dvy = desVy - c.vy;
  const dv = Math.hypot(dvx, dvy);
  const cap = 24000 / c.d.mass;
  if (dv > cap && dv > 1e-6) { dvx *= cap / dv; dvy *= cap / dv; }
  c.vx += dvx;
  c.vy += dvy;
  w.tethers = w.tethers.filter(r => r !== tow);
  w.events.push({ t: w.t, e: 'throw', id: c.id, by: tow.a.id });
}

function mkTrawlPolicy(name, brain) {
  let dropped = false, rehooks = 0, lastHookT = -10, threw = false;
  return {
    act(w, h) {
      const st = brain?.stats?.() ?? {};
      const P = st.pile ?? { x: 45, y: 0, r: 10.5 };
      const angP = Math.atan2(P.y, P.x);
      const awayX = P.x - Math.cos(angP) * 145;
      const awayY = P.y - Math.sin(angP) * 145;
      const hulls = st.hulls ?? [];
      const myTow = w.tethers.find(r => r.a === h);

      if (name === 'trawl_throw_to_pile') {
        if (threw) {
          flyTo(w, h, P.x - Math.cos(angP) * 46, P.y - Math.sin(angP) * 46, 16);
          return;
        }
        if (myTow) {
          // Wait ~0.25 s after hook then second-press throw straight into the amber pile!
          if (w.t - lastHookT >= 0.25) {
            trawlThrow(w, myTow, P.x, P.y);
            threw = true;
          } else {
            flyTo(w, h, P.x - Math.cos(angP) * 42, P.y - Math.sin(angP) * 42, 12);
          }
          return;
        }
        const c = hulls.filter(x => x.alive && !x.armed && !x.sorted && !w.tethers.some(r => r.b === x))
          .sort((a, b) => dist(h, a) - dist(h, b))[0];
        if (c) {
          if (dist(h, c) < 16) { trawlHook(w, h, c); lastHookT = w.t; }
          flyTo(w, h, c.x, c.y, 15);
        } else {
          flyTo(w, h, P.x - Math.cos(angP) * 46, P.y - Math.sin(angP) * 46, 15);
        }
        return;
      }

      if (name === 'trawl_lure') {
        const px = -Math.sin(angP), py = Math.cos(angP);
        const lureX = P.x + px * 62 - Math.cos(angP) * 10;
        const lureY = P.y + py * 62 - Math.sin(angP) * 10;
        if (myTow) {
          flyTo(w, h, lureX, lureY, 16);
        } else {
          const c = hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (c && dist(c, P) < 55 && rehooks < 3 && w.t - lastHookT > 0.8) {
            if (dist(h, c) < 16) { trawlHook(w, h, c); lastHookT = w.t; rehooks++; }
            flyTo(w, h, c.x, c.y, 16);
          } else {
            flyTo(w, h, lureX, lureY, 15);
          }
        }
        return;
      }

      // Drop-and-run variants and hold-steal control
      const halfThrust = name === 'trawl_throw_drop_half';
      const isTimeout = name === 'trawl_timeout_drop';
      const isHold = name === 'trawl_hold_steal';

      if (!isHold && dropped) {
        flyTo(w, h, awayX, awayY, 22);
        if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
        return;
      }
      if (myTow) {
        if (!isHold && !isTimeout && (dist(myTow.b, P) > P.r + 22 || myTow.left < 0.6)) {
          // Second press: throw wreck back toward the pile / pursuers at 30 u/s and dash away!
          trawlThrow(w, myTow, P.x, P.y);
          dropped = true;
          flyTo(w, h, awayX, awayY, 22);
          if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          return;
        }
        if (isTimeout && myTow.left <= 0.1) {
          dropped = true;
        }
        flyTo(w, h, awayX, awayY, halfThrust ? 13 : 18);
        if (halfThrust) { h.cmd.thrust *= 0.5; h.cmd.strafe *= 0.5; }
      } else {
        if (isTimeout && lastHookT > 0) {
          // 6.5 s timeout elapsed naturally! Now run!
          dropped = true;
          flyTo(w, h, awayX, awayY, 22);
          if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          return;
        }
        const c = hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
        if (c) {
          if (dist(h, c) < 16 && (isHold || lastHookT < 0)) {
            trawlHook(w, h, c);
            lastHookT = w.t;
          }
          flyTo(w, h, c.x, c.y, 16);
        } else {
          // Control without wrecks (today)
          if (!isHold && w.t > 5) {
            dropped = true;
            flyTo(w, h, awayX, awayY, 22);
            if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          } else {
            flyTo(w, h, P.x, P.y, 14);
          }
        }
      }
    },
  };
}

const POLICIES = [
  'trawl_throw_drop_run',
  'trawl_throw_drop_half',
  'trawl_timeout_drop',
  'trawl_hold_steal',
  'trawl_throw_to_pile',
  'trawl_lure',
];

const ARMS = [
  ['shoal', () => shoal('shoal')],
  ['today', () => today('shoal')],
];

const out = { block: 'R5-bonus_trawl', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, results: {} };

for (const [armName, mkBrain] of ARMS) {
  out.results[armName] = {};
  const pols = armName === 'today' ? ['trawl_throw_drop_run', 'trawl_throw_to_pile'] : POLICIES;
  for (const pol of pols) {
    let hitF = 0, alive = 0, esc65 = 0, dmgSum = 0, offPSum = 0, sortedSum = 0;
    const dur = pol === 'trawl_throw_to_pile' ? 35 : 45;
    for (const seed of SEEDS) {
      const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const b = mkBrain();
      const p = mkTrawlPolicy(pol, b);
      let evIdx = 0, foeShotDmg = 0, initPile = null;
      while (w.t < dur && w.hero.alive) {
        p.act(w, w.hero);
        b.act(w, foes(w));
        if (!initPile) {
          const st0 = b.stats?.() ?? {};
          initPile = st0.pile ? { x: st0.pile.x, y: st0.pile.y, r: st0.pile.r } : { x: 45, y: 0, r: 10.5 };
        }
        step(w);
        for (; evIdx < w.events.length; evIdx++) {
          const ev = w.events[evIdx];
          if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
        }
      }
      const team = foes(w);
      const minD = team.length ? Math.min(...team.map(s => dist(s, w.hero))) : 999;
      if (foeShotDmg > 1) hitF++;
      if (w.hero.alive) alive++;
      if (w.hero.alive && minD > 65) esc65++;
      dmgSum += foeShotDmg;
      const st = b.stats?.() ?? {};
      sortedSum += (st.hulls ?? []).filter(c => !c.armed && c.sorted).length;
      if (team.length && initPile) {
        const mx = team.reduce((a, s) => a + s.x, 0) / team.length;
        const my = team.reduce((a, s) => a + s.y, 0) / team.length;
        offPSum += Math.hypot(mx - initPile.x, my - initPile.y);
      }
    }
    const n = SEEDS.length;
    const row = {
      n,
      hitPct: +(100 * hitF / n).toFixed(1),
      alivePct: +(100 * alive / n).toFixed(1),
      esc65Pct: +(100 * esc65 / n).toFixed(1),
      meanDmg: +(dmgSum / n).toFixed(1),
      meanPackOffPile: +(offPSum / n).toFixed(1),
      meanSorted: +(sortedSum / n).toFixed(2),
    };
    out.results[armName][pol] = row;
    console.log(`${armName.padEnd(6)} | ${pol.padEnd(22)} | hit=${String(row.hitPct).padStart(5)}% alive=${String(row.alivePct).padStart(5)}% esc=${String(row.esc65Pct).padStart(5)}% dmg=${String(row.meanDmg).padStart(5)} offP=${String(row.meanPackOffPile).padStart(5)} sorted=${row.meanSorted}`);
  }
}

writeFileSync('neon/r5_trawl_check.json', JSON.stringify(out, null, 2));
console.log('Saved neon/r5_trawl_check.json');
