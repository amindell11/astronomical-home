// Frames of one job for pictures. node shot.mjs <seed> <world> <pilot> <out.json>
import { writeFileSync } from 'node:fs'; import { rocksNear, foes } from '../../petri/core.mjs'; import { run } from './e21_job.mjs';
const [seed, world, pilot, out] = process.argv.slice(2), fr = []; let R = null, J0 = null;
const r = run(+seed, world, pilot, { each: (w, b, J) => { R ??= rocksNear(w, { x: 0, y: 0 }, 130).map(k => [k.x, k.y, k.r]); J0 = J; if (w.tick % 5 === 0) fr.push({ t: w.t, h: [w.hero.x, w.hero.y, w.hero.yaw, Math.abs(w.hero.cmd.thrust) + Math.abs(w.hero.cmd.strafe) > 0.2 ? 1 : 0], d: b.net?.you ? b.doubt(w) : 0, s: w.ships.filter(s => s.side === 1).map(s => s.alive ? [s.id, s.x, s.y, s.yaw] : null).filter(Boolean), m: (w.flares ?? []).filter(f => f.alive).map(f => [f.x, f.y]), q: w.shots.map(q => [q.x, q.y, q.by.side]) }); } });
writeFileSync(out, JSON.stringify({ r, fr, rocks: R, stops: J0.stops.map(s => [s.x, s.y]) })); console.log(JSON.stringify(r));
