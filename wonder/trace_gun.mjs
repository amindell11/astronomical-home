// Diagnostic: why doesn't the staring squad return fire at a kiter? Per-second nearest-ship state.
import { createWorld, step, foes, dist, perceive, lead, headingOf, wrap } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
const [f = 'bastion', seed = 610201, p = 'kite49'] = process.argv.slice(2);
const w = createWorld({ seed: +seed, density: 0.35, team: { faction: f, minions: 3, rivals: 1 } });
const b = ordinary(f + '-day', { mind: true }), h = getR3Player(p, b);
let foeShots = 0;
while (w.t < 12 && w.hero.alive && foes(w).length) {
  h.act(w, w.hero); b.act(w, foes(w));
  foeShots += foes(w).filter(s => s.cmd.fire).length ? 1 : 0;
  if (w.tick % 50 === 0) {
    const F = foes(w).slice().sort((a, c) => dist(a, w.hero) - dist(c, w.hero));
    const s = F[0], per = perceive(w, s), L = lead(s, per, s.gun.speed), head = headingOf(L.x - s.x, L.y - s.y);
    console.log(`t ${w.t.toFixed(0)} near id${s.id} dHero ${dist(s, w.hero).toFixed(0)} range ${s.gun.range} sees ${s.seesFoe} sinceHit ${s.sinceHit.toFixed(1)} hull ${s.hull.toFixed(0)} yawErr ${(Math.abs(wrap(head - s.yaw)) * 57.3).toFixed(1)}deg fireTicks ${foeShots} heroDmg ${w.hero.taken.toFixed(0)} foes ${F.length}`);
  }
  step(w);
}
console.log('done t', w.t.toFixed(1), 'hero alive', w.hero.alive, 'foes', foes(w).length);
