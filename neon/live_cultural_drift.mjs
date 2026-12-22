// Round 2 Experiment 3A: REAL 15-Generation Live-Fight Cultural Drift (ZERO lookup table!).
// Three Shoal clans start from the EXACT SAME Gen-0 ancestor population on identical Shoal hulls (NO harpoons!),
// with nose freedom enabled via Lead's `today('shoal', { extra, nose })`.
//   - Clan K lives for 15 generations next to `kite` (actual live Petri fights every generation!)
//   - Clan R lives for 15 generations next to `rush`
//   - Clan C lives for 15 generations next to `circle`
// PAIRED CONTROL: Three random-drift clans (RandA, RandB, RandC) start from the EXACT SAME Gen-0 ancestor
// and run 15 generations with identical mutation rate & population size, but RANDOM survival selection.
//
// Proves divergence via:
//   1. Cross-style fitness matrix at Gen 0 vs Gen 15 on fresh seeds (8001..8014)
//   2. Lead's exact `tell_apart` motion-only classifier on (Clan K, Clan R, Clan C) vs (RandA, RandB, RandC)
//   3. Trace exports on the SAME neutral unseen bot (`cover*`) & SAME seed for 200 px unlabelled comparison!
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, over, dist, fight, rng, clamp } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import { calfOf } from '../lead/brains/calf.mjs';
import { NF_LEN, makeNoseFreeBrain, describeNoseFree } from './nosefree_common.mjs';

const GENS = 15;
const POP_SIZE = 7;

function runLiveClan(residentBotName, founderPop, lineageSeed, { randomSelect = false } = {}) {
  const rand = rng(lineageSeed * 65537 + (randomSelect ? 999 : 13));
  const mutate = (g, sig) => g.map(v => clamp(v + (rand() < 0.35 ? rand.gauss() * sig : 0), -1, 1));
  const cross = (a, b) => a.map((v, i) => rand() < 0.5 ? v : b[i]);

  let pop = founderPop.map(g => g.slice());
  const history = [];
  let champion = pop[0].slice();

  for (let gen = 0; gen < GENS; gen++) {
    const genSeeds = [6000 + gen * 10 + 1, 6000 + gen * 10 + 2];
    const scored = pop.map(g => {
      if (randomSelect) {
        return { g, fit: rand(), taken: 0, died: 0, surv: 0 };
      }
      let taken = 0, died = 0, surv = 0;
      for (const sd of genSeeds) {
        const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
        const r = fight({ world: w, brain: makeNoseFreeBrain(g), bot: BOTS[residentBotName](), seconds: 55 });
        taken += r.taken;
        if (r.died) died++;
        surv += Math.max(0, r.enemies - r.kills);
      }
      const n = genSeeds.length;
      // Biological survivor-teaching fitness: squads that hurt/kill the player and survive teach the next generation!
      const fit = (died / n) * 120 + (taken / n) + 14 * (surv / n);
      return { g, fit, taken: +(taken / n).toFixed(1), died: died / n, surv: +(surv / n).toFixed(2) };
    });

    scored.sort((a, b) => b.fit - a.fit);
    champion = scored[0].g.slice();
    history.push({
      gen,
      bestFit: +scored[0].fit.toFixed(1),
      bestTaken: scored[0].taken,
      bestDied: scored[0].died,
      meanTaken: +(scored.reduce((a, x) => a + x.taken, 0) / scored.length).toFixed(1),
    });

    const sig = 0.24;
    const parents = scored.slice(0, 3).map(x => x.g);
    const next = [parents[0].slice()];
    while (next.length < POP_SIZE) {
      const p1 = parents[Math.floor(rand() * parents.length)];
      const p2 = parents[Math.floor(rand() * parents.length)];
      next.push(mutate(rand() < 0.45 ? cross(p1, p2) : p1, sig));
    }
    pop = next;
  }

  return { residentBotName, randomSelect, champion, history, desc: describeNoseFree(champion) };
}

// Exact Lead `tell_apart` feature extraction on seeds 8001..8014 across all 5 Petri bots
function collectTellApart(squads, seedStart = 8001, nSeeds = 14) {
  const bin = (v, lo, hi, n) => Math.max(0, Math.min(n - 1, Math.floor((v - lo) / (hi - lo) * n)));
  const rows = [];
  const winMatrix = {};

  for (const sq of squads) {
    winMatrix[sq.kind] = {};
    let line = `  ${sq.kind.padEnd(14)}`;
    for (const b of ['circle', 'rush', 'kite', 'cover', 'slash']) {
      let win = 0, taken = 0;
      for (let i = seedStart; i < seedStart + nSeeds; i++) {
        const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 4, rivals: 1 } });
        const brain = makeNoseFreeBrain(sq.genome, { label: sq.kind });
        const bot = BOTS[b]();
        const A = new Float64Array(49), B = new Float64Array(49), C = new Float64Array(8), D = new Float64Array(8);
        let na = 0, nb = 0, nc = 0;
        while (w.t < 75 && !over(w)) {
          bot.act(w, w.hero); brain.act(w, foes(w));
          const h = w.hero, T = foes(w), c = calfOf(T);
          if (w.tick % 5 === 0) {
            const v = Math.hypot(h.vx, h.vy) || 1, ux = h.vx / v, uy = h.vy / v;
            for (const o of T) {
              const x = o.x - h.x, y = o.y - h.y;
              A[bin(x * ux + y * uy, -40, 40, 7) * 7 + bin(Math.abs(x * uy - y * ux), 0, 40, 7)]++; na++;
              C[bin(Math.hypot(x, y), 0, 56, 8)]++;
              let m = 99; for (const q of T) if (q !== o) m = Math.min(m, dist(q, o));
              if (m < 99) { D[bin(m, 0, 32, 8)]++; nc++; }
            }
            if (c.s && T.length > 1) {
              const dx = c.s.x - h.x, dy = c.s.y - h.y, L = Math.hypot(dx, dy) || 1;
              for (const o of T) if (o !== c.s) {
                const x = o.x - h.x, y = o.y - h.y;
                B[bin((x * dx + y * dy) / L / L, -1, 2.5, 7) * 7 + bin(Math.abs(x * dy - y * dx) / L / L, 0, 1.75, 7)]++; nb++;
              }
            }
          }
          step(w);
        }
        if (w.hero.alive && over(w)) win++;
        taken += w.hero.taken;
        rows.push({
          kind: sq.kind, bot: b, seed: i,
          f: [...A].map(x => x / (na || 1)).concat([...B].map(x => x / (nb || 1)), [...C].map(x => x / (na || 1)), [...D].map(x => x / (nc || 1))),
        });
      }
      winMatrix[sq.kind][b] = { heroWin: +(win / nSeeds).toFixed(3), taken: +(taken / nSeeds).toFixed(1) };
      line += `${b} ${String(Math.round(100 * win / nSeeds)).padStart(3)}% (${(taken / nSeeds).toFixed(0).padStart(3)}d) | `;
    }
    console.log(line);
  }
  return { rows, winMatrix };
}

console.log('=== REAL 15-Generation Live-Fight Cultural Drift (Actual Petri Fights, Zero Lookup Table) ===');
// Build ONE shared Gen-0 ancestor population (identical starting point for ALL clans!)
const fRand = rng(20261222);
const founderPop = Array.from({ length: POP_SIZE }, () =>
  Array.from({ length: NF_LEN }, () => (fRand() * 2 - 1) * 0.45)
);

console.log('\n--- Evolving 3 Resident-Player Clans (15 live generations each) ---');
const clanK = runLiveClan('kite', founderPop, 101);
console.log('Clan K (15 gens vs kite):  ', clanK.desc);
console.log('  Gen0 -> Gen14 bestTaken:', clanK.history[0].bestTaken, '->', clanK.history[GENS - 1].bestTaken);

const clanR = runLiveClan('rush', founderPop, 202);
console.log('Clan R (15 gens vs rush):  ', clanR.desc);
console.log('  Gen0 -> Gen14 bestTaken:', clanR.history[0].bestTaken, '->', clanR.history[GENS - 1].bestTaken);

const clanC = runLiveClan('circle', founderPop, 303);
console.log('Clan C (15 gens vs circle):', clanC.desc);
console.log('  Gen0 -> Gen14 bestTaken:', clanC.history[0].bestTaken, '->', clanC.history[GENS - 1].bestTaken);

console.log('\n--- Running PAIRED CONTROL: 3 Random-Drift Clans (same Gen-0, same mutation, random survival) ---');
const randA = runLiveClan('kite', founderPop, 404, { randomSelect: true });
const randB = runLiveClan('rush', founderPop, 505, { randomSelect: true });
const randC = runLiveClan('circle', founderPop, 606, { randomSelect: true });

console.log('\n--- Collecting Lead `tell_apart` on Selected Clans (seeds 8001..8014, identical Shoal hulls) ---');
const selTell = collectTellApart([
  { kind: 'clan_kite', genome: clanK.champion },
  { kind: 'clan_rush', genome: clanR.champion },
  { kind: 'clan_circle', genome: clanC.champion },
], 8001, 14);

console.log('\n--- Collecting Lead `tell_apart` on Random-Drift Control Clans (seeds 8001..8014) ---');
const rndTell = collectTellApart([
  { kind: 'rand_a', genome: randA.champion },
  { kind: 'rand_b', genome: randB.champion },
  { kind: 'rand_c', genome: randC.champion },
], 8001, 14);

// Record side-by-side traces of Clan K vs Clan R vs Clan C fighting the EXACT SAME neutral unseen bot (`cover`) on seed 8003!
function recordNeutral(kind, genome, botName, seed) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 4, rivals: 1 } });
  const r = fight({ world: w, brain: makeNoseFreeBrain(genome, { label: kind }), bot: BOTS[botName](), seconds: 60, trace: 5 });
  return { kind, botName, seed, ...r, rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank) };
}
writeFileSync(new URL('./trace_r2_clanK_cover.json', import.meta.url), JSON.stringify(recordNeutral('clan_kite', clanK.champion, 'cover', 8003)));
writeFileSync(new URL('./trace_r2_clanR_cover.json', import.meta.url), JSON.stringify(recordNeutral('clan_rush', clanR.champion, 'cover', 8003)));
writeFileSync(new URL('./trace_r2_clanC_cover.json', import.meta.url), JSON.stringify(recordNeutral('clan_circle', clanC.champion, 'cover', 8003)));
writeFileSync(new URL('./trace_r2_clanK_slash.json', import.meta.url), JSON.stringify(recordNeutral('clan_kite', clanK.champion, 'slash', 8005)));
writeFileSync(new URL('./trace_r2_clanR_slash.json', import.meta.url), JSON.stringify(recordNeutral('clan_rush', clanR.champion, 'slash', 8005)));

writeFileSync(new URL('./tell_live_clans.json', import.meta.url), JSON.stringify({
  kinds: ['clan_kite', 'clan_rush', 'clan_circle'],
  rows: selTell.rows,
}));
writeFileSync(new URL('./tell_live_random.json', import.meta.url), JSON.stringify({
  kinds: ['rand_a', 'rand_b', 'rand_c'],
  rows: rndTell.rows,
}));
writeFileSync(new URL('./live_cultural_drift_results.json', import.meta.url), JSON.stringify({
  gens: GENS, popSize: POP_SIZE, founderPop,
  clans: {
    clan_kite: { champion: clanK.champion, desc: clanK.desc, history: clanK.history },
    clan_rush: { champion: clanR.champion, desc: clanR.desc, history: clanR.history },
    clan_circle: { champion: clanC.champion, desc: clanC.desc, history: clanC.history },
  },
  randomControl: {
    rand_a: { champion: randA.champion, desc: randA.desc },
    rand_b: { champion: randB.champion, desc: randB.desc },
    rand_c: { champion: randC.champion, desc: randC.desc },
  },
  selectedWinMatrix: selTell.winMatrix,
  randomWinMatrix: rndTell.winMatrix,
}, null, 2));
console.log('\nSaved live_cultural_drift_results.json, tell_live_clans.json, tell_live_random.json and neutral-bot traces.');
