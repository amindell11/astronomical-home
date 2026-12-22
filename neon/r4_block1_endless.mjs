// Round 4 Block 1 (Fresh seeds 31001..31032, 32 seeds, continuous fights via petri/more.mjs at 90 s & 180 s):
// Requirement 1: Does the 3-hull accidental boss build itself when wiping the squad isn't on offer?
// Measures 90 s and 180 s boss emergence rates, time window the player had to stop it, and per-minute rates
// across bot-pace players AND a human-paced player (~4-6 kills/min).
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import { reinforce } from '../petri/more.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld, { weldWorldPos } from './brains/scrap_weld.mjs';
import { getR4Player } from './r4_harness.mjs';

const SEEDS = Array.from({ length: 32 }, (_, i) => 31001 + i);
const PLAYERS = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'human_pace'];
const ARMS = [
  ['weld_endless',      () => scrapWeld('weld')],
  ['weld_home_endless', () => scrapWeld('weld_home')],
  ['combat_endless',    () => scrapWeld('combat_only')],
  ['today_endless',     () => today('shoal')],
];

function runEndlessArm(mkBrain, playerName) {
  const agg = {
    n: SEEDS.length,
    alive90: 0, alive180: 0,
    boss2_90: 0, boss3_90: 0, boss2_180: 0, boss3_180: 0,
    killsPerMinSum: 0, weldsPerMinSum: 0, bankedPerMinSum: 0, dmgPerMinSum: 0,
    weldsTotalSum: 0, bankedTotalSum: 0, blocksSum: 0,
    farTicks: 0, allTicks: 0,
    tSurvSum: 0,
    boss3Times: [],      // t when first 3-weld ship formed
    stopWinFromKill: [], // t_3rd_weld - t_1st_kill
    stopWinFromW1: [],   // t_3rd_weld - t_that_ship_1st_weld
  };

  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal'); // default: keep=2, gap=2, size=2, ring=55, rivalEach=3
    const b = mkBrain();
    const p = getR4Player(playerName, b);

    let maxW90 = 0, maxW180 = 0;
    let tFirstKill = null, tFirstBoss3 = null, boss3HaulerId = null;
    const shipFirstWeldT = new Map();
    let recorded90 = false;
    let prevKills = 0;

    while (w.t < 180 && w.hero.alive) {
      more();
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);

      // Track first kill time & per-ship weld growth timestamps
      const curKills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
      if (tFirstKill === null && curKills > 0) tFirstKill = w.t;
      prevKills = curKills;

      if (w.tick % 10 === 0) {
        for (const s of foes(w)) {
          agg.allTicks++;
          if (dist(s, w.hero) > 60) agg.farTicks++;
          const nw = s.welds?.length ?? 0;
          if (nw >= 1 && !shipFirstWeldT.has(s.id)) shipFirstWeldT.set(s.id, w.t);
          if (nw > maxW180) maxW180 = nw;
          if (w.t <= 90 && nw > maxW90) maxW90 = nw;
          if (nw >= 3 && tFirstBoss3 === null) {
            tFirstBoss3 = w.t;
            boss3HaulerId = s.id;
          }
        }
      }
      if (!recorded90 && w.t >= 90) {
        recorded90 = true;
        if (w.hero.alive) agg.alive90++;
        if (maxW90 >= 2) agg.boss2_90++;
        if (maxW90 >= 3) agg.boss3_90++;
      }
    }
    if (!recorded90) {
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
    agg.weldsTotalSum += st.weldsCompleted ?? 0;
    agg.bankedTotalSum += st.bankedHulls ?? 0;
    agg.blocksSum += st.shieldBlocks ?? 0;
    if (tFirstBoss3 !== null) {
      agg.boss3Times.push(+tFirstBoss3.toFixed(1));
      if (tFirstKill !== null) agg.stopWinFromKill.push(+(tFirstBoss3 - tFirstKill).toFixed(1));
      if (shipFirstWeldT.has(boss3HaulerId)) agg.stopWinFromW1.push(+(tFirstBoss3 - shipFirstWeldT.get(boss3HaulerId)).toFixed(1));
    }
  }

  const med = arr => { if (!arr.length) return null; const s = [...arr].sort((a, b) => a - b); return s[Math.floor(s.length / 2)]; };
  const N = agg.n;
  return {
    n: N,
    alive90: +(agg.alive90 / N).toFixed(3),
    alive180: +(agg.alive180 / N).toFixed(3),
    boss2_90: +(agg.boss2_90 / N).toFixed(3),
    boss3_90: +(agg.boss3_90 / N).toFixed(3),
    boss2_180: +(agg.boss2_180 / N).toFixed(3),
    boss3_180: +(agg.boss3_180 / N).toFixed(3),
    killsPerMin: +(agg.killsPerMinSum / N).toFixed(2),
    weldsPerMin: +(agg.weldsPerMinSum / N).toFixed(2),
    bankedPerMin: +(agg.bankedPerMinSum / N).toFixed(2),
    dmgPerMin: +(agg.dmgPerMinSum / N).toFixed(1),
    blocks: +(agg.blocksSum / N).toFixed(1),
    tSurv: +(agg.tSurvSum / N).toFixed(1),
    far60: +(agg.farTicks / Math.max(1, agg.allTicks)).toFixed(3),
    boss3Count: agg.boss3Times.length,
    medBoss3T: med(agg.boss3Times),
    medWinFromKill: med(agg.stopWinFromKill),
    medWinFromW1: med(agg.stopWinFromW1),
  };
}

console.log('=== ROUND 4 BLOCK 1: CONTINUOUS REINFORCED FIGHTS (32 fresh seeds 31001..31032, 90 s & 180 s) ===');
const out = {};
for (const [aname, mk] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runEndlessArm(mk, p);
    out[aname][p] = r;
    const winStr = r.boss3Count ? `t3=${r.medBoss3T}s(win=${r.medWinFromW1}s)` : 't3=-';
    console.log(`  ${p.padEnd(11)} alive90/180=${(100*r.alive90).toFixed(0).padStart(3)}/${(100*r.alive180).toFixed(0).padStart(3)}%  2w=${(100*r.boss2_90).toFixed(0).padStart(3)}/${(100*r.boss2_180).toFixed(0).padStart(3)}%  3w=${(100*r.boss3_90).toFixed(0).padStart(3)}/${(100*r.boss3_180).toFixed(0).padStart(3)}%  k/m=${r.killsPerMin.toFixed(1).padStart(4)}  w/m=${r.weldsPerMin.toFixed(1).padStart(4)}  b/m=${r.bankedPerMin.toFixed(1).padStart(3)}  d/m=${r.dmgPerMin.toFixed(0).padStart(3)}  >60u=${(100*r.far60).toFixed(0).padStart(2)}%  ${winStr}`);
  }
}

// Record one organic 3-weld emergence trace in weld_endless vs kite49 for 200 px visual proof!
let traceSeed = null;
for (const seed of SEEDS) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const more = reinforce(w, 'shoal');
  const b = scrapWeld('weld');
  const p = getR4Player('kite49', b);
  const frames = [];
  let hit3 = false, hit3T = 999;
  while (w.t < 150 && w.hero.alive && w.t < hit3T + 14) {
    more(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (!hit3 && foes(w).some(s => (s.welds?.length ?? 0) >= 3)) { hit3 = true; hit3T = w.t; }
    if (w.tick % 10 === 0) {
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        hero: [w.hero.x, w.hero.y, w.hero.yaw].map(v => +v.toFixed(2)),
        foes: foes(w).map(s => [
          s.id, +(s.x.toFixed(2)), +(s.y.toFixed(2)), +(s.yaw.toFixed(3)), s.rank === 'rival' ? 1 : 0,
          (s.welds ?? []).map(wld => { const wp = weldWorldPos(s, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; })
        ]),
        cousins: st.cousins.filter(c => c.alive).map(c => [+c.x.toFixed(2), +c.y.toFixed(2)]),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2)]),
      });
    }
  }
  if (hit3) {
    traceSeed = seed;
    writeFileSync(new URL('./trace_r4_endless_boss.json', import.meta.url), JSON.stringify({
      seed, hit3T: +hit3T.toFixed(1), rocks: [...w.cells.values()].flat(), frames,
    }));
    break;
  }
}

writeFileSync(new URL('./r4_block1_endless.json', import.meta.url), JSON.stringify({ seedBlock: '31001..31032', seeds: SEEDS, traceSeed, out }, null, 2));
console.log(`\nSaved neon/r4_block1_endless.json (traceSeed=${traceSeed})`);
