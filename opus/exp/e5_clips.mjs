// E5. Forget WHEN, ask WHERE. Pick one point to wait at; score = seconds the hero then spends within R of it, from 1 to 5 s ahead.
// The point comes from: a straight line, replayed clips of this hero in similar moments, a stranger's clips, or the truth.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { DT, createWorld, step, foes } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean, sem } from './lib.mjs';
const [faction = 'shoal', seeds = 4, Rs = 7] = process.argv.slice(2), N = +seeds, R = +Rs, SEC = 80, A = 1, B = 5, HZ = 5;
function log(bot, seed) {
  const w = createWorld({ seed, team: { faction, minions: 3, rivals: 1 } }); for (const s of w.ships) { s.d = { ...s.d, hull: 1e9, shield: 0 }; s.hull = 1e9; }
  const b = PLAYERS[bot](seed), br = today(faction), L = [];
  while (w.t < SEC + 6) { b.act(w, w.hero); br.act(w, foes(w)); step(w); if (w.tick % (1 / DT / HZ) === 0) { const h = w.hero; let n = null, m = 1e9; for (const s of foes(w)) { const d = Math.hypot(s.x - h.x, s.y - h.y); if (d < m) { m = d; n = s; } } L.push({ x: h.x, y: h.y, vx: h.vx, vy: h.vy, nx: (h.x - n.x) / m, ny: (h.y - n.y) / m, d: m }); } }
  for (const l of L) { l.vo = l.vx * l.nx + l.vy * l.ny; l.vs = -l.vx * l.ny + l.vy * l.nx; } return L;
}
const cont = (L, j) => { const o = L[j], P = []; for (let k = A * HZ; k <= B * HZ; k++) { const q = L[j + k], dx = q.x - o.x, dy = q.y - o.y; P.push([dx * o.nx + dy * o.ny, -dx * o.ny + dy * o.nx]); } return P; };
const seconds = (P, c) => P.filter(p => Math.hypot(p[0] - c[0], p[1] - c[1]) < R).length / HZ;
/** Best waiting point for a bundle of possible paths: try the points on the paths themselves. */
const spot = (bundle, reach) => { let b = [0, 0], m = -1; for (const P of bundle) for (let i = 0; i < P.length; i += 2) { if (reach && !reach(P[i])) continue; let v = 0; for (const Q of bundle) v += seconds(Q, P[i]); if (v > m) { m = v; b = P[i]; } } return b; };
const near = (L, i, lib, hi, K = 6) => { const o = L[i], c = []; for (let j = 0; j < hi; j++) { const q = lib[j]; c.push([((o.d - q.d) / 8) ** 2 + ((o.vo - q.vo) / 7) ** 2 + ((o.vs - q.vs) / 7) ** 2, j]); } c.sort((a, b) => a[0] - b[0]); const pick = []; for (const [, j] of c) { if (pick.every(p => Math.abs(p - j) > HZ)) pick.push(j); if (pick.length === K) break; } return pick.map(j => cont(lib, j)); };
const bots = ['circle', 'weave', 'con', 'rush', 'kite', 'cover', 'slash', 'mix'], logs = Object.fromEntries(bots.map(b => [b, Array.from({ length: N }, (_, i) => log(b, 800 + i))]));
console.log(faction, `seconds (of ${B - A}) the hero spends within ${R} u of the chosen point`);
bots.forEach((b, bi) => { const s = { here: [], line: [], clips: [], stranger: [], truth: [] };
  logs[b].forEach((L, r) => { const lib = logs[bots[(bi + 1 + r * 2) % bots.length]][r]; for (let i = 20 * HZ; i < SEC * HZ; i += 4) { const T = cont(L, i), o = L[i], line = []; for (let k = A * HZ; k <= B * HZ; k++) line.push([o.vo * k / HZ, o.vs * k / HZ]);
    s.here.push(seconds(T, [0, 0])); s.line.push(seconds(T, spot([line]))); s.clips.push(seconds(T, spot(near(L, i, L, i - B * HZ - 1)))); s.stranger.push(seconds(T, spot(near(L, i, lib, SEC * HZ)))); s.truth.push(seconds(T, spot([T]))); } });
  console.log(b.padEnd(7), Object.entries(s).map(([k, v]) => `${k} ${mean(v).toFixed(2)}`).join('   '), '  n', s.here.length); });
