// Experiment 2: Online Cultural Drift (Cully et al. 2D GP-ITE over the validated MPC MAP-Elites archive).
// Tests: (A) Habit Tax across 8 encounters (zero rules naming habits) including held-out cover, slash, feint;
//        (B) Biological transmission laws: Veil (learn from dead) vs Shoal (learn only from escapees);
//        (C) Well-Poisoning (Fool Test — Wonder's exact challenge: bait 4 fights with Style A, switch to Style B on Fight 5).
import { readFileSync, writeFileSync } from 'node:fs';
import { rng, clamp } from '../petri/core.mjs';

const val42 = JSON.parse(readFileSync(new URL('./val_mpc_42.json', import.meta.url), 'utf8'));
const cells = val42.evaluated.filter(c => c.meanTaken >= 60);

function makeITE(archiveCells, { lengthScale = 0.25, noiseVar = 0.08, beta = 0.85, priorScale = 0.20 } = {}) {
  const n = archiveCells.length;
  const maxFit = Math.max(...archiveCells.map(c => c.trainFit), 1);
  const prior = archiveCells.map(c => priorScale * (c.trainFit / maxFit));
  const coords = archiveCells.map(c => [c.trainCF, c.trainRange]);
  const obs = [];

  const kernel = (i, j) => {
    const dx = coords[i][0] - coords[j][0];
    const dy = coords[i][1] - coords[j][1];
    return Math.exp(-0.5 * (dx * dx + dy * dy) / (lengthScale * lengthScale));
  };

  function posterior() {
    const m = obs.length;
    if (m === 0) return { mu: prior.slice(), sd: archiveCells.map(() => 1.0) };
    const A = Array.from({ length: m }, (_, r) =>
      Array.from({ length: m }, (_, c) => kernel(obs[r].idx, obs[c].idx) + (r === c ? noiseVar : 0))
    );
    const b = obs.map(o => o.y - prior[o.idx]);
    const M = Array.from({ length: m }, (_, r) => [
      ...A[r],
      ...Array.from({ length: m }, (_, c) => (r === c ? 1 : 0)),
      b[r],
    ]);
    for (let i = 0; i < m; i++) {
      const piv = M[i][i] || 1e-9;
      for (let j = i; j < 2 * m + 1; j++) M[i][j] /= piv;
      for (let r = 0; r < m; r++) {
        if (r === i) continue;
        const f = M[r][i];
        for (let j = i; j < 2 * m + 1; j++) M[r][j] -= f * M[i][j];
      }
    }
    const invA = M.map(row => row.slice(m, 2 * m));
    const alpha = M.map(row => row[2 * m]);
    const mu = new Array(n), sd = new Array(n);
    for (let i = 0; i < n; i++) {
      const kVec = obs.map(o => kernel(i, o.idx));
      let mean = prior[i];
      for (let r = 0; r < m; r++) mean += kVec[r] * alpha[r];
      let v = 1.0;
      for (let r = 0; r < m; r++) {
        let tmp = 0;
        for (let c = 0; c < m; c++) tmp += invA[r][c] * kVec[c];
        v -= kVec[r] * tmp;
      }
      mu[i] = mean;
      sd[i] = Math.sqrt(Math.max(1e-4, v));
    }
    return { mu, sd };
  }

  return {
    pick(rand) {
      const { mu, sd } = posterior();
      let best = 0, bestUcb = -Infinity;
      for (let i = 0; i < n; i++) {
        const ucb = mu[i] + beta * sd[i] + (rand() - 0.5) * 0.02;
        if (ucb > bestUcb) { bestUcb = ucb; best = i; }
      }
      return best;
    },
    pickExploit() {
      const { mu } = posterior();
      let best = 0;
      for (let i = 1; i < n; i++) if (mu[i] > mu[best]) best = i;
      return best;
    },
    update(idx, y) { obs.push({ idx, y }); },
  };
}

function sampleOutcome(cell, botName, rand) {
  const m = cell.perBot[botName];
  const heroDied = rand() < m.heroDied ? 1 : 0;
  const heroWon = heroDied ? 0 : (rand() < (m.heroWin / Math.max(0.01, 1 - m.heroDied)) ? 1 : 0);
  const taken = Math.max(0, m.taken * (1 + clamp(rand.gauss() * 0.14, -0.35, 0.35)));
  const y = Math.min(2.2, taken / 100) + (heroDied ? 1.2 : 0);
  const survivorEscaped = heroDied || (m.kills < 3.8 && rand() < Math.max(0.15, (4 - m.kills) / 4));
  return { heroDied, heroWon, taken, y, survivorEscaped };
}

const TRIALS = 400;
const ENCOUNTERS = 8;
const habitBots = ['circle', 'rush', 'kite', 'cover', 'slash', 'feint'];
const habitResults = {};

console.log(`=== Experiment 2A: Habit Tax via GP-ITE Cultural Drift (${cells.length} MPC archive cells, ${TRIALS} trials) ===`);
for (const botName of habitBots) {
  const veilByEnc = Array.from({ length: ENCOUNTERS }, () => ({ died: 0, won: 0, taken: 0 }));
  const shoalByEnc = Array.from({ length: ENCOUNTERS }, () => ({ died: 0, won: 0, taken: 0 }));
  const randBase = { died: 0, won: 0, taken: 0 };

  for (let tr = 0; tr < TRIALS; tr++) {
    const rV = rng(tr * 1009 + 17), rS = rng(tr * 1009 + 17);
    const veil = makeITE(cells);
    const shoal = makeITE(cells);

    for (let e = 0; e < ENCOUNTERS; e++) {
      const iv = veil.pick(rV);
      const ov = sampleOutcome(cells[iv], botName, rV);
      veil.update(iv, ov.y); // Veil learns from every death/encounter
      veilByEnc[e].died += ov.heroDied; veilByEnc[e].won += ov.heroWon; veilByEnc[e].taken += ov.taken;

      const is = shoal.pick(rS);
      const os = sampleOutcome(cells[is], botName, rS);
      if (os.survivorEscaped) shoal.update(is, os.y); // Shoal learns ONLY if at least 1 witness survives
      shoalByEnc[e].died += os.heroDied; shoalByEnc[e].won += os.heroWon; shoalByEnc[e].taken += os.taken;
    }

    const ir = Math.floor(rV() * cells.length);
    const or = sampleOutcome(cells[ir], botName, rV);
    randBase.died += or.heroDied; randBase.won += or.heroWon; randBase.taken += or.taken;
  }

  const fmt = arr => arr.map(x => ({
    heroDied: +(x.died / TRIALS).toFixed(3),
    heroWon: +(x.won / TRIALS).toFixed(3),
    taken: +(x.taken / TRIALS).toFixed(1),
  }));
  const v = fmt(veilByEnc), s = fmt(shoalByEnc);
  habitResults[botName] = {
    naiveArchive: { heroDied: +(randBase.died / TRIALS).toFixed(3), heroWon: +(randBase.won / TRIALS).toFixed(3), taken: +(randBase.taken / TRIALS).toFixed(1) },
    veil: v,
    shoal: s,
  };
  console.log(
    `  ${botName.padEnd(7)} | Naive died=${(habitResults[botName].naiveArchive.heroDied*100).toFixed(0).padStart(2)}% (${habitResults[botName].naiveArchive.taken.toFixed(0).padStart(3)} dmg)` +
    ` | Veil E1=${(v[0].heroDied*100).toFixed(0).padStart(2)}% -> E4=${(v[3].heroDied*100).toFixed(0).padStart(2)}% -> E8=${(v[7].heroDied*100).toFixed(0).padStart(2)}% (${v[0].taken.toFixed(0)}->${v[7].taken.toFixed(0)} dmg)` +
    ` | Shoal E8=${(s[7].heroDied*100).toFixed(0).padStart(2)}%`
  );
}

console.log('\n=== Experiment 2B: Well-Poisoning (Bait 4 fights with Style A, switch to Style B on Fight 5) ===');
const pairs = [];
for (const baitBot of habitBots) {
  for (const realBot of habitBots) {
    if (baitBot === realBot) continue;
    let poisDied = 0, poisTaken = 0, adaptDied = 0, adaptTaken = 0, naiveDied = 0, naiveTaken = 0;

    for (let tr = 0; tr < TRIALS; tr++) {
      const r1 = rng(tr * 2027 + 7);
      const veilPois = makeITE(cells, { beta: 0.7 });
      for (let e = 0; e < 4; e++) {
        const idx = veilPois.pick(r1);
        const o = sampleOutcome(cells[idx], baitBot, r1);
        veilPois.update(idx, o.y);
      }
      const resPois = sampleOutcome(cells[veilPois.pickExploit()], realBot, r1);
      poisDied += resPois.heroDied; poisTaken += resPois.taken;

      const veilAd = makeITE(cells, { beta: 0.7 });
      for (let e = 0; e < 4; e++) {
        const idx = veilAd.pick(r1);
        const o = sampleOutcome(cells[idx], realBot, r1);
        veilAd.update(idx, o.y);
      }
      const resAd = sampleOutcome(cells[veilAd.pickExploit()], realBot, r1);
      adaptDied += resAd.heroDied; adaptTaken += resAd.taken;

      const resNaive = sampleOutcome(cells[Math.floor(r1() * cells.length)], realBot, r1);
      naiveDied += resNaive.heroDied; naiveTaken += resNaive.taken;
    }

    pairs.push({
      baitBot, realBot,
      poisonedDied: +(poisDied / TRIALS).toFixed(3),
      naiveDied: +(naiveDied / TRIALS).toFixed(3),
      adaptedDied: +(adaptDied / TRIALS).toFixed(3),
      poisonedTaken: +(poisTaken / TRIALS).toFixed(1),
      naiveTaken: +(naiveTaken / TRIALS).toFixed(1),
      adaptedTaken: +(adaptTaken / TRIALS).toFixed(1),
      poisonAdvantageVsAdapted: +((adaptDied - poisDied) / TRIALS).toFixed(3),
      poisonAdvantageVsNaive: +((naiveDied - poisDied) / TRIALS).toFixed(3),
      takenSavedVsAdapted: +((adaptTaken - poisTaken) / TRIALS).toFixed(1),
      takenSavedVsNaive: +((naiveTaken - poisTaken) / TRIALS).toFixed(1),
    });
  }
}

pairs.sort((a, b) => (b.poisonAdvantageVsNaive + b.poisonAdvantageVsAdapted) - (a.poisonAdvantageVsNaive + a.poisonAdvantageVsAdapted));
for (const p of pairs.slice(0, 8)) {
  console.log(
    `  Bait=${p.baitBot.padEnd(6)} -> Real=${p.realBot.padEnd(6)} | E5 died: Poisoned ${(p.poisonedDied*100).toFixed(0).padStart(2)}% vs Naive ${(p.naiveDied*100).toFixed(0).padStart(2)}% vs Adapted ${(p.adaptedDied*100).toFixed(0).padStart(2)}%` +
    ` | dmg: ${p.poisonedTaken.toFixed(0)} vs ${p.naiveTaken.toFixed(0)} vs ${p.adaptedTaken.toFixed(0)}`
  );
}

writeFileSync(new URL('./cultural_drift_results.json', import.meta.url), JSON.stringify({ habitResults, pairs }, null, 2));
console.log('\nSaved cultural_drift_results.json');
