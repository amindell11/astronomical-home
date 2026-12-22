// Blind eye-test data: same seed/map/runner for three chase brains, randomly ordered into panels.
// Order is written only to eye_key.json and never printed. Tracks file has panel letters and paths only.
import fs from 'node:fs';
import { createWorld, step, foes, rocksNear, makePlanner, safety, headingOf } from '../petri/core.mjs';
import chase2 from './brains/chase2.mjs';
import chase from '../lead/brains/chase.mjs';
function runner(style) { const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, dir = null; return { act(w, h) { const F = foes(w); if (!F.length) return; if (dir === null) { const c = F.reduce((a, f) => [a[0] + f.x, a[1] + f.y], [0, 0]); dir = Math.atan2(-c[1], -c[0]); }
  const a = dir + (style === 'weave' ? 0.9 * Math.sin(w.t * 0.9) : 0), want = 23;
  if (w.tick % 5 === 0) { const R = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k) => ((q.vx - Math.cos(a) * want) ** 2 + (q.vy - Math.sin(a) * want) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(Math.cos(a), Math.sin(a))); }
  h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: 0, fire: false }; h.yaw = headingOf(Math.cos(a), Math.sin(a)); } }; }
const seed = 703, style = 'weave', replacement = process.argv[2] ?? 'shoulder2';
const makers = [
  ['trailer2', () => chase2('trailer2', { base: 'shoal' })],
  [replacement, () => chase2(replacement, { base: 'shoal' })],
  ['pacer', () => chase('pacer', { base: 'shoal' })],
];
const entries = makers.map(([label, make]) => {
  const w = createWorld({ seed, team: { faction: 'shoal', minions: 3, rivals: 0 }, range: 32 }), brain = make(), bot = runner(style); w.hero.hull = w.hero.d.hull = 1e6;
  const hero = [], ships = new Map(foes(w).map(s => [s.id, []]));
  while (w.t < 14) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (w.tick % 10 === 0 && w.t > 2) { hero.push([+w.hero.x.toFixed(2), +w.hero.y.toFixed(2)]); for (const s of foes(w)) ships.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]); } }
  return { label, hero, ships: [...ships.values()], rocks: [...w.cells.values()].flat().map(r => ({ x: r.x, y: r.y, r: r.r })) };
});
for (let i = entries.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [entries[i], entries[j]] = [entries[j], entries[i]]; }
const panels = entries.map((e, i) => ({ panel: 'ABC'[i], hero: e.hero, ships: e.ships, rocks: e.rocks }));
const suffix = replacement === 'shoulder2' ? '' : '2';
fs.writeFileSync(new URL(`./eye_tracks${suffix}.json`, import.meta.url), JSON.stringify({ seed, style, seconds: 14, panels }, null, 1));
fs.writeFileSync(new URL(`./eye_key${suffix}.json`, import.meta.url), JSON.stringify(Object.fromEntries(entries.map((e, i) => ['ABC'[i], e.label])), null, 1));
console.log('wrote 3 shuffled panels');
