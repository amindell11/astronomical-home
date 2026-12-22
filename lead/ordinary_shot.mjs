// What happens when you do pick the fight? Busy squads against the same player styles as today's. node ordinary_shot.mjs <faction> <N> <seed0>
import { createWorld, step, foes, dist } from '../petri/core.mjs'; import ordinary from '../wonder/brains/ordinary.mjs'; import today from '../petri/brains/today.mjs'; import { getR3Player } from '../neon/r3_harness.mjs';
const [f, N, s0] = [process.argv[2], +process.argv[3], +process.argv[4]];
for (const [n, mk] of [['today', () => today(f)], ['busy', () => ordinary(f + '-day')]]) for (const p of ['kite49', 'flank_behind', 'rush', 'circle']) { let c = 0, d = 0, t = 0, dmg = 0;
  for (let i = 0; i < N; i++) { const w = createWorld({ seed: s0 + i, density: .35, team: { faction: f, minions: 3, rivals: 1 } }), b = mk(), h = getR3Player(p, b); while (w.t < 90 && w.hero.alive && foes(w).length) { h.act(w, w.hero); b.act(w, foes(w)); step(w); } d += !w.hero.alive; c += w.hero.alive && !foes(w).length; t += w.t; dmg += w.hero.taken; }
  console.log(f.padEnd(8), n.padEnd(6), p.padEnd(13), `clears ${Math.round(100 * c / N)}%  dies ${Math.round(100 * d / N)}%  ${(t / N).toFixed(0)} s  damage ${(dmg / N).toFixed(0)}`); }
