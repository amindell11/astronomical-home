// Round 6 Dev Probe ONLY (seeds 620101..620116, n=16, NEVER scored):
// Tests "a hull is only mine if I live to bring it home" candidates against as_is and backward-nose control
// under real game bumps (bump=game, heals=all, wrecks=soft), with Opus best10+ / typical+ full-gun hands.
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw, wrap, rocksNear, clearLine, tether, makePlanner, safety } from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { pct, mean } from './stats.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 620101 + i);
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => every ? { act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } } : P;
const free = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };

function runCell(liveMode, pilName) {
  let ok = 0, dead = 0, timeout = 0, noseN = 0, noseDegSum = 0, farN = 0, totN = 0;
  const dmgs = [], hulls = [], hms = [], kms = [];
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = rng(seed * 4099 + 5), h = w.hero;
    // Real game gun damage (24) on all pilots; non-shooting pilots never fire.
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
    const J = { stops, i: 0, done: false, tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; }, goal: (_, q) => { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; } };
    let due = 16, n = 0;
    const land = () => { if (w.t < due) return; if (foes(w).length > 3) { due = w.t + 1; return; } due = w.t + 16; n++; const q = r() * 6.283; for (let i = 0; i < 2; i++) { const g = q + (i - 0.5) * 8 / 55, rk = i === 0 && n % 3 === 0 ? 'rival' : 'minion'; const s = makeShip(w, 100 + n * 2 + i, 1, rk, ...FACTIONS.shoal[rk], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g))); free(w, s); w.ships.push(s); } };
    let pil;
    if (pilName === 'best10+' || pilName === 'typical+') {
      const g = ring26(w, { hands: HANDS[pilName.replace('+', '')] }), j = worker(J.goal, {});
      pil = brush(late({ act(w2, h2) { (foes(w2).some(f => dist(f, h2) < 60) ? g : j).act(w2, h2); } }), 5);
    } else if (pilName === 'burn') {
      pil = late(worker(J.goal, {}));
    } else {
      const inner = worker(J.goal, {}); let ammo = 3, load = 0, T = null, atT = 0;
      pil = late({ act(w2, h2) { inner.act(w2, h2); if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; } if (T) { if (!w2.tethers.includes(T)) T = null; else if (w2.t - atT > 0.5) { const G = J.goal(w2, h2), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1, v = webThrow(c, h2, { x: c.x + x / L * 50, y: c.y + y / L * 50 }); c.vx += v.x; c.vy += v.y; w2.tethers = w2.tethers.filter(q => q !== T); T = null; } return; } if (!ammo || J.i > 2) return; const c = getH().filter(x => dist(x, h2) < 25 && clearLine(w2, h2, x) && !w2.tethers.some(q => q.b === x)).sort((p1, p2) => dist(p1, h2) - dist(p2, h2))[0]; if (!c) return; T = tether(w2, h2, c); atT = w2.t; ammo--; } });
    }
    let e0 = 0, hits = 0;
    while (w.t < 150 && h.alive) {
      land(); pil.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) {
        const F = foes(w); totN++;
        if (F.length && F.every(f => dist(f, h) > 60)) farN++;
        for (const f of F) if (dist(f, h) < 58) { noseN++; noseDegSum += Math.abs(wrap(headingOf(f.x - h.x, f.y - h.y) - h.yaw)) * 57.3; }
      }
      for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e === 'hit' && e.by === 0 && e.id > 0) hits++; }
      if (J.tick()) break;
    }
    if (J.done && h.alive) { ok++; hulls.push(h.hull + h.shield); } else { hulls.push(0); if (!h.alive) dead++; else timeout++; }
    dmgs.push(h.taken);
    const mins = Math.max(0.1, w.t / 60);
    const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
    hms.push(hits / mins); kms.push(kills / mins);
  }
  return {
    ok, okPct: pct(ok, SEEDS.length), dead, timeout, hull: mean(hulls), dmg: mean(dmgs),
    offDeg: noseN ? +(noseDegSum / noseN).toFixed(1) : 0, farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
    hm: mean(hms), km: mean(kms),
  };
}

console.log('=== Dev Probe: "A hull is only mine if I live to bring it home" (620101..620116, n=16, game+soft) ===');
for (const [label, mode] of [['as_is', false], ['live_all', true], ['live_marg', 'marg'], ['live_shot', 'shot'], ['wrong_all', 'wrong']]) {
  console.log(`\n-- ${label} --`);
  for (const pil of ['best10+', 'typical+', 'throw', 'burn']) {
    const r = runCell(mode, pil);
    console.log(`  ${pil.padEnd(9)} ok=${String(r.okPct).padStart(5)}% (${r.ok}/16) dead=${r.dead} to=${r.timeout} hull=${String(r.hull).padStart(5)} off=${r.offDeg}deg >60u=${r.farPct}% h/m=${r.hm} k/m=${r.km}`);
  }
}
