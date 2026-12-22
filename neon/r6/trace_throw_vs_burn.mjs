// 5-second diagnostic trace on seeds 620001..620004 comparing burn vs throw on R5_noHelp vs R6_v2!
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, rocksNear, clearLine, tether } from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import ablate from '../../lead/neon5/shoal_ablate.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';

const free = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };

function trace(seed, mkBrain, pil) {
  const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = rng(seed * 4099 + 5), h = w.hero;
  h.gun.dmg *= 0.5; w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
  w.ships.filter(s => s.side === 1).forEach(s => { const b = r() * 6.283, R = 8 + 24 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; free(w, s); });
  h.x = 900; h.y = 900;
  const b = mkBrain(); b.act(w, foes(w));
  const C = { x: b.stats().pile.x, y: b.stats().pile.y };
  const hulls = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
  w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
  const a = r() * 6.283;
  h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
  const a0 = a + Math.PI;
  const stops = [0.9, 3.14, -0.9].map((d, i) => free(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
  const J = {
    stops, i: 0, done: false,
    tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; },
    goal(_, q) { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; },
  };
  let due = 16, n = 0;
  const land = () => { if (w.t < due) return; if (foes(w).length > 3) { due = w.t + 1; return; } due = w.t + 16; n++; const q = r() * 6.283; for (let i = 0; i < 2; i++) { const g = q + (i - 0.5) * 8 / 55, isR = i === 0 && n % 3 === 0; const s = makeShip(w, 100 + n * 2 + i, 1, isR ? 'rival' : 'minion', ...FACTIONS.shoal[isR ? 'rival' : 'minion'], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g))); free(w, s); w.ships.push(s); } };
  let rawBot;
  const throwLog = [];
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
            c.vx += v.x; c.vy += v.y; w.tethers = w.tethers.filter(q => q !== T);
            throwLog.push(`t=${w.t.toFixed(1)} i=${J.i} dC=${dist(c, C).toFixed(0)}->vPile=${(((C.x - c.x) * c.vx + (C.y - c.y) * c.vy) / (dist(c, C) || 1)).toFixed(1)}`);
            T = null;
          }
          return;
        }
        if (!ammo || J.i > 2) return;
        const c = hulls().filter(c => dist(c, h) < 25 && clearLine(w, h, c) && !w.tethers.some(q => q.b === c)).sort((p, q) => dist(p, h) - dist(q, h))[0];
        if (!c) return;
        T = tether(w, h, c); at = w.t; ammo--;
      },
    };
  }
  const p = late(rawBot);
  const dmgByStop = [0, 0, 0, 0];
  let prevTaken = 0;
  const log = [];
  while (w.t < 80 && w.hero.alive) {
    land(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
    dmgByStop[J.i] += (h.taken - prevTaken); prevTaken = h.taken;
    if (w.tick % 100 === 0) {
      const F = foes(w);
      const shooting = F.filter(s => s.cmd.fire).length;
      const freeN = F.filter(s => s._noseFree).length;
      const tows = w.tethers.filter(t => t.a.side === 1).length;
      const dMin = F.length ? Math.min(...F.map(s => dist(s, h))) : 999;
      log.push(`t=${w.t.toFixed(0)} s${J.i} dP=${dist(h, C).toFixed(0)} dF=${dMin.toFixed(0)} hp=${(h.hull + h.shield).toFixed(0)} host=${b.stats().hostility} free=${freeN}/${F.length} tow=${tows} sh=${shooting} hls=${hulls().length}`);
    }
    if (J.tick()) break;
  }
  console.log(`seed=${seed} ${pil.padEnd(5)} ok=${J.done && h.alive} t=${w.t.toFixed(1)} dmg=${h.taken.toFixed(0)} byStop=${dmgByStop.map(x => Math.round(x)).join('/')} throws=[${throwLog.join(', ')}]`);
  console.log('  ' + log.join(' | '));
}

for (const sd of [620001, 620002, 620003, 620004]) {
  console.log(`\n=== SEED ${sd} ===`);
  trace(sd, () => ablate('shoal', { noHelp: true }), 'burn');
  trace(sd, () => ablate('shoal', { noHelp: true }), 'throw');
  trace(sd, () => shoalR6('shoal', {}), 'burn');
  trace(sd, () => shoalR6('shoal', {}), 'throw');
}
