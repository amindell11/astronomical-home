// Wonder round 8 measure for ghostphoto. Usage: node wonder/measure_ghost.mjs <ghost|strict> <need> <N> <seed0> <bots> [density]
// Polls brain state each tick for ghost-pair seconds and mean belief error of non-seeing pair members.
import { createWorld, step, foes, over, DT } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import ghostphoto from './brains/ghostphoto.mjs';
const [which = 'ghost', need = 4.5, N = 16, seed0 = 5001, bots = 'cover,eclipse,circle,kite', density = 0.6] = process.argv.slice(2);
for (const b of bots.split(',')) {
  let win = 0, photo = 0, died = 0, timeo = 0, t = 0, taken = 0, gotGhost = 0, ghostSec = 0, errSum = 0, errN = 0, photoWithGhost = 0;
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: +density, team: { faction: 'veil', minions: 4, rivals: 1 } });
    const brain = ghostphoto(which, { need: +need }), bot = BOTS[b]();
    while (w.t < 90 && !over(w)) {
      bot.act(w, w.hero); brain.act(w, foes(w));
      if (brain.state?.pairGhost) { ghostSec += DT; for (const be of brain.state.beliefs) if (!be.sees && brain.state.pair?.some(s => s.id === be.id)) { errSum += Math.hypot(be.x - w.hero.x, be.y - w.hero.y); errN++; } }
      step(w);
    }
    if (w.verdict) { photo++; if ((brain.state?.gotGhost ?? 0) >= 0.5) photoWithGhost++; } else if (!w.hero.alive) died++; else if (over(w)) win++; else timeo++;
    t += w.t; taken += w.hero.taken; gotGhost += brain.state?.gotGhost ?? 0;
  }
  const pc = x => (100 * x / +N).toFixed(0).padStart(3) + '%';
  console.log(`${which.padEnd(6)} need ${need} seed0 ${seed0} dens ${density} ${b.padEnd(7)} youwin ${pc(win)} photographed ${pc(photo)} killed ${pc(died)} timeout ${pc(timeo)} ${(t / +N).toFixed(1)}s taken ${(taken / +N).toFixed(0)} ghostPair ${(ghostSec / +N).toFixed(2)}s/fight ghostGot ${(gotGhost / +N).toFixed(2)}/fight photoWithGhost>=0.5 ${photoWithGhost}/${photo} ghostErr ${errN ? (errSum / errN).toFixed(1) : '-'}u`);
}
