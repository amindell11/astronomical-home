// Pre-notice tracks for the ordinary-day brains: ten seconds before anyone sees the player.
// Identical hulls and counts in every panel. The hero sits far outside sight range and never fires;
// each ship's perceived hero is pinned to itself so the base combat cost has no target to orbit.
// Panel order details go only to the key file and are not printed.
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';

const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
const segD = (q, A, B) => {
  const dx = B.x - A.x, dy = B.y - A.y, L = dx * dx + dy * dy || 1e-9;
  const u = Math.min(1, Math.max(0, ((q.x - A.x) * dx + (q.y - A.y) * dy) / L));
  return Math.hypot(q.x - A.x - dx * u, q.y - A.y - dy * u);
};
const labels = ['shoal-day', 'bastion-day', 'veil-day'];
const plan = [];
for (let r = 0; r < 4; r++) for (const lab of labels) plan.push([lab, 35601 + plan.length]);
const metrics = { 'shoal-day': [], 'bastion-day': [], 'veil-day': [] };
const entries = plan.map(([label, seed]) => {
  const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 4, rivals: 0 }, range: 30 });
  const brain = ordinary(label);
  w.hero.x = 140; w.hero.y = 140; w.hero.hull = 1e6;
  w.briefing = { t: 0, x: 140, y: 140, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  brain.act(w, foes(w));
  const S = brain.state;
  const metric0 = label === 'shoal-day' ? S.wrecks.reduce((a, v) => a + dist(v, S.pile), 0) / S.wrecks.length : null;
  const hero = [], ships = new Map(foes(w).map(s => [s.id, []]));
  const extras = new Map(S.wrecks.map(s => [s.id, []]));
  while (w.t < 10) {
    for (const s of foes(w)) s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 };
    w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    brain.act(w, foes(w)); step(w);
    if (w.tick % 10 === 0) {
      hero.push([+w.hero.x.toFixed(2), +w.hero.y.toFixed(2)]);
      for (const s of foes(w)) ships.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]);
      for (const s of S.wrecks) extras.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2)]);
    }
  }
  if (label === 'shoal-day') metrics[label].push(+(metric0 - S.wrecks.reduce((a, v) => a + dist(v, S.pile), 0) / S.wrecks.length).toFixed(2));
  if (label === 'bastion-day') metrics[label].push(+(foes(w).reduce((a, s) => a + segD(s, S.A, S.B), 0) / foes(w).length).toFixed(2));
  if (label === 'veil-day') {
    const F = foes(w); let best = 0;
    for (let i = 0; i < F.length; i++) for (let j = i + 1; j < F.length; j++) best = Math.max(best, cross(F[i].x - S.S.x, F[i].y - S.S.y, F[j].x - S.S.x, F[j].y - S.S.y));
    metrics[label].push(+best.toFixed(3));
  }
  return { label, hero, ships: [...ships.values()], extras: [...extras.values()], rocks: [...w.cells.values()].flat().map(r => ({ x: r.x, y: r.y, r: r.r })) };
});
const rand = rng(20261222);
for (let i = entries.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [entries[i], entries[j]] = [entries[j], entries[i]]; }
const panels = entries.map((e, i) => ({ n: String(i + 1).padStart(2, '0'), hero: e.hero, ships: e.ships, extras: e.extras, rocks: e.rocks }));
fs.mkdirSync(new URL('./blind2/', import.meta.url), { recursive: true });
fs.writeFileSync(new URL('./blind2_tracks.json', import.meta.url), JSON.stringify({ seconds: 10, panels }, null, 1));
fs.writeFileSync(new URL('./blind2_key.json', import.meta.url), JSON.stringify(Object.fromEntries(entries.map((e, i) => [String(i + 1).padStart(2, '0'), e.label])), null, 1));
fs.writeFileSync(new URL('./ordinary_metrics.json', import.meta.url), JSON.stringify({ seeds: '35601-35612', note: 'shoal: mean wreck-to-pile distance closed in 10 s (u). bastion: mean final distance to line (u). veil: final best pair cross on subject.', metrics }, null, 1));
console.log('generated', JSON.stringify(metrics));
