// Measure today.mjs baselines (shoal, bastion, veil) across all 6 bots on test seeds 101..110,
// plus benchmark speed of fast training bots for MAP-Elites.
import { writeFileSync } from 'node:fs';
import { createWorld } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import { ALL_BOTS, TRAIN_BOTS, getFullBot, makeFastTrainBot, makeGenomeBrain, runInstrumentedFight, GENOME_LEN } from './common.mjs';

const TEST_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110];
const FACTIONS = ['shoal', 'bastion', 'veil'];

const results = {};
const t0 = Date.now();
for (const fac of FACTIONS) {
  results[fac] = {};
  console.log(`\n=== today:${fac} (1 rival + 3 minions, seeds 101..110) ===`);
  for (const botName of ALL_BOTS) {
    let wins = 0, deaths = 0, taken = 0, tSum = 0, kills = 0, cf = 0, bu = 0, rHero = 0;
    for (const seed of TEST_SEEDS) {
      const w = createWorld({ seed, density: 0.35, team: { faction: fac, minions: 3, rivals: 1 } });
      const r = runInstrumentedFight({ world: w, brain: today(fac), bot: getFullBot(botName), seconds: 45 });
      if (r.won) wins++;
      if (r.died) deaths++;
      taken += r.taken; tSum += r.t; kills += r.kills; cf += r.bdCrossfire; bu += r.bdBurst; rHero += r.rockDmgToHero;
    }
    const n = TEST_SEEDS.length;
    results[fac][botName] = {
      heroWinRate: +(wins / n).toFixed(2),
      heroDeathRate: +(deaths / n).toFixed(2),
      meanTaken: +(taken / n).toFixed(1),
      meanTime: +(tSum / n).toFixed(1),
      meanKills: +(kills / n).toFixed(2),
      bdCrossfire: +(cf / n).toFixed(3),
      bdBurst: +(bu / n).toFixed(3),
      rockDmgToHero: +(rHero / n).toFixed(1),
    };
    const m = results[fac][botName];
    console.log(
      `  ${botName.padEnd(7)} heroWin=${(m.heroWinRate*100).toFixed(0).padStart(3)}%  died=${(m.heroDeathRate*100).toFixed(0).padStart(3)}%  taken=${m.meanTaken.toFixed(1).padStart(5)}  t=${m.meanTime.toFixed(1).padStart(4)}s  CF=${m.bdCrossfire.toFixed(2)}  Burst=${m.bdBurst.toFixed(2)}  rock=${m.rockDmgToHero.toFixed(1)}`
    );
  }
}
writeFileSync(new URL('./baseline_today.json', import.meta.url), JSON.stringify(results, null, 2));
console.log(`\nBaselines done in ${((Date.now() - t0) / 1000).toFixed(1)}s`);

// Quick speed benchmark for 10 random genome evaluations (3 train bots x 2 seeds = 60 fights)
const tb = Date.now();
for (let k = 0; k < 10; k++) {
  const g = Array.from({ length: GENOME_LEN }, (_, i) => Math.sin(k * 13.7 + i * 2.1));
  for (const botName of TRAIN_BOTS) {
    for (const seed of [1, 2]) {
      const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      runInstrumentedFight({ world: w, brain: makeGenomeBrain(g), bot: makeFastTrainBot(botName), seconds: 32 });
    }
  }
}
console.log(`10 genomes (60 fights) took ${Date.now() - tb} ms => ${((Date.now() - tb) / 10).toFixed(1)} ms/genome`);
