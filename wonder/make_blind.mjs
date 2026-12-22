// Generates the requested shuffled track set. Order details are written only to the designated key file and are not printed.
import fs from 'node:fs';
import { createWorld, step, foes, rocksNear, makePlanner, safety, headingOf } from '../petri/core.mjs';
import chase2 from './brains/chase2.mjs';
import chase from '../lead/brains/chase.mjs';
function runner(style) { const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, dir = null; return { act(w, h) { const F = foes(w); if (!F.length) return; if (dir === null) { const c = F.reduce((a, f) => [a[0] + f.x, a[1] + f.y], [0, 0]); dir = Math.atan2(-c[1], -c[0]); }
  const a = dir + (style === 'weave' ? 0.9 * Math.sin(w.t * 0.9) : 0), want = style === 'stopgo' && w.t % 6 > 4.2 ? 4 : 23;
  if (w.tick % 5 === 0) { const R = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k) => ((q.vx - Math.cos(a) * want) ** 2 + (q.vy - Math.sin(a) * want) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(Math.cos(a), Math.sin(a))); }
  h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: 0, fire: false }; h.yaw = headingOf(Math.cos(a), Math.sin(a)); } }; }
const makers = {
  trailer2: () => chase2('trailer2', { base: 'shoal' }),
  overrun: () => chase2('overrun', { base: 'shoal' }),
  pacer: () => chase('pacer', { base: 'shoal' }),
};
const plan = [
  ['trailer2', 1203, 'straight'], ['overrun', 1203, 'weave'], ['pacer', 1203, 'stopgo'],
  ['overrun', 1211, 'straight'], ['pacer', 1211, 'weave'], ['trailer2', 1211, 'stopgo'],
  ['pacer', 1229, 'straight'], ['trailer2', 1229, 'weave'], ['overrun', 1229, 'stopgo'],
  ['trailer2', 1247, 'weave'], ['overrun', 1247, 'stopgo'], ['pacer', 1247, 'straight'],
];
const entries = plan.map(([label, seed, style]) => {
  const w = createWorld({ seed, team: { faction: 'shoal', minions: 3, rivals: 0 }, range: 32 }), brain = makers[label](), bot = runner(style); w.hero.hull = w.hero.d.hull = 1e6;
  const hero = [], ships = new Map(foes(w).map(s => [s.id, []]));
  while (w.t < 14) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (w.tick % 10 === 0 && w.t > 2) { hero.push([+w.hero.x.toFixed(2), +w.hero.y.toFixed(2)]); for (const s of foes(w)) ships.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]); } }
  return { label, hero, ships: [...ships.values()], rocks: [...w.cells.values()].flat().map(r => ({ x: r.x, y: r.y, r: r.r })) };
});
for (let i = entries.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [entries[i], entries[j]] = [entries[j], entries[i]]; }
const panels = entries.map((e, i) => ({ n: String(i + 1).padStart(2, '0'), hero: e.hero, ships: e.ships, rocks: e.rocks }));
fs.mkdirSync(new URL('./blind/', import.meta.url), { recursive: true });
fs.writeFileSync(new URL('./blind_tracks.json', import.meta.url), JSON.stringify({ seconds: 14, panels }, null, 1));
fs.writeFileSync(new URL('./blind_key.json', import.meta.url), JSON.stringify(Object.fromEntries(entries.map((e, i) => [String(i + 1).padStart(2, '0'), e.label])), null, 1));
console.log('generated');
