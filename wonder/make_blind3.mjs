// Pre-notice tracks, third sheet. Identical hulls and counts; identical drifting wrecks in every panel;
// ten seconds taken after twenty seconds of work. Panel order details go only to the key file.
import fs from 'node:fs';
import { createWorld, step, foes, rng, makeShip } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';

const kinds = ['shoal-day', 'bastion-day', 'veil-day', 'shoal-race'];
const plan = [];
for (let r = 0; r < 4; r++) for (const k of kinds) plan.push([k, 37101 + plan.length]);
const entries = plan.map(([label, seed]) => {
  const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 4, rivals: 0 }, range: 30 });
  const brain = ordinary(label);
  w.hero.x = 400; w.hero.y = 400; w.hero.hull = 1e6;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  brain.act(w, foes(w));
  let W = brain.state.wrecks?.length ? brain.state.wrecks : null;
  if (!W) {
    const rand = rng(seed * 31337 + 5); W = [];
    for (let i = 0; i < 3; i++) {
      const a = rand() * 2 * Math.PI, r = 14 + rand() * 18;
      const s = makeShip(w, 500 + i, 2, 'salvage', 'ValisMinion', 'LightRippers', Math.cos(a) * r, Math.sin(a) * r, a);
      s.side = 2; s.d = { ...s.d, hull: 1e5, linearDrag: 0.25 }; s.hull = 1e5;
      w.ships.push(s); W.push(s);
    }
  }
  const ships = new Map(foes(w).map(s => [s.id, []]));
  const extras = new Map(W.map(s => [s.id, []]));
  while (w.t < 30) {
    for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
    w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    brain.act(w, foes(w));
    for (const s of foes(w)) s.cmd.fire = false;
    step(w);
    if (w.t >= 20 && w.tick % 8 === 0) {
      for (const s of foes(w)) ships.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]);
      for (const s of W) extras.get(s.id)?.push([+s.x.toFixed(2), +s.y.toFixed(2)]);
    }
  }
  return { label, ships: [...ships.values()], extras: [...extras.values()], rocks: [...w.cells.values()].flat().map(r => ({ x: r.x, y: r.y, r: r.r })) };
});
const rand = rng(987654321);
for (let i = entries.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [entries[i], entries[j]] = [entries[j], entries[i]]; }
const panels = entries.map((e, i) => ({ n: String(i + 1).padStart(2, '0'), ships: e.ships, extras: e.extras, rocks: e.rocks }));
fs.mkdirSync(new URL('./blind3/', import.meta.url), { recursive: true });
fs.writeFileSync(new URL('./blind3_tracks.json', import.meta.url), JSON.stringify({ seconds: '20-30', panels }, null, 1));
fs.writeFileSync(new URL('./blind3_key.json', import.meta.url), JSON.stringify(Object.fromEntries(entries.map((e, i) => [String(i + 1).padStart(2, '0'), e.label])), null, 1));
console.log('generated');
