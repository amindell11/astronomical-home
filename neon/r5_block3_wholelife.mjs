// Round 5 Validation Block 3 — Fresh held-out seeds 49001..49048 (48 seeds)
// (A) Pre-notice 30s sorting vs Wonder's ordinary.mjs (same seeds) + trace_r5_prenotice.json
// (B) 1v4 single-squad combat (90s): shoal, shoal_trophy, shoal_nodock vs r4_weld, r4_weld_home, today
// (C) Post-death 10s & 15s player-hull capture (conditioned on >=1 Shoal survivor) + trace_r5_postdeath.json
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import ordinary from '../wonder/brains/ordinary.mjs';
import scrapWeld from './brains/scrap_weld.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 49001 + i);
const COMBAT_SEEDS = SEEDS.slice(0, 32); // 49001..49032 (32 fresh seeds for 1v4 matrix; full 48 seeds for pre-notice & post-death!)

const med = (arr) => {
  if (!arr.length) return null;
  const s = [...arr].sort((a, b) => a - b);
  const m = Math.floor(s.length / 2);
  return s.length % 2 ? +s[m].toFixed(2) : +((s[m - 1] + s[m]) / 2).toFixed(2);
};

// (A) Pre-notice 30s sorting (player absent): shoal vs wonder ordinary shoal-day
const preNotice = {};
let preTrace = null;
for (const [label, kind] of [['shoal', 'shoal'], ['wonder_ordinary', 'wonder']]) {
  let closedSum = 0, sortedSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999;
    const b = kind === 'shoal' ? shoal('shoal') : ordinary('shoal-day');
    b.act(w, foes(w));
    const getItems = () => kind === 'shoal'
      ? { pile: b.stats().pile, wrecks: b.stats().hulls.filter(c => !c.armed) }
      : { pile: b.state.pile, wrecks: b.state.wrecks };
    const init = getItems();
    const d0 = init.wrecks.map(c => dist(c, init.pile));
    const rec = (kind === 'shoal' && seed === 49002) ? [] : null;
    for (let tick = 0; tick < 1500; tick++) {
      b.act(w, foes(w));
      step(w);
      if (rec && tick % 10 === 0) {
        const st = b.stats();
        rec.push({
          t: +w.t.toFixed(2),
          ships: foes(w).map(s => ({ id: s.id, x: +s.x.toFixed(1), y: +s.y.toFixed(1), yaw: +s.yaw.toFixed(2) })),
          hulls: st.hulls.filter(c => c.alive).map(c => ({ id: c.id, x: +c.x.toFixed(1), y: +c.y.toFixed(1), sorted: c.sorted })),
          tethers: w.tethers.map(r => ({ ax: +r.a.x.toFixed(1), ay: +r.a.y.toFixed(1), bx: +r.b.x.toFixed(1), by: +r.b.y.toFixed(1) })),
          pile: st.pile,
        });
      }
    }
    const fin = getItems();
    const d1 = fin.wrecks.map(c => dist(c, fin.pile));
    closedSum += d0.reduce((a, v, i) => a + (v - d1[i]), 0);
    sortedSum += kind === 'shoal'
      ? b.stats().sortedDerelicts
      : fin.wrecks.filter(c => dist(c, fin.pile) <= 9.0).length;
    if (rec) preTrace = { seed, pile: init.pile, frames: rec };
  }
  preNotice[label] = {
    n: SEEDS.length,
    meanClosedU: +(closedSum / SEEDS.length).toFixed(1),
    meanSortedOf3: +(sortedSum / SEEDS.length).toFixed(2),
  };
  console.log(`PRE-NOTICE ${label.padEnd(16)}: closed=${preNotice[label].meanClosedU}u  sorted=${preNotice[label].meanSortedOf3}/3`);
}

// (B) 1v4 Single-squad combat (90s)
const ALL_C = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'flank_behind'];
const KEY_C = ['kite49', 'kite38', 'circle', 'deny_tow'];
const COMBAT_ARMS = [
  ['shoal',        () => shoal('shoal'),          ALL_C],
  ['shoal_trophy', () => shoal('shoal_trophy'),   ALL_C],
  ['shoal_nodock', () => shoal('shoal_nodock'),   KEY_C],
  ['r4_weld',      () => scrapWeld('weld'),       ALL_C],
  ['r4_weld_home', () => scrapWeld('weld_home'),  KEY_C],
  ['today',        () => today('shoal'),          ALL_C],
];
const combat = {};
for (const [armName, mkBrain, plList] of COMBAT_ARMS) {
  combat[armName] = {};
  for (const pl of plList) {
    let clr = 0, died = 0, bankExit = 0, unfin = 0;
    let dmgSum = 0, weldsSum = 0, bankedSum = 0, farTicks = 0, allTicks = 0, tSum = 0;
    for (const seed of COMBAT_SEEDS) {
      const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
      const b = mkBrain();
      const p = getR5Player(pl, b);
      while (w.t < 90 && w.hero.alive && foes(w).length > 0) {
        p.act(w, w.hero);
        b.act(w, foes(w));
        step(w);
        if (w.tick % 10 === 0) {
          const team = foes(w);
          if (team.length) {
            allTicks++;
            if (Math.min(...team.map(s => dist(s, w.hero))) > 60) farTicks++;
          }
        }
      }
      const st = b.stats?.() ?? {};
      const bankedAny = (st.bankedShips ?? 0) > 0 || (st.extractedShips ?? 0) > 0;
      if (!w.hero.alive) died++;
      else if (foes(w).length === 0) { if (bankedAny) bankExit++; else clr++; }
      else unfin++;
      dmgSum += w.hero.taken;
      weldsSum += (st.weldsCompleted ?? 0);
      bankedSum += (st.bankedHulls ?? st.extractedHulls ?? 0);
      tSum += w.t;
    }
    const N = COMBAT_SEEDS.length;
    const r = {
      n: N,
      clearedPct: +(100 * clr / N).toFixed(1),
      diedPct: +(100 * died / N).toFixed(1),
      bankExitPct: +(100 * bankExit / N).toFixed(1),
      unfinPct: +(100 * unfin / N).toFixed(1),
      pctFar60: allTicks ? +(100 * farTicks / allTicks).toFixed(1) : 0,
      meanWelds: +(weldsSum / N).toFixed(2),
      meanBanked: +(bankedSum / N).toFixed(2),
      meanDmg: +(dmgSum / N).toFixed(1),
      meanT: +(tSum / N).toFixed(1),
    };
    combat[armName][pl] = r;
    console.log(`1v4 ${armName.padEnd(13)} | ${pl.padEnd(12)} | clr=${String(r.clearedPct).padStart(5)}% died=${String(r.diedPct).padStart(5)}% bnk=${String(r.bankExitPct).padStart(5)}% unf=${String(r.unfinPct).padStart(5)}% | >60u=${String(r.pctFar60).padStart(4)}% w=${r.meanWelds}`);
  }
}

// (C) Post-death 10s & 15s capture (conditioned on >=1 Shoal surviving when hero falls)
const postDeath = { heroDiedWithSurvivors: 0, roped10: 0, bolted10: 0, banked10: 0, bolted15: 0, banked15: 0, ropeTs: [], boltTs: [], bankTs: [] };
let postTrace = null;
for (const seed of SEEDS) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  // Natural duel with realistic low-shield entry (like arriving damaged in an endless run) so hero falls with >=1 survivor
  w.hero.shield = 0; w.hero.hull = 115;
  const b = shoal('shoal');
  const p = getR5Player('rush', b);
  let tDie = null, tRope = null, tBolt = null, tBank = null;
  let r10 = false, b10 = false, k10 = false;
  const rec = [];

  for (let tick = 0; tick < 3000; tick++) {
    if (w.hero.alive) p.act(w, w.hero);
    b.act(w, foes(w));
    step(w);
    if (!w.hero.alive && tDie === null) {
      if (foes(w).length === 0) break;
      tDie = w.t;
      postDeath.heroDiedWithSurvivors++;
    }
    if (tDie !== null) {
      const dt = w.t - tDie;
      const st = b.stats();
      if (tRope === null && st.playerCorpseRoped) tRope = dt;
      if (tBolt === null && st.playerCorpseWelded) tBolt = dt;
      if (tBank === null && st.playerCorpseBanked) tBank = dt;
      if (dt <= 10.05) {
        if (st.playerCorpseRoped) r10 = true;
        if (st.playerCorpseWelded) b10 = true;
        if (st.playerCorpseBanked) k10 = true;
      }
      if (!postTrace && tick % 5 === 0 && dt <= 12.5) {
        rec.push({
          dt: +dt.toFixed(2),
          heroDie: { x: +w.hero.x.toFixed(1), y: +w.hero.y.toFixed(1) },
          ships: foes(w).map(s => ({ id: s.id, x: +s.x.toFixed(1), y: +s.y.toFixed(1), yaw: +s.yaw.toFixed(2), nw: s.welds?.length ?? 0, hasTrophy: (s.welds ?? []).some(x => x.isTrophy) })),
          hulls: st.hulls.filter(c => c.alive).map(c => ({ id: c.id, x: +c.x.toFixed(1), y: +c.y.toFixed(1), armed: c.armed, isTrophy: !!c.isTrophy })),
          tethers: w.tethers.map(r => ({ ax: +r.a.x.toFixed(1), ay: +r.a.y.toFixed(1), bx: +r.b.x.toFixed(1), by: +r.b.y.toFixed(1) })),
          pile: st.pile,
          bankedTrophy: st.playerCorpseBanked,
        });
      }
      if (dt >= 15.0) break;
    }
  }
  if (tDie !== null) {
    const st = b.stats();
    if (r10) postDeath.roped10++;
    if (b10) postDeath.bolted10++;
    if (k10) postDeath.banked10++;
    if (st.playerCorpseWelded) postDeath.bolted15++;
    if (st.playerCorpseBanked) postDeath.banked15++;
    if (tRope !== null) postDeath.ropeTs.push(tRope);
    if (tBolt !== null) postDeath.boltTs.push(tBolt);
    if (tBank !== null) postDeath.bankTs.push(tBank);
    if (!postTrace && k10 && rec.length > 10) {
      postTrace = { seed, tDie: +tDie.toFixed(2), tRope: +tRope.toFixed(2), tBolt: +tBolt.toFixed(2), tBank: +tBank.toFixed(2), pile: b.stats().pile, frames: rec };
    }
  }
}

const M = Math.max(1, postDeath.heroDiedWithSurvivors);
const postSummary = {
  nEligible: postDeath.heroDiedWithSurvivors,
  roped10Pct: +(100 * postDeath.roped10 / M).toFixed(1),
  bolted10Pct: +(100 * postDeath.bolted10 / M).toFixed(1),
  banked10Pct: +(100 * postDeath.banked10 / M).toFixed(1),
  bolted15Pct: +(100 * postDeath.bolted15 / M).toFixed(1),
  banked15Pct: +(100 * postDeath.banked15 / M).toFixed(1),
  medRopeS: med(postDeath.ropeTs),
  medBoltS: med(postDeath.boltTs),
  medBankS: med(postDeath.bankTs),
};
console.log(`POST-DEATH (n=${M}): 10s rope=${postSummary.roped10Pct}% bolt=${postSummary.bolted10Pct}% bank=${postSummary.banked10Pct}% | 15s bolt=${postSummary.bolted15Pct}% bank=${postSummary.banked15Pct}% | med tRope=${postSummary.medRopeS}s tBolt=${postSummary.medBoltS}s tBank=${postSummary.medBankS}s`);

const out = { block: 'R5-3_wholelife', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, preNotice, combat, postDeath: postSummary };
writeFileSync('neon/r5_block3_wholelife.json', JSON.stringify(out, null, 2));
if (preTrace) writeFileSync('neon/trace_r5_prenotice.json', JSON.stringify(preTrace));
if (postTrace) writeFileSync('neon/trace_r5_postdeath.json', JSON.stringify(postTrace));
console.log('Wrote neon/r5_block3_wholelife.json & traces');
