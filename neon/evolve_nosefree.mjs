// Round 2 Experiment 3B: Nose-Free Pure-Combat Evolution vs `kite` on stock `today('shoal', { extra, nose })`.
// ZERO harpoons, ZERO custom hardware, ZERO salvage — 100% pure flight + Rippers!
// Optimizes the 16-float nose-free genome directly against `kite` (2 independent evoSeeds: 42 & 1337),
// then validates the best evolved squad on 20 FRESH UNSEEN SEEDS (7101..7120) across all 6 bots,
// paired against its exact nose-locked control (`lockNose: true`) and stock `today:shoal`.
import { writeFileSync } from 'node:fs';
import { createWorld, fight, rng, clamp } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import { ALL_BOTS, getFullBot } from './common.mjs';
import { NF_LEN, makeNoseFreeBrain, describeNoseFree } from './nosefree_common.mjs';

function evalOnKite(genome, seeds, { lockNose = false } = {}) {
  let kills = 0, taken = 0, wins = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = fight({ world: w, brain: makeNoseFreeBrain(genome, { lockNose }), bot: getFullBot('kite'), seconds: 60 });
    if (r.died) kills++;
    if (r.won) wins++;
    taken += r.taken;
  }
  const n = seeds.length;
  // Fitness directly rewards killing kite + dealing damage to kite
  return {
    fit: (kills / n) * 200 + (taken / n),
    heroDied: kills / n,
    heroWin: wins / n,
    taken: +(taken / n).toFixed(1),
  };
}

function evolveVsKite(evoSeed, { popSize = 10, gens = 18 } = {}) {
  const rand = rng(evoSeed * 9973 + 17);
  const randG = () => Array.from({ length: NF_LEN }, () => rand() * 2 - 1);
  const mutate = (g, sig) => g.map(v => clamp(v + (rand() < 0.35 ? rand.gauss() * sig : 0), -1, 1));
  const cross = (a, b) => a.map((v, i) => rand() < 0.5 ? v : b[i]);

  // Seed initial population with sensible priors + random exploration
  let pop = [
    // Prior 1: wide two-sided cut-ahead sprint + nose evade + reload sprint
    [0.5, 0.4, 0.1, -0.3, 0.7, 0.7, 0.3, -0.6, 0.8, 0.8, 0.6, 0.5, 0.2, 0.5, 0.2, -0.5],
    // Prior 2: synchronized ambush behind rocks then collapse
    [0.3, 0.7, 0.2, -0.4, 0.9, 0.8, 0.9, -0.7, 0.9, 0.9, 0.8, -0.4, 0.5, 0.9, 0.4, 0.6],
    ...Array.from({ length: popSize - 2 }, randG),
  ];

  let bestEver = null;
  const history = [];

  for (let gen = 0; gen < gens; gen++) {
    // Rotate 4 training seeds each generation to prevent seed overfitting (seeds 301..340)
    const trainSeeds = [301 + (gen * 2) % 24, 302 + (gen * 2) % 24, 303 + (gen * 2) % 24, 304 + (gen * 2) % 24];
    const scored = pop.map(g => ({ g, ...evalOnKite(g, trainSeeds) }));
    scored.sort((a, b) => b.fit - a.fit);
    if (!bestEver || scored[0].fit > bestEver.fit) {
      bestEver = { g: scored[0].g.slice(), fit: scored[0].fit, gen, taken: scored[0].taken, heroDied: scored[0].heroDied };
    }
    history.push({ gen, bestFit: +scored[0].fit.toFixed(1), bestTaken: scored[0].taken, bestDied: scored[0].heroDied, meanTaken: +(scored.reduce((a, x) => a + x.taken, 0) / scored.length).toFixed(1) });
    if (gen % 3 === 0 || gen === gens - 1) {
      console.log(`  [evoSeed=${evoSeed}] gen ${String(gen).padStart(2)} | bestFit=${scored[0].fit.toFixed(1)} died=${Math.round(scored[0].heroDied * 100)}% taken=${scored[0].taken} meanTaken=${history[history.length - 1].meanTaken}`);
    }
    const sig = Math.max(0.10, 0.35 * (1 - gen / gens));
    const elites = scored.slice(0, 3).map(x => x.g);
    const next = [elites[0].slice(), elites[1].slice()];
    while (next.length < popSize) {
      const p1 = elites[Math.floor(rand() * elites.length)];
      const p2 = elites[Math.floor(rand() * elites.length)];
      next.push(mutate(rand() < 0.5 ? cross(p1, p2) : p1, sig));
    }
    pop = next;
  }
  return { evoSeed, best: bestEver, history };
}

console.log('=== Nose-Free Pure-Combat Evolution vs kite (ZERO harpoons, stock Shoal hulls) ===');
const run42 = evolveVsKite(42, { popSize: 10, gens: 16 });
const run1337 = evolveVsKite(1337, { popSize: 10, gens: 16 });

// Validate BOTH champions + nose-locked controls + stock today:shoal on 20 FRESH unseen seeds (7101..7120) across all 6 bots!
const valSeeds = Array.from({ length: 20 }, (_, i) => 7101 + i);

function validateArm(name, makeBrainFn) {
  const out = {};
  console.log(`\n--- VALIDATION (20 unseen seeds 7101..7120): ${name} ---`);
  for (const b of ALL_BOTS) {
    let win = 0, died = 0, taken = 0, destr = 0, sec = 0;
    for (const sd of valSeeds) {
      const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const r = fight({ world: w, brain: makeBrainFn(), bot: getFullBot(b), seconds: 65 });
      if (r.won) win++;
      if (r.died) died++;
      taken += r.taken;
      destr += r.kills;
      sec += r.t;
    }
    const n = valSeeds.length;
    out[b] = {
      heroWin: +(win / n).toFixed(3),
      heroDied: +(died / n).toFixed(3),
      taken: +(taken / n).toFixed(1),
      destroyed: +(destr / n).toFixed(2),
      seconds: +(sec / n).toFixed(1),
    };
    console.log(`  ${b.padEnd(8)} win=${String(Math.round(out[b].heroWin * 100)).padStart(3)}%  died=${String(Math.round(out[b].heroDied * 100)).padStart(3)}%  destr=${out[b].destroyed.toFixed(1)}  taken=${out[b].taken.toFixed(1).padStart(5)}  t=${out[b].seconds.toFixed(1)}s`);
  }
  return out;
}

const bestChamp = run42.best.fit >= run1337.best.fit ? run42 : run1337;
console.log('\nBest evolved nose-free genome (evoSeed=' + bestChamp.evoSeed + '):');
console.log(' ', describeNoseFree(bestChamp.best.g));

const valResults = {
  noseFree_42: validateArm('Evolved Nose-Free (evoSeed=42)', () => makeNoseFreeBrain(run42.best.g, { label: 'nf42', lockNose: false })),
  noseLocked_42: validateArm('PAIRED CONTROL: Same Genome, Nose-Locked (evoSeed=42)', () => makeNoseFreeBrain(run42.best.g, { label: 'nf42', lockNose: true })),
  noseFree_1337: validateArm('Evolved Nose-Free (evoSeed=1337)', () => makeNoseFreeBrain(run1337.best.g, { label: 'nf1337', lockNose: false })),
  noseLocked_1337: validateArm('PAIRED CONTROL: Same Genome, Nose-Locked (evoSeed=1337)', () => makeNoseFreeBrain(run1337.best.g, { label: 'nf1337', lockNose: true })),
  today_shoal: validateArm('Baseline: today:shoal (nose locked)', () => today('shoal')),
};

// Record comparison trace on seed 7101 vs kite (nose-free vs nose-locked)
const trFree = (() => {
  const w = createWorld({ seed: 7101, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = fight({ world: w, brain: makeNoseFreeBrain(bestChamp.best.g, { lockNose: false }), bot: getFullBot('kite'), seconds: 65, trace: 5 });
  return { ...r, seed: 7101, rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank) };
})();
const trLock = (() => {
  const w = createWorld({ seed: 7101, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = fight({ world: w, brain: makeNoseFreeBrain(bestChamp.best.g, { lockNose: true }), bot: getFullBot('kite'), seconds: 65, trace: 5 });
  return { ...r, seed: 7101, rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank) };
})();
writeFileSync(new URL('./trace_r2_nosefree_kite.json', import.meta.url), JSON.stringify(trFree));
writeFileSync(new URL('./trace_r2_noselock_kite.json', import.meta.url), JSON.stringify(trLock));

writeFileSync(new URL('./nosefree_results.json', import.meta.url), JSON.stringify({
  run42, run1337, bestEvoSeed: bestChamp.evoSeed, valSeeds, valResults,
  desc42: describeNoseFree(run42.best.g),
  desc1337: describeNoseFree(run1337.best.g),
}, null, 2));
console.log('\nSaved neon/nosefree_results.json and traces.');
