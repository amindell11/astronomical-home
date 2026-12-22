// Round 5 Validation Block 1 — Fresh held-out seeds 47001..47032 (32 seeds), Endless Fights (petri/more.mjs) 90s & 180s
// Main setting: unified Shoal vs Round 4 weld control vs today:shoal + greed ablation (shoal_nodock) + shoal_trophy
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import { reinforce } from '../petri/more.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld from './brains/scrap_weld.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 47001 + i);
const ALL_PLAYERS = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'human_pace', 'quiet_pass', 'drop_loot_and_run', 'feed_and_run'];
const CORE_PLAYERS = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow'];
const BOSS_PLAYERS = ['kite49', 'kite38', 'circle', 'human_pace'];
const ARMS = [
  ['shoal',        () => shoal('shoal'),        ALL_PLAYERS],
  ['shoal_trophy', () => shoal('shoal_trophy'), CORE_PLAYERS],
  ['shoal_nodock', () => shoal('shoal_nodock'), BOSS_PLAYERS],
  ['r4_weld',      () => scrapWeld('weld'),     ALL_PLAYERS],
  ['today',        () => today('shoal'),        ALL_PLAYERS],
];

const med = (arr) => {
  if (!arr.length) return null;
  const s = [...arr].sort((a, b) => a - b);
  const m = Math.floor(s.length / 2);
  return s.length % 2 ? +s[m].toFixed(1) : +((s[m - 1] + s[m]) / 2).toFixed(1);
};

function runCell(mkBrain, playerName) {
  const agg = {
    n: SEEDS.length,
    alive90: 0, alive180: 0,
    zeroDmg90: 0, esc65_90: 0,
    boss2_90: 0, boss3_90: 0, boss2_180: 0, boss3_180: 0,
    killsPerMinSum: 0, weldsPerMinSum: 0, bankedPerMinSum: 0, dmgPerMinSum: 0,
    weldsTotalSum: 0, bankedTotalSum: 0,
    farTicks: 0, allTicks: 0, tSurvSum: 0,
    boss3Times: [], stopWinFromW1: [],
  };
  const isNonWipe = playerName === 'quiet_pass' || playerName === 'drop_loot_and_run' || playerName === 'feed_and_run';
  const maxT = isNonWipe ? 90 : 180;

  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = mkBrain();
    const p = getR5Player(playerName, b);
    const hp0 = w.hero.hull + w.hero.shield;

    let maxW90 = 0, maxW180 = 0, tFirstBoss3 = null, boss3HaulerId = null;
    const shipFirstWeldT = new Map();
    let recorded90 = false, prevKills = 0, evIdx = 0, foeShotDmg = 0;

    while (w.t < maxT && w.hero.alive) {
      more();
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      for (; evIdx < w.events.length; evIdx++) {
        const ev = w.events[evIdx];
        if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
      }

      prevKills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
      if (w.tick % 10 === 0) {
        const team = foes(w);
        if (team.length) {
          agg.allTicks++;
          if (Math.min(...team.map(s => dist(s, w.hero))) > 60) agg.farTicks++;
        }
        for (const s of team) {
          const nw = s.welds?.length ?? 0;
          if (nw >= 1 && !shipFirstWeldT.has(s.id)) shipFirstWeldT.set(s.id, w.t);
          if (nw > maxW180) maxW180 = nw;
          if (w.t <= 90 && nw > maxW90) maxW90 = nw;
          if (nw >= 3 && tFirstBoss3 === null) { tFirstBoss3 = w.t; boss3HaulerId = s.id; }
        }
      }
      if (!recorded90 && w.t >= 90) {
        recorded90 = true;
        if (w.hero.alive) agg.alive90++;
        if (w.hero.alive && foeShotDmg < 1) agg.zeroDmg90++;
        const team = foes(w);
        const minD = team.length ? Math.min(...team.map(s => dist(s, w.hero))) : 999;
        if (w.hero.alive && minD >= 65) agg.esc65_90++;
        if (maxW90 >= 2) agg.boss2_90++;
        if (maxW90 >= 3) agg.boss3_90++;
      }
    }
    if (!recorded90) {
      if (w.hero.alive && maxT === 90) {
        agg.alive90++;
        if (foeShotDmg < 1) agg.zeroDmg90++;
        const team = foes(w);
        const minD = team.length ? Math.min(...team.map(s => dist(s, w.hero))) : 999;
        if (minD >= 65) agg.esc65_90++;
      }
      if (maxW90 >= 2) agg.boss2_90++;
      if (maxW90 >= 3) agg.boss3_90++;
    }
    if (w.hero.alive) agg.alive180++;
    if (maxW180 >= 2) agg.boss2_180++;
    if (maxW180 >= 3) agg.boss3_180++;

    const mins = Math.max(1 / 60, w.t / 60);
    const st = b.stats?.() ?? {};
    agg.tSurvSum += w.t;
    agg.killsPerMinSum += prevKills / mins;
    agg.weldsPerMinSum += (st.weldsCompleted ?? 0) / mins;
    agg.bankedPerMinSum += (st.bankedHulls ?? 0) / mins;
    agg.dmgPerMinSum += w.hero.taken / mins;
    agg.weldsTotalSum += (st.weldsCompleted ?? 0);
    agg.bankedTotalSum += (st.bankedHulls ?? 0);
    if (tFirstBoss3 !== null) {
      agg.boss3Times.push(tFirstBoss3);
      if (shipFirstWeldT.has(boss3HaulerId)) agg.stopWinFromW1.push(tFirstBoss3 - shipFirstWeldT.get(boss3HaulerId));
    }
  }

  const N = agg.n;
  return {
    n: N,
    alive90Pct: +(100 * agg.alive90 / N).toFixed(1),
    alive180Pct: isNonWipe ? null : +(100 * agg.alive180 / N).toFixed(1),
    zeroDmg90Pct: +(100 * agg.zeroDmg90 / N).toFixed(1),
    esc65_90Pct: +(100 * agg.esc65_90 / N).toFixed(1),
    boss2_90Pct: +(100 * agg.boss2_90 / N).toFixed(1),
    boss3_90Pct: +(100 * agg.boss3_90 / N).toFixed(1),
    boss2_180Pct: isNonWipe ? null : +(100 * agg.boss2_180 / N).toFixed(1),
    boss3_180Pct: isNonWipe ? null : +(100 * agg.boss3_180 / N).toFixed(1),
    killsPerMin: +(agg.killsPerMinSum / N).toFixed(2),
    weldsPerMin: +(agg.weldsPerMinSum / N).toFixed(2),
    bankedPerMin: +(agg.bankedPerMinSum / N).toFixed(2),
    dmgPerMin: +(agg.dmgPerMinSum / N).toFixed(1),
    pctFar60: agg.allTicks ? +(100 * agg.farTicks / agg.allTicks).toFixed(1) : 0,
    meanTSurv: +(agg.tSurvSum / N).toFixed(1),
    medBoss3T: med(agg.boss3Times),
    medWinFromW1: med(agg.stopWinFromW1),
  };
}

const out = { block: 'R5-1_endless', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, results: {} };
for (const [armName, mkBrain, plList] of ARMS) {
  out.results[armName] = {};
  for (const pl of plList) {
    const r = runCell(mkBrain, pl);
    out.results[armName][pl] = r;
    console.log(
      `${armName.padEnd(13)} | ${pl.padEnd(12)} | a90=${String(r.alive90Pct).padStart(5)}% a180=${String(r.alive180Pct ?? '-').padStart(5)}% | 3w90=${String(r.boss3_90Pct).padStart(5)}% 3w180=${String(r.boss3_180Pct ?? '-').padStart(5)}% | k/m=${String(r.killsPerMin).padStart(4)} w/m=${String(r.weldsPerMin).padStart(4)} b/m=${String(r.bankedPerMin).padStart(4)} | >60u=${String(r.pctFar60).padStart(4)}%`
    );
  }
}
writeFileSync('neon/r5_block1_endless.json', JSON.stringify(out, null, 2));
console.log('Wrote neon/r5_block1_endless.json');
