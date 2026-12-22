// One ship's own track, world frame, nothing about the player: speed, turn of path, push along and across. Then a second set relative to the player's NOSE, not course.
import { createWorld, step, foes, over, dist, rocksNear, makePlanner, safety, headingOf } from '../petri/core.mjs'; import chase from './brains/chase.mjs'; import { writeFileSync } from 'node:fs';
const [arg, N = 30] = process.argv.slice(2), bin = (v, lo, hi, n) => Math.max(0, Math.min(n - 1, Math.floor((v - lo) / (hi - lo) * n))), rows = [], show = [];
/** A player who runs: straight, weaving, or stop-and-go. Never shoots. */
function runner(style) { const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, dir = null; return { act(w, h) { const F = foes(w); if (!F.length) return; if (dir === null) { const c = F.reduce((a, f) => [a[0] + f.x, a[1] + f.y], [0, 0]); dir = Math.atan2(-c[1], -c[0]); }
  const a = dir + (style === 'weave' ? 0.9 * Math.sin(w.t * 0.9) : 0), want = style === 'stopgo' && w.t % 6 > 4.2 ? 4 : 23;
  if (w.tick % 5 === 0) { const R = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k) => ((q.vx - Math.cos(a) * want) ** 2 + (q.vy - Math.sin(a) * want) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(Math.cos(a), Math.sin(a))); }
  h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: 0, fire: false }; h.yaw = headingOf(Math.cos(a), Math.sin(a)); } }; }
for (const style of ['straight', 'weave', 'stopgo']) for (let i = 401; i < 401 + +N; i++) {
  const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 3, rivals: 0 }, range: 32 }), brain = chase(arg, { base: 'shoal' }), bot = runner(style); w.hero.hull = w.hero.d.hull = 1e6;
  const T = new Map(foes(w).map(s => [s.id, { own: new Float64Array(32), rel: new Float64Array(49), n: 0, pv: null, path: [] }])); const hp = [];
  while (w.t < 14) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (w.tick % 10 === 0 && w.t > 2) { const h = w.hero; hp.push([h.x, h.y]);
    for (const s of foes(w)) { const o = T.get(s.id), v = Math.hypot(s.vx, s.vy); o.path.push([s.x, s.y]); if (o.pv) { const [px, py] = o.pv, pv = Math.hypot(px, py) || 1, turn = Math.atan2(px * s.vy - py * s.vx, px * s.vx + py * s.vy) / 0.2, ax = (s.vx - px) / 0.2, ay = (s.vy - py) / 0.2; o.n++;
      o.own[bin(v, 0, 34, 8)]++; o.own[8 + bin(Math.abs(turn), 0, 3, 8)]++; o.own[16 + bin((ax * px + ay * py) / pv, -30, 30, 8)]++; o.own[24 + bin(Math.abs(ax * py - ay * px) / pv, 0, 35, 8)]++;
      const x = s.x - h.x, y = s.y - h.y, nx = -Math.sin(h.yaw), ny = Math.cos(h.yaw); o.rel[bin(x * nx + y * ny, -40, 40, 7) * 7 + bin(Math.abs(x * ny - y * nx), 0, 40, 7)]++; } o.pv = [s.vx, s.vy]; } } }
  for (const o of T.values()) if (o.n > 20) rows.push({ arg, style, seed: i, own: [...o.own].map(x => x / o.n), rel: [...o.rel].map(x => x / o.n) });
  if (i === 403) show.push({ style, hero: hp, ships: [...T.values()].map(o => o.path), rocks: [...w.cells.values()].flat() });
}
writeFileSync(`out/chase_${arg}.json`, JSON.stringify({ rows, show })); console.log(arg, rows.length);
