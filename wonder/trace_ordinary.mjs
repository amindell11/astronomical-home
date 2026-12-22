// Diagnostic: per-wreck distance to pile over time for one ordinary-day seed, player absent.
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
const [label = 'shoal-day', seed = 35601] = process.argv.slice(2);
const w = createWorld({ seed: +seed, density: 0.35, team: { faction: 'shoal', minions: 4, rivals: 0 }, range: 30 });
const brain = ordinary(label);
w.hero.x = 140; w.hero.y = 140; w.hero.hull = 1e6;
w.briefing = { t: 0, x: 140, y: 140, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
brain.act(w, foes(w));
const S = brain.state;
console.log('pile', S.pile, 'wrecks', S.wrecks.map(v => [v.x.toFixed(0), v.y.toFixed(0), dist(v, S.pile).toFixed(0)]));
while (w.t < 20) {
  for (const s of foes(w)) s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 };
  w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  brain.act(w, foes(w)); step(w);
  if (w.tick % 100 === 0) console.log(`t ${w.t.toFixed(0)}`, S.wrecks.map(v => dist(v, S.pile).toFixed(1)).join(' '), 'shipsToWreck', foes(w).map(s => Math.min(...S.wrecks.map(v => dist(s, v))).toFixed(0)).join(','));
}
