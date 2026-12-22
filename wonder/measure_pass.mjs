// Wonder copy of the photograph measure, extended to run static vs pass vs pass2 with explicit seed blocks.
// Usage: node wonder/measure_pass.mjs <static|pass|pass2> <need> <N> <seed0> <bots> [density]
import { createWorld, step, foes, over } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import photograph from '../lead/brains/photograph.mjs';
import pass from './brains/pass.mjs';
import pass2 from './brains/pass2.mjs';
const [which = 'pass', need = 1.6, N = 16, seed0 = 1001, bots = 'kite', density = 0.35] = process.argv.slice(2);
for (const b of bots.split(',')) {
  let win = 0, photo = 0, died = 0, timeo = 0, t = 0, taken = 0, gotEnd = 0;
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: +density, team: { faction: 'veil', minions: 4, rivals: 1 } });
    const brain = which === 'static' ? photograph('photo', { need: +need }) : which === 'pass2' ? pass2('pass2', { need: +need }) : pass('pass', { need: +need }), bot = BOTS[b]();
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); }
    if (w.verdict) photo++; else if (!w.hero.alive) died++; else if (over(w)) win++; else timeo++;
    t += w.t; taken += w.hero.taken; gotEnd += brain.state?.got ?? 0;
  }
  const pc = x => (100 * x / +N).toFixed(0).padStart(3) + '%';
  console.log(`${which.padEnd(6)} need ${need} seed0 ${seed0} ${b.padEnd(7)} youwin ${pc(win)} photographed ${pc(photo)} killed ${pc(died)} timeout ${pc(timeo)} ${(t / +N).toFixed(1)}s taken ${(taken / +N).toFixed(0)} meanGot ${(gotEnd / +N).toFixed(2)}`);
}
