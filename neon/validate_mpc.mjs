// Parallelizable full-MPC unseen-seed + held-out-bot validation and paired ablation controls.
// Usage:
//   node neon/validate_mpc.mjs --part 42
//   node neon/validate_mpc.mjs --part 1337
//   node neon/validate_mpc.mjs --part controls
import { readFileSync, writeFileSync } from 'node:fs';
import { createWorld } from '../petri/core.mjs';
import {
  ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeMpcGenomeBrain, describeGenomeMpc
} from './common_mpc.mjs';
import { runFightV2 } from './common_v2.mjs';

const args = Object.fromEntries(
  process.argv.slice(2).join(' ').split('--').filter(Boolean).map(x => {
    const [k, ...v] = x.trim().split(/\s+/);
    return [k, v.join(' ') || true];
  })
);
const part = String(args.part ?? '42');
const VAL_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108];
const CTRL_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112];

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
    let trainCf = 0, trainR = 0, allCf = 0, allR = 0, allTaken = 0, allDeath = 0, allRockHero = 0, allHarp = 0;
    for (const botName of ALL_BOTS) {
      let wins = 0, deaths = 0, taken = 0, tSum = 0, kills = 0, cf = 0, rn = 0, rHero = 0, harp = 0;
      for (const seed of seeds) {
        const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
        const r = runFightV2({
          world: w,
          brain: makeMpcGenomeBrain(cell.genome, { label: `mpc_${cell.key}`, fast: false }),
          bot: getFullBot(botName),
          seconds: 40,
        });
        if (r.won) wins++;
        if (r.died) deaths++;
        taken += r.taken; tSum += r.t; kills += r.kills; cf += r.bdCrossfire; rn += r.bdRange; rHero += r.rockDmgToHero; harp += r.harpoonCount;
      }
      const n = seeds.length;
      perBot[botName] = {
        heroWin: +(wins / n).toFixed(3),
        heroDied: +(deaths / n).toFixed(3),
        taken: +(taken / n).toFixed(1),
        t: +(tSum / n).toFixed(1),
        kills: +(kills / n).toFixed(2),
        cf: +(cf / n).toFixed(3),
        range: +(rn / n).toFixed(3),
        rockHero: +(rHero / n).toFixed(1),
        harpoons: +(harp / n).toFixed(2),
      };
      if (TRAIN_BOTS.includes(botName)) { trainCf += cf / n; trainR += rn / n; }
      allCf += cf / n; allR += rn / n; allTaken += taken / n; allDeath += deaths / n; allRockHero += rHero / n; allHarp += harp / n;
    }

    const rankedBots = ALL_BOTS.slice().sort((a, b) =>
      (perBot[b].heroWin - perBot[a].heroWin) || (perBot[a].taken - perBot[b].taken)
    );
    let roleDiff = 0;
    for (let i = 0; i < 14; i++) roleDiff += (cell.genome[i] - cell.genome[i + 14]) ** 2;

    evaluated.push({
      key: cell.key, ix: cell.ix, iy: cell.iy,
      trainFit: cell.fitness,
      trainCF: cell.bdCrossfire,
      trainRange: cell.bdRange,
      testTrainCF: +(trainCf / TRAIN_BOTS.length).toFixed(3),
      testTrainRange: +(trainR / TRAIN_BOTS.length).toFixed(3),
      testAllCF: +(allCf / ALL_BOTS.length).toFixed(3),
      testAllRange: +(allR / ALL_BOTS.length).toFixed(3),
      meanTaken: +(allTaken / ALL_BOTS.length).toFixed(1),
      meanHeroDied: +(allDeath / ALL_BOTS.length).toFixed(3),
      meanRockHero: +(allRockHero / ALL_BOTS.length).toFixed(1),
      meanHarpoons: +(allHarp / ALL_BOTS.length).toFixed(2),
      bestPlayerBot: rankedBots[0],
      worstPlayerBot: rankedBots[rankedBots.length - 1],
      roleDiff: +Math.sqrt(roleDiff / 14).toFixed(3),
      hasHarpoon: cell.genome[28] >= 0,
      perBot,
      genome: cell.genome,
    });
  }

  const rCF = pearson(evaluated.map(e => e.trainCF), evaluated.map(e => e.testTrainCF));
  const rRange = pearson(evaluated.map(e => e.trainRange), evaluated.map(e => e.testTrainRange));
  const rHeldCF = pearson(
    evaluated.map(e => e.testTrainCF),
    evaluated.map(e => HELDOUT_BOTS.reduce((s, b) => s + e.perBot[b].cf, 0) / HELDOUT_BOTS.length)
  );
  const rHeldRange = pearson(
    evaluated.map(e => e.testTrainRange),
    evaluated.map(e => HELDOUT_BOTS.reduce((s, b) => s + e.perBot[b].range, 0) / HELDOUT_BOTS.length)
  );
  const viable = evaluated.filter(e => e.meanHeroDied >= 0.25 || e.meanTaken >= 110);
  const bestCounts = {}, worstCounts = {};
  for (const e of viable) {
    bestCounts[e.bestPlayerBot] = (bestCounts[e.bestPlayerBot] ?? 0) + 1;
    worstCounts[e.worstPlayerBot] = (worstCounts[e.worstPlayerBot] ?? 0) + 1;
  }

  console.log(`\n=== MPC Validation [${label}] (${evaluated.length}/25 cells, ${seeds.length} unseen seeds, ${((Date.now()-t0)/1000).toFixed(1)}s) ===`);
  console.log(`  Stability (train->unseen seeds): CF r=${rCF}, Range r=${rRange}`);
  console.log(`  Transfer (train->held-out bots): CF r=${rHeldCF}, Range r=${rHeldRange}`);
  console.log(`  Unseen spans: CF [${Math.min(...evaluated.map(e=>e.testAllCF)).toFixed(2)}, ${Math.max(...evaluated.map(e=>e.testAllCF)).toFixed(2)}], Range [${Math.min(...evaluated.map(e=>e.testAllRange)).toFixed(2)}, ${Math.max(...evaluated.map(e=>e.testAllRange)).toFixed(2)}]`);
  console.log(`  Viable (${viable.length}): bestBot=${JSON.stringify(bestCounts)} | worstBot=${JSON.stringify(worstCounts)}`);
  console.log(`  Min heroWin: kite=${(Math.min(...evaluated.map(e=>e.perBot.kite.heroWin))*100).toFixed(0)}% circle=${(Math.min(...evaluated.map(e=>e.perBot.circle.heroWin))*100).toFixed(0)}% rush=${(Math.min(...evaluated.map(e=>e.perBot.rush.heroWin))*100).toFixed(0)}% cover*=${(Math.min(...evaluated.map(e=>e.perBot.cover.heroWin))*100).toFixed(0)}% slash*=${(Math.min(...evaluated.map(e=>e.perBot.slash.heroWin))*100).toFixed(0)}% feint*=${(Math.min(...evaluated.map(e=>e.perBot.feint.heroWin))*100).toFixed(0)}%`);
  return { label, seeds, rCF, rRange, rHeldCF, rHeldRange, bestCounts, worstCounts, evaluated };
}

if (part === '42' || part === '1337') {
  const arch = JSON.parse(readFileSync(new URL(`./archive_mpc_${part}.json`, import.meta.url), 'utf8'));
  const res = evalArchive(arch, VAL_SEEDS, `MPC evoSeed=${part}`);
  writeFileSync(new URL(`./val_mpc_${part}.json`, import.meta.url), JSON.stringify(res, null, 2));
} else if (part === 'controls') {
  const val42 = JSON.parse(readFileSync(new URL('./val_mpc_42.json', import.meta.url), 'utf8'));
  const val1337 = JSON.parse(readFileSync(new URL('./val_mpc_1337.json', import.meta.url), 'utf8'));
  const ev = val42.evaluated;
  const evAll = [...val42.evaluated.map(c => ({ ...c, seedTag: '42' })), ...val1337.evaluated.map(c => ({ ...c, seedTag: '1337' }))];

  const show = (tag, c) => {
    if (!c) return;
    console.log(`\n--- ${tag}: Cell (${c.key}) [seed=${c.seedTag ?? '42'}] | CF=${c.testAllCF} Rng=${c.testAllRange} | roleDiff=${c.roleDiff} | rockH=${c.meanRockHero} | harp=${c.meanHarpoons} ---`);
    for (const b of ALL_BOTS) {
      const m = c.perBot[b];
      const mark = HELDOUT_BOTS.includes(b) ? '*' : ' ';
      console.log(`  ${b.padEnd(7)}${mark} heroWin=${(m.heroWin*100).toFixed(0).padStart(3)}%  died=${(m.heroDied*100).toFixed(0).padStart(3)}%  taken=${m.taken.toFixed(1).padStart(5)}  t=${m.t.toFixed(1).padStart(4)}s  CF=${m.cf.toFixed(2)}  R=${m.range.toFixed(2)}  rock=${m.rockHero.toFixed(1)}  hp=${m.harpoons.toFixed(1)}`);
    }
    console.log(describeGenomeMpc(c.genome));
  };

  const topOverall = ev.slice().sort((a, b) => b.meanHeroDied - a.meanHeroDied || b.meanTaken - a.meanTaken)[0];
  const bestKite = evAll.slice().sort((a, b) => a.perBot.kite.heroWin - b.perBot.kite.heroWin || b.perBot.kite.taken - a.perBot.kite.taken)[0];
  const bestKite42 = ev.slice().sort((a, b) => a.perBot.kite.heroWin - b.perBot.kite.heroWin || b.perBot.kite.taken - a.perBot.kite.taken)[0];
  const bestNoHarp = ev.filter(e => !e.hasHarpoon).sort((a, b) => b.meanHeroDied - a.meanHeroDied || b.meanTaken - a.meanTaken)[0];
  const bestRock = evAll.slice().sort((a, b) => b.meanRockHero - a.meanRockHero)[0];
  const bestPincer = ev.filter(e => e.meanTaken >= 110).sort((a, b) => b.testAllCF - a.testAllCF)[0];
  const bestStandoff = ev.filter(e => e.meanTaken >= 85).sort((a, b) => b.testAllRange - a.testAllRange)[0];
  const bestWall = ev.filter(e => e.meanTaken >= 95).sort((a, b) => a.testAllCF - b.testAllCF)[0];
  const bestVsCover = ev.slice().sort((a, b) => a.perBot.cover.heroWin - b.perBot.cover.heroWin || b.perBot.cover.taken - a.perBot.cover.taken)[0];
  const bestVsFeint = ev.slice().sort((a, b) => a.perBot.feint.heroWin - b.perBot.feint.heroWin || b.perBot.feint.taken - a.perBot.feint.taken)[0];

  show('TOP OVERALL (seed 42)', topOverall);
  show('BEST KITE-HUNTER (across both seeds)', bestKite);
  show('BEST PURE-GUNS (NO HARPOON, seed 42)', bestNoHarp);
  show('HIGHEST-CROSSFIRE PINCER (seed 42)', bestPincer);
  show('LOWEST-CROSSFIRE FRONT WALL (seed 42)', bestWall);
  show('HIGHEST-RANGE STANDOFF (seed 42)', bestStandoff);
  show('MOST ROCK DAMAGE TO PLAYER', bestRock);
  show('BEST VS HELD-OUT COVER* (seed 42)', bestVsCover);
  show('BEST VS HELD-OUT FEINT* (seed 42)', bestVsFeint);

  // Paired single-term ablation controls on 2 standout elites (12 unseen seeds 101..112)
  const ctrlList = [
    ['bestKite', bestKite],
    ['bestNoHarp', bestNoHarp],
  ].filter(([, c]) => c);

  const ablateModes = [
    ['full', {}],
    ['no_harpoon', { noHarpoon: true }],
    ['no_nose_unlock', { lockNose: true }],
    ['no_2phase', { freezePhase0: true }],
    ['no_role_split', { mirrorRoles: true }],
    ['no_rock_gene', { zeroRock: true }],
  ];
  const controls = {};
  console.log('\n=== Paired Single-Term Ablation Controls (Lead Rule, 12 unseen seeds 101..112, all 6 bots) ===');
  for (const [tag, cell] of ctrlList) {
    controls[tag] = { key: cell.key, seedTag: cell.seedTag ?? '42', modes: {} };
    console.log(`\n${tag} Cell (${cell.key}) [seed=${cell.seedTag ?? '42'}, hasHarpoon=${cell.hasHarpoon}]:`);
    for (const [cname, abOpts] of ablateModes) {
      if (cname === 'no_harpoon' && !cell.hasHarpoon) continue;
      let wAll = 0, dAll = 0, tAll = 0, cfAll = 0, rAll = 0, rkAll = 0;
      const botW = {};
      for (const b of ALL_BOTS) {
        let bw = 0, bd = 0, bt = 0, bcf = 0, br = 0, brk = 0;
        for (const seed of CTRL_SEEDS) {
          const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
          const res = runFightV2({ world: w, brain: makeMpcGenomeBrain(cell.genome, { fast: false, ablate: abOpts }), bot: getFullBot(b), seconds: 40 });
          if (res.won) bw++;
          if (res.died) bd++;
          bt += res.taken; bcf += res.bdCrossfire; br += res.bdRange; brk += res.rockDmgToHero;
        }
        const n = CTRL_SEEDS.length;
        botW[b] = +(bw / n).toFixed(3);
        wAll += bw / n; dAll += bd / n; tAll += bt / n; cfAll += bcf / n; rAll += br / n; rkAll += brk / n;
      }
      const nb = ALL_BOTS.length;
      controls[tag].modes[cname] = {
        heroWin: +(wAll / nb).toFixed(3), heroDied: +(dAll / nb).toFixed(3),
        taken: +(tAll / nb).toFixed(1), cf: +(cfAll / nb).toFixed(3), range: +(rAll / nb).toFixed(3), rockHero: +(rkAll / nb).toFixed(1),
        botWin: botW,
      };
      const m = controls[tag].modes[cname];
      console.log(
        `  ${cname.padEnd(15)} heroWin=${(m.heroWin*100).toFixed(0).padStart(3)}%  taken=${m.taken.toFixed(1).padStart(5)}  cir=${(botW.circle*100).toFixed(0).padStart(3)}% kit=${(botW.kite*100).toFixed(0).padStart(3)}% rsh=${(botW.rush*100).toFixed(0).padStart(3)}% cov*=${(botW.cover*100).toFixed(0).padStart(3)}% fnt*=${(botW.feint*100).toFixed(0).padStart(3)}%  CF=${m.cf.toFixed(2)} R=${m.range.toFixed(2)} rk=${m.rockHero.toFixed(1)}`
      );
    }
  }

  // Save traces on unseen seed 101 for our surprise trajectory figure!
  const tracePicks = [
    ['mpc_kite_hunter', `QD (${bestKite?.key}) Kite-Hunter`, bestKite, 'kite', {}],
    ['mpc_kite_control', `Control (no harpoon)`, bestKite, 'kite', { noHarpoon: true }],
    ['mpc_pincer', `QD (${bestPincer?.key}) Crossfire-Pincer`, bestPincer, 'feint', {}],
    ['mpc_standoff', `QD (${bestStandoff?.key}) Standoff`, bestStandoff, 'circle', {}],
    ['mpc_noharp', `QD (${bestNoHarp?.key}) Pure-Guns`, bestNoHarp, 'circle', {}],
  ];
  for (const [slug, title, cell, botName, ablate] of tracePicks) {
    if (!cell) continue;
    const w = createWorld({ seed: 101, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = runFightV2({ world: w, brain: makeMpcGenomeBrain(cell.genome, { label: title, fast: false, ablate }), bot: getFullBot(botName), seconds: 40, trace: 5 });
    writeFileSync(new URL(`./trace_${slug}.json`, import.meta.url), JSON.stringify({
      slug, title, cellKey: cell.key, bot: botName, seed: 101, density: 0.35,
      rocks: [...w.cells.values()].flat(),
      ranks: w.ships.map(s => s.rank),
      ...r,
    }));
  }

  writeFileSync(new URL('./validation_mpc.json', import.meta.url), JSON.stringify({
    val42, val1337,
    highlights: {
      topOverall: topOverall?.key,
      bestKite: bestKite42?.key,
      bestKiteGlobal: bestKite ? { key: bestKite.key, seedTag: bestKite.seedTag } : null,
      bestNoHarp: bestNoHarp?.key,
      bestPincer: bestPincer?.key,
      bestWall: bestWall?.key,
      bestStandoff: bestStandoff?.key,
      bestRock: bestRock ? { key: bestRock.key, seedTag: bestRock.seedTag } : null,
      bestVsCover: bestVsCover?.key,
      bestVsFeint: bestVsFeint?.key,
    },
    controls,
  }, null, 2));
  console.log('\nSaved validation_mpc.json and traces.');
}
