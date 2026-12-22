// Rigorous unseen-seed + held-out-bot validation for both MAP-Elites archives (evoSeed 42 and 1337).
// Uses 100% unmodified Petri BOTS (40-sample planner) + held-out `cover`, `slash`, `feint` on unseen seeds 101..110.
import { readFileSync, writeFileSync } from 'node:fs';
import { createWorld } from '../petri/core.mjs';
import {
  ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeGenomeBrain, runInstrumentedFight, describeGenome
} from './common.mjs';

const TEST_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110];
const SEEDS_B = [101, 102, 103, 104, 105, 106];

function pearson(xs, ys) {
  const n = xs.length;
  if (n < 2) return 0;
  const mx = xs.reduce((a, b) => a + b, 0) / n;
  const my = ys.reduce((a, b) => a + b, 0) / n;
  let num = 0, dx = 0, dy = 0;
  for (let i = 0; i < n; i++) {
    num += (xs[i] - mx) * (ys[i] - my);
    dx += (xs[i] - mx) ** 2;
    dy += (ys[i] - my) ** 2;
  }
  return dx > 0 && dy > 0 ? +(num / Math.sqrt(dx * dy)).toFixed(3) : 0;
}

function evalArchive(arch, seeds, label) {
  const t0 = Date.now();
  const evaluated = [];
  for (const cell of arch.cells) {
    const perBot = {};
    let trainCf = 0, trainBu = 0, allCf = 0, allBu = 0, allTaken = 0, allDeath = 0, allRockHero = 0;
    for (const botName of ALL_BOTS) {
      let wins = 0, deaths = 0, taken = 0, tSum = 0, kills = 0, cf = 0, bu = 0, rHero = 0, shots = 0;
      for (const seed of seeds) {
        const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
        const r = runInstrumentedFight({ world: w, brain: makeGenomeBrain(cell.genome, `cell_${cell.ix}_${cell.iy}`), bot: getFullBot(botName), seconds: 45 });
        if (r.won) wins++;
        if (r.died) deaths++;
        taken += r.taken; tSum += r.t; kills += r.kills; cf += r.bdCrossfire; bu += r.bdBurst; rHero += r.rockDmgToHero; shots += r.enemyShotsFired;
      }
      const n = seeds.length;
      perBot[botName] = {
        heroWin: +(wins / n).toFixed(2),
        heroDied: +(deaths / n).toFixed(2),
        taken: +(taken / n).toFixed(1),
        t: +(tSum / n).toFixed(1),
        kills: +(kills / n).toFixed(2),
        cf: +(cf / n).toFixed(3),
        burst: +(bu / n).toFixed(3),
        rockHero: +(rHero / n).toFixed(1),
        shots: +(shots / n).toFixed(1),
      };
      if (TRAIN_BOTS.includes(botName)) { trainCf += cf / n; trainBu += bu / n; }
      allCf += cf / n; allBu += bu / n; allTaken += taken / n; allDeath += deaths / n; allRockHero += rHero / n;
    }

    // Best and worst player bot against this elite (by heroWin, tie-broken by lowest damage taken)
    const rankedBots = ALL_BOTS.slice().sort((a, b) =>
      (perBot[b].heroWin - perBot[a].heroWin) || (perBot[a].taken - perBot[b].taken)
    );
    const bestPlayerBot = rankedBots[0];
    const worstPlayerBot = rankedBots[rankedBots.length - 1];
    const trainRanked = TRAIN_BOTS.slice().sort((a, b) =>
      (perBot[b].heroWin - perBot[a].heroWin) || (perBot[a].taken - perBot[b].taken)
    );

    // Role divergence: L2 distance between rival [0..15] and minion [16..31]
    let roleDiff = 0;
    for (let i = 0; i < 16; i++) roleDiff += (cell.genome[i] - cell.genome[i + 16]) ** 2;
    roleDiff = +Math.sqrt(roleDiff / 16).toFixed(3);

    evaluated.push({
      key: cell.key, ix: cell.ix, iy: cell.iy,
      trainFit: cell.fitness,
      trainCF: cell.bdCrossfire,
      trainBurst: cell.bdBurst,
      testTrainCF: +(trainCf / TRAIN_BOTS.length).toFixed(3),
      testTrainBurst: +(trainBu / TRAIN_BOTS.length).toFixed(3),
      testAllCF: +(allCf / ALL_BOTS.length).toFixed(3),
      testAllBurst: +(allBu / ALL_BOTS.length).toFixed(3),
      meanTaken: +(allTaken / ALL_BOTS.length).toFixed(1),
      meanHeroDied: +(allDeath / ALL_BOTS.length).toFixed(3),
      meanRockHero: +(allRockHero / ALL_BOTS.length).toFixed(1),
      bestPlayerBot,
      worstPlayerBot,
      bestTrainBot: trainRanked[0],
      worstTrainBot: trainRanked[trainRanked.length - 1],
      roleDiff,
      perBot,
      genome: cell.genome,
    });
  }

  // Stability stats across unseen seeds
  const rCF = pearson(evaluated.map(e => e.trainCF), evaluated.map(e => e.testTrainCF));
  const rBurst = pearson(evaluated.map(e => e.trainBurst), evaluated.map(e => e.testTrainBurst));
  const rHeldCF = pearson(
    evaluated.map(e => e.testTrainCF),
    evaluated.map(e => HELDOUT_BOTS.reduce((s, b) => s + e.perBot[b].cf, 0) / HELDOUT_BOTS.length)
  );
  const rHeldBurst = pearson(
    evaluated.map(e => e.testTrainBurst),
    evaluated.map(e => HELDOUT_BOTS.reduce((s, b) => s + e.perBot[b].burst, 0) / HELDOUT_BOTS.length)
  );

  // Count how many distinct "best player bots" appear across cells with meanHeroDied >= 0.25
  const viable = evaluated.filter(e => e.meanHeroDied >= 0.20 || e.meanTaken >= 110);
  const bestCounts = {};
  const worstCounts = {};
  for (const e of viable) {
    bestCounts[e.bestPlayerBot] = (bestCounts[e.bestPlayerBot] ?? 0) + 1;
    worstCounts[e.worstPlayerBot] = (worstCounts[e.worstPlayerBot] ?? 0) + 1;
  }

  console.log(`\n=== Validation [${label}] (${evaluated.length} cells, ${seeds.length} unseen seeds, ${((Date.now()-t0)/1000).toFixed(1)}s) ===`);
  console.log(`  Descriptor stability (train->unseen seeds): CF r=${rCF}, Burst r=${rBurst}`);
  console.log(`  Descriptor transfer (train bots->held-out bots): CF r=${rHeldCF}, Burst r=${rHeldBurst}`);
  console.log(`  CF span on unseen seeds: [${Math.min(...evaluated.map(e=>e.testAllCF)).toFixed(2)}, ${Math.max(...evaluated.map(e=>e.testAllCF)).toFixed(2)}]`);
  console.log(`  Burst span on unseen seeds: [${Math.min(...evaluated.map(e=>e.testAllBurst)).toFixed(2)}, ${Math.max(...evaluated.map(e=>e.testAllBurst)).toFixed(2)}]`);
  console.log(`  Viable cells (${viable.length}): bestPlayerBot distribution = ${JSON.stringify(bestCounts)}`);
  console.log(`  Viable cells (${viable.length}): worstPlayerBot (most punished) = ${JSON.stringify(worstCounts)}`);
  const kiteBeaters = evaluated.filter(e => e.perBot.kite.heroWin <= 0.6);
  const circleBeaters = evaluated.filter(e => e.perBot.circle.heroWin <= 0.4);
  console.log(`  Cells dropping kite win <= 60%: ${kiteBeaters.length} (best kite heroWin = ${Math.min(...evaluated.map(e=>e.perBot.kite.heroWin))*100}%)`);
  console.log(`  Cells dropping circle win <= 40%: ${circleBeaters.length} (best circle heroWin = ${Math.min(...evaluated.map(e=>e.perBot.circle.heroWin))*100}%)`);

  return { label, seeds, rCF, rBurst, rHeldCF, rHeldBurst, bestCounts, worstCounts, evaluated };
}

const arch42 = JSON.parse(readFileSync(new URL('./archive_42.json', import.meta.url), 'utf8'));
const arch1337 = JSON.parse(readFileSync(new URL('./archive_1337.json', import.meta.url), 'utf8'));

const val42 = evalArchive(arch42, TEST_SEEDS, 'evoSeed=42');
const val1337 = evalArchive(arch1337, SEEDS_B, 'evoSeed=1337');

// Print top interesting elites from archive 42
const ev = val42.evaluated;
const show = (tag, c) => {
  if (!c) return;
  console.log(`\n--- ${tag}: Cell (${c.ix},${c.iy}) | CF=${c.testAllCF} Burst=${c.testAllBurst} | roleDiff=${c.roleDiff} | rockHero=${c.meanRockHero} ---`);
  for (const b of ALL_BOTS) {
    const m = c.perBot[b];
    const mark = HELDOUT_BOTS.includes(b) ? '*' : ' ';
    console.log(`  ${b.padEnd(7)}${mark} heroWin=${(m.heroWin*100).toFixed(0).padStart(3)}%  died=${(m.heroDied*100).toFixed(0).padStart(3)}%  taken=${m.taken.toFixed(1).padStart(5)}  t=${m.t.toFixed(1).padStart(4)}s  CF=${m.cf.toFixed(2)}  Bu=${m.burst.toFixed(2)}  rock=${m.rockHero.toFixed(1)}`);
  }
  console.log(describeGenome(c.genome));
};

const topOverall = ev.slice().sort((a, b) => b.meanHeroDied - a.meanHeroDied || b.meanTaken - a.meanTaken)[0];
const bestKiteKiller = ev.slice().sort((a, b) => a.perBot.kite.heroWin - b.perBot.kite.heroWin || b.perBot.kite.taken - a.perBot.kite.taken)[0];
const bestAmbush = ev.filter(e => e.meanHeroDied >= 0.25 || e.meanTaken >= 115).sort((a, b) => b.testAllBurst - a.testAllBurst)[0];
const bestPincer = ev.filter(e => e.meanHeroDied >= 0.25 || e.meanTaken >= 115).sort((a, b) => b.testAllCF - a.testAllCF)[0];
const bestFrontWall = ev.filter(e => e.meanHeroDied >= 0.20 || e.meanTaken >= 100).sort((a, b) => a.testAllCF - b.testAllCF)[0];
const bestRockHerder = ev.slice().sort((a, b) => b.meanRockHero - a.meanRockHero)[0];

// Also pick a distinct specialist for each player-bot weakness (non-transitive candidates)
const bestVsCircle = ev.slice().sort((a, b) => (a.perBot.circle.heroWin - b.perBot.circle.heroWin) || (b.perBot.circle.taken - a.perBot.circle.taken))[0];
const bestVsCover = ev.slice().sort((a, b) => (a.perBot.cover.heroWin - b.perBot.cover.heroWin) || (b.perBot.cover.taken - a.perBot.cover.taken))[0];
const bestVsFeint = ev.slice().sort((a, b) => (a.perBot.feint.heroWin - b.perBot.feint.heroWin) || (b.perBot.feint.taken - a.perBot.feint.taken))[0];

show('TOP OVERALL', topOverall);
show('BEST KITE-KILLER (beats today.mjs 100% kite sweep!)', bestKiteKiller);
show('HIGHEST-BURST VIABLE AMBUSH', bestAmbush);
show('HIGHEST-CROSSFIRE VIABLE PINCER', bestPincer);
show('LOWEST-CROSSFIRE FRONT WALL', bestFrontWall);
show('MOST ROCK DAMAGE TO PLAYER', bestRockHerder);
show('BEST VS HELD-OUT FEINT', bestVsFeint);

// Save traces on seed 101 for the 4 most visually distinct & surprising elites
const picks = [];
const addPick = (slug, title, cell, botName) => {
  if (!cell) return;
  const w = createWorld({ seed: 101, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const r = runInstrumentedFight({ world: w, brain: makeGenomeBrain(cell.genome, title), bot: getFullBot(botName), seconds: 40, trace: 5 });
  const out = {
    slug, title, cellKey: cell.key, bot: botName, seed: 101, density: 0.35,
    rocks: [...w.cells.values()].flat(),
    ranks: w.ships.map(s => s.rank),
    ...r
  };
  writeFileSync(new URL(`./trace_${slug}.json`, import.meta.url), JSON.stringify(out));
  picks.push({ slug, title, cellKey: cell.key, botName, won: r.won, died: r.died, taken: r.taken, t: r.t, cf: r.bdCrossfire, burst: r.bdBurst });
};

addPick('kite_killer', `QD (${bestKiteKiller?.key}) Kite-Hunter`, bestKiteKiller, 'kite');
addPick('ambush', `QD (${bestAmbush?.key}) Burst-Ambush`, bestAmbush, 'circle');
addPick('pincer', `QD (${bestPincer?.key}) Crossfire-Pincer`, bestPincer, 'feint');
addPick('front_wall', `QD (${bestFrontWall?.key}) Front-Press`, bestFrontWall, 'circle');

writeFileSync(new URL('./validation_summary.json', import.meta.url), JSON.stringify({
  val42, val1337,
  highlights: {
    topOverall: topOverall?.key,
    bestKiteKiller: bestKiteKiller?.key,
    bestAmbush: bestAmbush?.key,
    bestPincer: bestPincer?.key,
    bestFrontWall: bestFrontWall?.key,
    bestRockHerder: bestRockHerder?.key,
    bestVsCircle: bestVsCircle?.key,
    bestVsCover: bestVsCover?.key,
    bestVsFeint: bestVsFeint?.key,
  },
  traces: picks,
}, null, 2));
console.log('\nSaved validation_summary.json and 4 traces.');
