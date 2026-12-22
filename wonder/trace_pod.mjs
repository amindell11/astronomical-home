// Diagnostic trace for the pod fights: pod position, hero distance, crew distance, once a second.
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import carryover from './brains/carryover.mjs';
const [arm = 'pod-mid', seed = 35021, bname = 'kite'] = process.argv.slice(2);
const w = createWorld({ seed: +seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'bastion', rivals: 1, minions: 4 } });
const brain = carryover(arm), bot = BOTS[bname]();
while (w.t < 30 && w.hero.alive && !w.verdict) {
  bot.act(w, w.hero); brain.act(w, foes(w)); step(w);
  if (w.tick % 50 === 0) {
    const P = brain.state.pod, crew = foes(w);
    const cd = crew.length ? Math.min(...crew.map(s => dist(s, P))).toFixed(1) : '-';
    console.log(`t ${w.t.toFixed(0)} pod ${P.x.toFixed(1)},${P.y.toFixed(1)} v ${Math.hypot(P.vx, P.vy).toFixed(1)} heroD ${dist(w.hero, P).toFixed(1)} crewD ${cd} crew ${crew.length} heroHull ${w.hero.hull.toFixed(0)}`);
  }
  if (!foes(w).length) break;
}
console.log('verdict', w.verdict, 't', w.t.toFixed(1));
