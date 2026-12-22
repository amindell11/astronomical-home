// Six seconds of each bet, player left out. Capture starts at the first hero fire tick.
import fs from 'node:fs';
import { run } from '../opus/r4/why.mjs';
import { foes, rocksNear } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
const VARIANT = { shoal: { funeral: true }, bastion: { relay: true }, veil: { survey: true } };
fs.mkdirSync(new URL('./strips15/', import.meta.url), { recursive: true });
for (const f of ['shoal', 'bastion', 'veil']) {
  const frames = []; let t0 = null;
  const frameOf = w => ({ t: +w.t.toFixed(2), ships: foes(w).map(s => [s.id, +s.x.toFixed(1), +s.y.toFixed(1), +s.yaw.toFixed(2), s.cmd.fire ? 1 : 0]), wrecks: w.ships.filter(s => s.side === 2 && s.alive).map(s => [+s.x.toFixed(1), +s.y.toFixed(1)]), ropes: w.tethers.map(r => [r.a.id, r.b.id]) });
  const r = run(650003, f, 'today', 'as is', { brain: () => ordinary(f + '-day', { mind: true, ...VARIANT[f] }), each: (S) => { const w = S.w; if (t0 === null && w.hero.cmd?.fire) t0 = w.t; if (t0 !== null && w.t - t0 <= 6.02 && w.tick % 5 === 0) frames.push(frameOf(w)); } });
  const C = { x: 0, y: 0 };
  const rocks = frames.length ? rocksNear({ density: 1, cells: new Map() }, C, 1) : [];
  // rocks from a fresh probe world are wrong; instead recover rocks near origin from the run world is gone.
  // Store frames only; renderer draws without rocks if absent (tracks + noses are the content).
  fs.writeFileSync(new URL(`./strips15/${f}.json`, import.meta.url), JSON.stringify({ faction: f, seed: 650003, ok: r.ok, frames }));
  console.log(f, 'ok', r.ok, 'frames', frames.length, 't0', t0);
}
