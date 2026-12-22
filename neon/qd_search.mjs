// Real MAP-Elites search directly on Petri's flight model with player-side descriptors.
// Usage: node neon/qd_search.mjs --evoSeed 42 --evals 800 --out neon/archive_42.json
import { writeFileSync } from 'node:fs';
import { createWorld, rng, clamp } from '../petri/core.mjs';
import {
  GENOME_LEN, TRAIN_BOTS, makeFastTrainBot, makeGenomeBrain, runInstrumentedFight, describeGenome
} from './common.mjs';

const args = Object.fromEntries(
  process.argv.slice(2).join(' ').split('--').filter(Boolean).map(x => {
    const [k, ...v] = x.trim().split(/\s+/);
    return [k, v.join(' ') || true];
  })
);
const evoSeed = +(args.evoSeed ?? 42);
const totalEvals = +(args.evals ?? 800);
const initRandom = +(args.init ?? 140);
const outPath = String(args.out ?? `neon/archive_${evoSeed}.json`);
const GRID = 6; // 6x6 = 36 player-glass niches
const TRAIN_SEEDS = [1, 2];

const rand = rng(evoSeed * 9973 + 31);

function randomGenome() {
  const g = new Array(GENOME_LEN);
  for (let i = 0; i < GENOME_LEN; i++) g[i] = rand() * 2 - 1;
  return g;
}

// Iso+LineDD variation (Vassiliades & Mouret 2018) + occasional role-focused mutation
function mutate(archiveList) {
  const pick = () => archiveList[Math.floor(rand() * archiveList.length)].genome;
  const p1 = pick();
  const child = p1.slice();
  const mode = rand();
  if (mode < 0.55 && archiveList.length >= 2) {
    // Iso+LineDD
    const p2 = pick();
    const sigmaIso = 0.14;
    const sigmaLine = 0.35;
    const lineStep = rand.gauss() * sigmaLine;
    for (let i = 0; i < GENOME_LEN; i++) {
      child[i] = clamp(p1[i] + rand.gauss() * sigmaIso + lineStep * (p2[i] - p1[i]), -1, 1);
    }
  } else if (mode < 0.82) {
    // Sparse localized mutation (3-8 genes perturbed sharply to jump tactics)
    const count = 3 + Math.floor(rand() * 6);
    for (let c = 0; c < count; c++) {
      const idx = Math.floor(rand() * GENOME_LEN);
      child[idx] = clamp(child[idx] + rand.gauss() * 0.45, -1, 1);
    }
  } else {
    // Role-specific mutation (mutate only rival [0..15] or only minion [16..31])
    const off = rand() < 0.5 ? 0 : 16;
    for (let i = off; i < off + 16; i++) {
      if (rand() < 0.4) child[i] = clamp(child[i] + rand.gauss() * 0.35, -1, 1);
    }
  }
  return child;
}

function evaluate(genome) {
  let fitSum = 0, cfSum = 0, burstSum = 0, shotsSum = 0, takenSum = 0, count = 0;
  const perBot = {};

  for (const botName of TRAIN_BOTS) {
    let bFit = 0, bTaken = 0, bDied = 0, bWon = 0, bCf = 0, bBu = 0;
    for (const seed of TRAIN_SEEDS) {
      const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const r = runInstrumentedFight({
        world: w,
        brain: makeGenomeBrain(genome),
        bot: makeFastTrainBot(botName),
        seconds: 30,
      });
      const score = Math.min(2.2, r.taken / 100)
        + (r.died ? 1.2 : 0)
        + 0.25 * (r.aliveFoes / r.enemies)
        - 0.40 * (r.rockDmgToFoes / 100);
      bFit += score;
      bTaken += r.taken;
      bDied += r.died ? 1 : 0;
      bWon += r.won ? 1 : 0;
      bCf += r.bdCrossfire;
      bBu += r.bdBurst;
      shotsSum += r.enemyShotsFired;
      takenSum += r.taken;
      count++;
    }
    const n = TRAIN_SEEDS.length;
    perBot[botName] = {
      fit: +(bFit / n).toFixed(3),
      taken: +(bTaken / n).toFixed(1),
      heroDied: +(bDied / n).toFixed(2),
      heroWon: +(bWon / n).toFixed(2),
    };
    fitSum += bFit / n;
    cfSum += bCf / n;
    burstSum += bBu / n;
  }

  const meanShots = shotsSum / count;
  const meanTaken = takenSum / count;
  let fitness = fitSum / TRAIN_BOTS.length;
  // Reject non-engaging passivity so empty-runaway genomes cannot occupy high-burst cells
  if (meanShots < 8 || meanTaken < 15) fitness = -1;

  return {
    fitness: +fitness.toFixed(4),
    bdCrossfire: +(cfSum / TRAIN_BOTS.length).toFixed(4),
    bdBurst: +(burstSum / TRAIN_BOTS.length).toFixed(4),
    meanTaken: +meanTaken.toFixed(1),
    meanShots: +meanShots.toFixed(1),
    perBot,
  };
}

// Archive keyed by "ix,iy"
const archive = new Map();
const history = [];
const t0 = Date.now();

for (let ev = 1; ev <= totalEvals; ev++) {
  const list = [...archive.values()];
  const genome = (ev <= initRandom || list.length === 0) ? randomGenome() : mutate(list);
  const res = evaluate(genome);

  if (res.fitness > 0) {
    const ix = Math.min(GRID - 1, Math.floor(res.bdCrossfire * GRID));
    const iy = Math.min(GRID - 1, Math.floor(res.bdBurst * GRID));
    const key = `${ix},${iy}`;
    const prev = archive.get(key);
    if (!prev || res.fitness > prev.fitness) {
      archive.set(key, { key, ix, iy, evalFound: ev, genome, ...res });
    }
  }

  if (ev % 100 === 0 || ev === totalEvals) {
    const vals = [...archive.values()];
    const qdScore = vals.reduce((s, e) => s + e.fitness, 0);
    const maxFit = vals.reduce((m, e) => Math.max(m, e.fitness), 0);
    const kiteKillers = vals.filter(e => e.perBot.kite.heroDied > 0).length;
    const circleKillers = vals.filter(e => e.perBot.circle.heroDied > 0).length;
    history.push({ ev, cells: vals.length, qdScore: +qdScore.toFixed(2), maxFit: +maxFit.toFixed(3), kiteKillers, circleKillers });
    console.log(
      `[seed=${evoSeed}] eval ${String(ev).padStart(4)}/${totalEvals} | cells ${String(vals.length).padStart(2)}/${GRID*GRID} | QD=${qdScore.toFixed(2).padStart(6)} | maxFit=${maxFit.toFixed(2)} | killKite=${kiteKillers} killCircle=${circleKillers} | ${((Date.now()-t0)/1000).toFixed(1)}s`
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

console.log(`\n[seed=${evoSeed}] DONE in ${((Date.now()-t0)/1000).toFixed(1)}s. Filled ${cells.length}/${GRID*GRID} cells. Top 3:`);
for (const c of cells.slice(0, 3)) {
  console.log(`  Cell (${c.ix},${c.iy}) fit=${c.fitness} CF=${c.bdCrossfire} Burst=${c.bdBurst} | circle=${c.perBot.circle.taken}(d=${c.perBot.circle.heroDied}) rush=${c.perBot.rush.taken}(d=${c.perBot.rush.heroDied}) kite=${c.perBot.kite.taken}(d=${c.perBot.kite.heroDied})`);
}
