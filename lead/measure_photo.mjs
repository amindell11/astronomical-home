import { createWorld, step, foes, over, DT } from '../petri/core.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import photograph from './brains/photograph.mjs'; import today from '../petri/brains/today.mjs';
const [arg = 'photo', N = 12, need = 9, density = 0.35, seed0 = 301, bots = 'circle,rush,kite,cover,slash'] = process.argv.slice(2);
for (const b of bots.split(',')) { let win = 0, photo = 0, died = 0, t = 0, rate = 0, n = 0, taken = 0;
  for (let i = 0; i < +N; i++) { const w = createWorld({ seed: +seed0 + i, density: +density, team: { faction: 'veil', minions: 4, rivals: 1 } }), brain = arg === 'today' ? today('veil') : photograph(arg, { need: +need }), bot = BOTS[b]();
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); if (brain.state) { rate += brain.state.rate; n++; } step(w); }
    if (w.verdict) photo++; else if (!w.hero.alive) died++; else if (over(w)) win++; t += w.t; taken += w.hero.taken; }
  console.log(`${arg.padEnd(6)} need ${need} ${b.padEnd(7)} you win ${(100 * win / N).toFixed(0).padStart(3)}%  photographed ${(100 * photo / N).toFixed(0).padStart(3)}%  killed ${(100 * died / N).toFixed(0).padStart(3)}%  ${(t / N).toFixed(0)}s  taken ${(taken / N).toFixed(0)}  mean pair quality ${n ? (rate / n).toFixed(2) : '-'}`); }
