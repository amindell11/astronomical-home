// Stricter version of Wonder's "ordinary day" test. Same hulls, same wrecks drifting in every panel, 10 s taken after they've been at it for 20 s, and a fourth kind with no business (today's Shoal with nobody to fight).
import fs from 'node:fs'; import { createHash } from 'node:crypto';
import { createWorld, step, foes, rng, makeShip } from '../petri/core.mjs'; import ordinary from '../wonder/brains/ordinary.mjs'; import today from '../petri/brains/today.mjs';
const kinds = ['shoal-day', 'bastion-day', 'veil-day', 'none'], plan = []; for (let r = 0; r < 4; r++) for (const k of kinds) plan.push([k, 35701 + plan.length]);
const E = plan.map(([k, seed]) => {
  const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 4, rivals: 0 }, range: 30 }), b = k === 'none' ? today('shoal') : ordinary(k);
  w.hero.x = 400; w.hero.y = 400; w.hero.hull = 1e6; let W = null;
  const pin = () => { for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; } };
  pin(); b.act(w, foes(w)); W = b.state?.wrecks?.length ? b.state.wrecks : null;
  if (!W) { const rand = rng(seed * 31337 + 5); W = []; for (let i = 0; i < 3; i++) { const a = rand() * 2 * Math.PI, r = 14 + rand() * 18, s = makeShip(w, 500 + i, 2, 'salvage', 'ValisMinion', 'LightRippers', Math.cos(a) * r, Math.sin(a) * r, a); s.d = { ...s.d, hull: 1e5, linearDrag: .25 }; s.hull = 1e5; w.ships.push(s); W.push(s); } }
  const T = foes(w).map(s => ({ s, p: [] })), D = W.map(s => ({ s, p: [] }));
  while (w.t < 30) { pin(); w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; for (const s of W) s.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    if (w.t >= 20 && w.tick % 8 === 0) for (const o of [...T, ...D]) o.p.push([+o.s.x.toFixed(2), +o.s.y.toFixed(2)]); }
  return { k, ships: T.map(o => o.p), wrecks: D.map(o => o.p), rocks: [...w.cells.values()].flat().map(r => [r.x, r.y, r.r]) };
});
let h = parseInt(createHash('sha1').update(String(process.hrtime.bigint())).digest('hex').slice(0, 7), 16); const rand = rng(h); for (let i = E.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [E[i], E[j]] = [E[j], E[i]]; }
fs.writeFileSync('out/ordinary_strict_key.json', JSON.stringify(E.map(e => e.k))); fs.writeFileSync('out/ordinary_strict.json', JSON.stringify(E.map(({ k, ...e }) => e)));
