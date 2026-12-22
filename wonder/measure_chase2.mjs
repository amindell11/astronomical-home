// Wonder round 7: one-ship track metrics for trailer2 vs shoulder2. Runner copied from lead/chase_test.mjs (unarmed runner styles).
// Metrics per ship path: overlap = fraction of samples within 3 u of hero's earlier track; stopFrac = samples under 3 u/s; crosses = sign changes of side vs hero heading line.
import fs from 'node:fs';
import { createWorld, step, foes, rocksNear, makePlanner, safety, headingOf } from '../petri/core.mjs';
import chase2 from './brains/chase2.mjs';
function runner(style) { const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, dir = null; return { act(w, h) { const F = foes(w); if (!F.length) return; if (dir === null) { const c = F.reduce((a, f) => [a[0] + f.x, a[1] + f.y], [0, 0]); dir = Math.atan2(-c[1], -c[0]); }
  const a = dir + (style === 'weave' ? 0.9 * Math.sin(w.t * 0.9) : 0), want = style === 'stopgo' && w.t % 6 > 4.2 ? 4 : 23;
  if (w.tick % 5 === 0) { const R = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k) => ((q.vx - Math.cos(a) * want) ** 2 + (q.vy - Math.sin(a) * want) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(Math.cos(a), Math.sin(a))); }
  h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: 0, fire: false }; h.yaw = headingOf(Math.cos(a), Math.sin(a)); } }; }
const mean = a => a.length ? a.reduce((x, y) => x + y, 0) / a.length : null;
const N = +(process.argv[2] ?? 16), seed0 = +(process.argv[3] ?? 601), variants = (process.argv[4] ?? 'trailer2,shoulder2').split(','), out = {};
for (const arg of variants) {
  out[arg] = {};
  for (const style of ['straight', 'weave', 'stopgo']) {
    const ships = [];
    for (let i = seed0; i < seed0 + N; i++) {
      const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 3, rivals: 0 }, range: 32 }), brain = chase2(arg, { base: 'shoal' }), bot = runner(style); w.hero.hull = w.hero.d.hull = 1e6;
      const tracks = new Map(foes(w).map(s => [s.id, []])), hero = [];
      while (w.t < 14) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (w.tick % 10 === 0 && w.t > 2) { hero.push({ x: w.hero.x, y: w.hero.y, t: w.t, yaw: w.hero.yaw }); for (const s of foes(w)) tracks.get(s.id).push({ x: s.x, y: s.y, t: w.t, v: Math.hypot(s.vx, s.vy) }); } }
      for (const tr of tracks.values()) {
        if (tr.length < 20) continue;
        let overlap = 0, stop = 0, crosses = 0, prevSide = 0;
        for (const q of tr) {
          const past = hero.filter(h => h.t < q.t - 0.4); if (past.length && Math.min(...past.map(h => Math.hypot(h.x - q.x, h.y - q.y))) < 3) overlap++;
          if (q.v < 3) stop++;
          const hh = hero.reduce((b, h) => Math.abs(h.t - q.t) < Math.abs(b.t - q.t) ? h : b, hero[0]);
          const side = Math.sign((q.x - hh.x) * Math.cos(hh.yaw) - (q.y - hh.y) * Math.sin(hh.yaw)) || prevSide; if (prevSide && side && side !== prevSide) crosses++; prevSide = side || prevSide;
        }
        ships.push({ overlap: overlap / tr.length, stop: stop / tr.length, crosses, meanV: mean(tr.map(q => q.v)) });
      }
    }
    out[arg][style] = { ships: ships.length, overlap: +mean(ships.map(s => s.overlap)).toFixed(3), stopFrac: +mean(ships.map(s => s.stop)).toFixed(3), crossesPerShip: +mean(ships.map(s => s.crosses)).toFixed(2), meanSpeed: +mean(ships.map(s => s.meanV)).toFixed(1) };
    console.log(arg, style, JSON.stringify(out[arg][style]));
  }
}
fs.writeFileSync(new URL(process.argv[4] ? './chase8_score.json' : './chase2_score.json', import.meta.url), JSON.stringify({ meta: { seeds: `${seed0}-${seed0 + N - 1}`, ships: '3 shoal minions, same base shoal all variants', seconds: 14 }, out }, null, 1));
