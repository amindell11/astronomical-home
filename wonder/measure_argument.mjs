// The argument: two crews, one shared object (Astra's r3 drum), opposite wants, nobody fighting the player.
// Usage: node wonder/measure_argument.mjs <both|Aonly|Bonly|neither> <N> <seed0> [out.json]
// Crew A wants drum angle phiA, crew B wants phiA + pi/2 (law 'one', Astra's own steer/utility).
// Controls set the other crew's law to 'free' (present, flying the stand ring, no plate work).
import fs from 'node:fs';
import { step, wrap } from '../petri/core.mjs';
import { defaults, world, beforeStep, afterStep } from '../astra/r3/world.mjs';

const [arm = 'both', N = 8, seed0 = 36901, outFile] = process.argv.slice(2);
const phiA = 0.6, phiB = phiA + Math.PI / 2;
const rows = [];
for (let i = 0; i < +N; i++) {
  const c = { ...defaults, n: 2, law: 'one', phi: phiA, angle: phiA + 0.8, density: 0.35, faction: 'bastion', N: 7, max: 0, ring: 55 };
  const w = world(+seed0 + i, c);
  w.effects = true;
  const crew = w.cohorts[0].filter(s => s.rank === 'minion').sort((a, b) => a.id - b.id);
  const rival = w.cohorts[0].find(s => s.rank === 'rival');
  if (rival) rival.law = 'free';
  const A = new Set(crew.slice(0, 3).map(s => s.id)), B = new Set(crew.slice(3, 6).map(s => s.id));
  for (const s of crew) {
    if (A.has(s.id)) { s.phi = phiA; s.law = arm === 'Bonly' || arm === 'neither' ? 'free' : 'one'; }
    if (B.has(s.id)) { s.phi = phiB; s.law = arm === 'Aonly' || arm === 'neither' ? 'free' : 'one'; }
  }
  const h = w.hero;
  let lastA = w.drum.a, path = 0, nearA = 0, nearB = 0, ticks = 0;
  const angles = [];
  while (w.t < 60) {
    h.x = 200; h.y = 200; h.vx = 0; h.vy = 0; h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    const pre = beforeStep(w, c);
    step(w);
    afterStep(w, pre, c);
    path += Math.abs(wrap(w.drum.a - lastA)); lastA = w.drum.a; ticks++;
    if (Math.abs(wrap(w.drum.a - phiA)) < 0.25) nearA++;
    if (Math.abs(wrap(w.drum.a - phiB)) < 0.25) nearB++;
    if (w.tick % 50 === 0) angles.push(+w.drum.a.toFixed(3));
  }
  const rims = w.events.filter(e => e.e === 'rim');
  rows.push({
    seed: +seed0 + i, finalA: +w.drum.a.toFixed(3),
    errA: +Math.abs(wrap(w.drum.a - phiA)).toFixed(3), errB: +Math.abs(wrap(w.drum.a - phiB)).toFixed(3),
    path: +path.toFixed(2), nearAFrac: +(nearA / ticks).toFixed(3), nearBFrac: +(nearB / ticks).toFixed(3),
    rimsA: rims.filter(e => A.has(e.by)).length, rimsB: rims.filter(e => B.has(e.by)).length,
    bumps: w.log.bumps, deaths: w.ships.filter(s => s.side === 1 && s !== w.cargo && !s.alive).length, angles,
  });
  console.log(`${arm} seed ${+seed0 + i} errA ${rows.at(-1).errA} errB ${rows.at(-1).errB} path ${rows.at(-1).path} nearA ${rows.at(-1).nearAFrac} nearB ${rows.at(-1).nearBFrac} rims ${rows.at(-1).rimsA}/${rows.at(-1).rimsB} bumps ${rows.at(-1).bumps} deaths ${rows.at(-1).deaths}`);
}
const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
console.log(`${arm} MEAN errA ${mean(rows.map(r => r.errA)).toFixed(2)} errB ${mean(rows.map(r => r.errB)).toFixed(2)} path ${mean(rows.map(r => r.path)).toFixed(1)} nearA ${mean(rows.map(r => r.nearAFrac)).toFixed(2)} nearB ${mean(rows.map(r => r.nearBFrac)).toFixed(2)} rims ${mean(rows.map(r => r.rimsA)).toFixed(1)}/${mean(rows.map(r => r.rimsB)).toFixed(1)} deaths ${mean(rows.map(r => r.deaths)).toFixed(2)}`);
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ arm, phiA, phiB, seeds: `${seed0}-${+seed0 + +N - 1}`, rows }, null, 1));
