// Experiment 1B: MAP-Elites directly over Petri's real MPC (`makePlanner`) with player-side descriptors.
// Usage: node neon/qd_mpc_search.mjs --evoSeed 42 --evals 360 --out neon/archive_mpc_42.json
import { writeFileSync } from 'node:fs';
import { createWorld, rng, clamp } from '../petri/core.mjs';
import { GENOME_LEN_MPC, TRAIN_BOTS, makeFastTrainBot, makeMpcGenomeBrain } from './common_mpc.mjs';
import { runFightV2 } from './common_v2.mjs';

const args = Object.fromEntries(
  process.argv.slice(2).join(' ').split('--').filter(Boolean).map(x => {
    const [k, ...v] = x.trim().split(/\s+/);
    return [k, v.join(' ') || true];
  })
);
const evoSeed = +(args.evoSeed ?? 42);
const totalEvals = +(args.evals ?? 360);
const initRandom = +(args.init ?? 85);
const outPath = String(args.out ?? `neon/archive_mpc_${evoSeed}.json`);
const GRID = 5; // 5x5 = 25 player-glass niches over (Crossfire x Engagement Range)
const TRAIN_SEEDS = [1, 2, 3];

const rand = rng(evoSeed * 9973 + 109);

function randomGenome() {
  const g = new Array(GENOME_LEN_MPC);
  for (let i = 0; i < GENOME_LEN_MPC; i++) g[i] = rand() * 2 - 1;
  return g;
}

function mutate(archiveList) {
  const pick = () => archiveList[Math.floor(rand() * archiveList.length)].genome;
  const p1 = pick();
  const child = p1.slice();
  const mode = rand();
  if (mode < 0.55 && archiveList.length >= 2) {
    const p2 = pick();
    const lineStep = rand.gauss() * 0.35;
    for (let i = 0; i < GENOME_LEN_MPC; i++) {
      child[i] = clamp(p1[i] + rand.gauss() * 0.14 + lineStep * (p2[i] - p1[i]), -1, 1);
    }
  } else if (mode < 0.82) {
    const count = 3 + Math.floor(rand() * 5);
    for (let c = 0; c < count; c++) {
      const idx = Math.floor(rand() * GENOME_LEN_MPC);
      child[idx] = clamp(child[idx] + rand.gauss() * 0.48, -1, 1);
    }
  } else {
    const off = rand() < 0.5 ? 0 : 14;
    for (let i = off; i < off + 14; i++) {
      if (rand() < 0.4) child[i] = clamp(child[i] + rand.gauss() * 0.35, -1, 1);
    }
    if (rand() < 0.4) child[28] = clamp(child[28] + rand.gauss() * 0.55, -1, 1);
    if (rand() < 0.4) child[29] = clamp(child[29] + rand.gauss() * 0.55, -1, 1);
  }
  return child;
}

function evaluate(genome) {
  let cfSum = 0, rSum = 0, shotsSum = 0, takenSum = 0, count = 0;
  const perBot = {};
  const botFits = [];

  for (const botName of TRAIN_BOTS) {
    let bFit = 0, bTaken = 0, bDied = 0, bWon = 0, bCf = 0, bRng = 0, bHarp = 0, bRockH = 0;
    for (const seed of TRAIN_SEEDS) {
      const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const r = runFightV2({
        world: w,
        brain: makeMpcGenomeBrain(genome, { fast: true }),
        bot: makeFastTrainBot(botName),
        seconds: 34,
      });
      const score = Math.min(2.4, r.taken / 100)
        + (r.died ? 1.4 : 0)
        + 0.25 * (r.aliveFoes / r.enemies)
        - 0.30 * (r.rockDmgToFoes / 100);
      bFit += score;
      bTaken += r.taken;
      bDied += r.died ? 1 : 0;
      bWon += r.won ? 1 : 0;
      bCf += r.bdCrossfire;
      bRng += r.bdRange;
      bHarp += r.harpoonCount;
      bRockH += r.rockDmgToHero;
      shotsSum += r.enemyShotsFired;
      takenSum += r.taken;
      count++;
    }
    const n = TRAIN_SEEDS.length;
    const fMean = bFit / n;
    botFits.push(fMean);
    perBot[botName] = {
      fit: +fMean.toFixed(3),
      taken: +(bTaken / n).toFixed(1),
      heroDied: +(bDied / n).toFixed(2),
      heroWon: +(bWon / n).toFixed(2),
      harpoons: +(bHarp / n).toFixed(2),
      rockHero: +(bRockH / n).toFixed(1),
    };
    cfSum += bCf / n;
    rSum += bRng / n;
  }

  const meanShots = shotsSum / count;
  const meanTaken = takenSum / count;
  const meanFit = botFits.reduce((a, b) => a + b, 0) / botFits.length;
  const maxBotFit = Math.max(...botFits);
  let fitness = 0.65 * meanFit + 0.35 * maxBotFit;
  if (meanShots < 8 || meanTaken < 25) fitness = -1;

  return {
    fitness: +fitness.toFixed(4),
    bdCrossfire: +(cfSum / TRAIN_BOTS.length).toFixed(4),
    bdRange: +(rSum / TRAIN_BOTS.length).toFixed(4),
    meanTaken: +meanTaken.toFixed(1),
    meanShots: +meanShots.toFixed(1),
    perBot,
  };
}

const archive = new Map();
const history = [];
const t0 = Date.now();

for (let ev = 1; ev <= totalEvals; ev++) {
  const list = [...archive.values()];
  const genome = (ev <= initRandom || list.length === 0) ? randomGenome() : mutate(list);
  const res = evaluate(genome);

  if (res.fitness > 0) {
    const xn = clamp((res.bdCrossfire - 0.08) / 0.56, 0, 0.9999);
    const yn = clamp((res.bdRange - 0.14) / 0.66, 0, 0.9999);
    const ix = Math.floor(xn * GRID);
    const iy = Math.floor(yn * GRID);
    const key = `${ix},${iy}`;
    const prev = archive.get(key);
    if (!prev || res.fitness > prev.fitness) {
      archive.set(key, { key, ix, iy, evalFound: ev, genome, ...res });
    }
  }

  if (ev % 60 === 0 || ev === totalEvals) {
    const vals = [...archive.values()];
    const qdScore = vals.reduce((s, e) => s + e.fitness, 0);
    const maxFit = vals.reduce((m, e) => Math.max(m, e.fitness), 0);
    const kiteKillers = vals.filter(e => e.perBot.kite.heroDied >= 0.33).length;
    const circleKillers = vals.filter(e => e.perBot.circle.heroDied >= 0.66).length;
    const noHarp = vals.filter(e => e.genome[28] < 0).length;
    history.push({ ev, cells: vals.length, qdScore: +qdScore.toFixed(2), maxFit: +maxFit.toFixed(3), kiteKillers, circleKillers, noHarp });
    console.log(
      `[mpc seed=${evoSeed}] eval ${String(ev).padStart(3)}/${totalEvals} | cells ${String(vals.length).padStart(2)}/${GRID*GRID} | QD=${qdScore.toFixed(2).padStart(6)} | maxFit=${maxFit.toFixed(2)} | killKite=${kiteKillers} killCircle=${circleKillers} noHarp=${noHarp} | ${((Date.now()-t0)/1000).toFixed(1)}s`
    );
  }
}

const cells = [...archive.values()].sort((a, b) => b.fitness - a.fitness);
writeFileSync(outPath, JSON.stringify({
  evoSeed, totalEvals, grid: GRID, trainBots: TRAIN_BOTS, trainSeeds: TRAIN_SEEDS,
  elapsedSec: +((Date.now() - t0) / 1000).toFixed(1),
  history,
  cells,
}, null, 2));

console.log(`\n[mpc seed=${evoSeed}] DONE in ${((Date.now()-t0)/1000).toFixed(1)}s. Filled ${cells.length}/${GRID*GRID} cells. Top 4:`);
for (const c of cells.slice(0, 4)) {
  console.log(`  Cell (${c.ix},${c.iy}) fit=${c.fitness} CF=${c.bdCrossfire} Rng=${c.bdRange} harp=${c.genome[28]>=0?'ON':'OFF'} | cir=${c.perBot.circle.taken}(d=${c.perBot.circle.heroDied}) rsh=${c.perBot.rush.taken}(d=${c.perBot.rush.heroDied}) kit=${c.perBot.kite.taken}(d=${c.perBot.kite.heroDied})`);
}
