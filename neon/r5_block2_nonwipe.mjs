// Round 5 Validation Block 2 — Fresh held-out seeds 48001..48048 (48 seeds), Non-Wipe Ways to Win/Leave + Break Tests
// Head-to-head: shoal (unified R5) vs r4_weld (Round 4 control) vs today (shipped Shoal control)
// Also records crisp 200-px visual traces: trace_r5_feed_vs_run.json and trace_r5_trade_vs_steal.json
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist, headingOf, wrap } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld from './brains/scrap_weld.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 32 }, (_, i) => 48001 + i);
const ARMS = [
  ['shoal',   () => shoal('shoal')],
  ['r4_weld', () => scrapWeld('weld')],
  ['today',   () => today('shoal')],
];
const POLICIES = [
  'quiet_pass', 'slow_approach', 'leave_on_warn', 'quiet_intrude',
  'trade_help', 'shove_help', 'steal_wreck', 'betray_trade',
  'drop_loot_and_run', 'feed_and_run', 'kill_one_and_run', 'just_run', 'feed_too_close',
  'lure_with_wreck', 'lure_empty',
];

const med = (arr) => {
  if (!arr.length) return null;
  const s = [...arr].sort((a, b) => a - b);
  const m = Math.floor(s.length / 2);
  return s.length % 2 ? +s[m].toFixed(2) : +((s[m - 1] + s[m]) / 2).toFixed(2);
};

function runNonWipe(mkBrain, policyName, captureSeeds = null) {
  let hitFights = 0, alive = 0, esc65 = 0, zeroDmg = 0;
  let dmgSum = 0, sortedSum = 0, endDistSum = 0, packOffPileSum = 0, farTicks = 0, allTicks = 0;
  const warnTs = [], hitTs = [], winTs = [];
  const traces = {};

  const dur = (policyName === 'drop_loot_and_run' || policyName === 'feed_and_run' || policyName === 'kill_one_and_run' || policyName === 'just_run' || policyName === 'feed_too_close' || policyName === 'lure_with_wreck' || policyName === 'lure_empty') ? 45 : 35;

  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain();
    const p = getR5Player(policyName, b);
    const rec = captureSeeds?.has(seed) ? [] : null;
    let firstWarn = null, firstHit = null;
    let initPile = null;
    let evIdx = 0, foeShotDmg = 0;

    while (w.t < dur && w.hero.alive) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      if (!initPile) {
        const st0 = b.stats?.() ?? {};
        if (st0.pile) initPile = { x: st0.pile.x, y: st0.pile.y, r: st0.pile.r };
        else {
          const team0 = foes(w);
          const mx = team0.reduce((a, s) => a + s.x, 0) / Math.max(1, team0.length);
          const my = team0.reduce((a, s) => a + s.y, 0) / Math.max(1, team0.length);
          initPile = { x: mx, y: my, r: 10.5 };
        }
      }
      step(w);
      for (; evIdx < w.events.length; evIdx++) {
        const ev = w.events[evIdx];
        if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
      }

      const team = foes(w);
      if (firstHit === null && foeShotDmg > 1) firstHit = w.t;
      if (firstWarn === null && w.hero.alive) {
        let aiming = 0;
        for (const s of team) {
          const ang = Math.abs(wrap(headingOf(w.hero.x - s.x, w.hero.y - s.y) - s.yaw));
          if (ang < 0.48 && dist(s, w.hero) < 44) aiming++;
        }
        if (aiming >= 2) firstWarn = w.t;
      }
      if (w.tick % 10 === 0 && team.length) {
        allTicks++;
        if (Math.min(...team.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
      if (rec && w.tick % 10 === 0) {
        const st = b.stats?.() ?? {};
        rec.push({
          t: +w.t.toFixed(2),
          hero: { x: +w.hero.x.toFixed(1), y: +w.hero.y.toFixed(1), yaw: +w.hero.yaw.toFixed(2), alive: w.hero.alive, dmg: +w.hero.taken.toFixed(0) },
          ships: foes(w).map(s => ({ id: s.id, x: +s.x.toFixed(1), y: +s.y.toFixed(1), yaw: +s.yaw.toFixed(2), nw: s.welds?.length ?? 0 })),
          hulls: (st.hulls ?? []).filter(c => c.alive).map(c => ({ id: c.id, x: +c.x.toFixed(1), y: +c.y.toFixed(1), armed: c.armed, sorted: c.sorted, isTrophy: !!c.isTrophy })),
          tethers: w.tethers.map(r => ({ ax: +r.a.x.toFixed(1), ay: +r.a.y.toFixed(1), bx: +r.b.x.toFixed(1), by: +r.b.y.toFixed(1), side: r.a.side })),
          shots: w.shots.map(q => ({ x: +q.x.toFixed(1), y: +q.y.toFixed(1), side: q.by.side })),
          pile: st.pile ?? initPile,
        });
      }
    }
    const team = foes(w);
    const minD = team.length && w.hero.alive ? Math.min(...team.map(s => dist(s, w.hero))) : (w.hero.alive ? 150 : 0);
    const meanPileD = team.length && initPile ? team.reduce((a, s) => a + dist(s, initPile), 0) / team.length : 0;
    if (foeShotDmg > 1) hitFights++;
    else zeroDmg++;
    if (w.hero.alive) alive++;
    if (w.hero.alive && minD >= 65) esc65++;
    dmgSum += foeShotDmg;
    sortedSum += b.stats?.()?.sortedDerelicts ?? 0;
    endDistSum += Math.min(150, minD);
    packOffPileSum += meanPileD;
    if (firstWarn !== null) warnTs.push(firstWarn);
    if (firstHit !== null) hitTs.push(firstHit);
    if (firstWarn !== null && firstHit !== null) winTs.push(firstHit - firstWarn);
    if (rec) traces[seed] = { seed, policy: policyName, pile: initPile, dmg: +foeShotDmg.toFixed(1), alive: w.hero.alive, endDist: +Math.min(150, minD).toFixed(1), frames: rec };
  }

  const N = SEEDS.length;
  return {
    metrics: {
      n: N,
      hitPct: +(100 * hitFights / N).toFixed(1),
      zeroDmgPct: +(100 * zeroDmg / N).toFixed(1),
      alivePct: +(100 * alive / N).toFixed(1),
      esc65Pct: +(100 * esc65 / N).toFixed(1),
      meanDmg: +(dmgSum / N).toFixed(1),
      meanSorted: +(sortedSum / N).toFixed(2),
      meanEndDist: +(endDistSum / N).toFixed(1),
      meanPackOffPile: +(packOffPileSum / N).toFixed(1),
      pctFar60: allTicks ? +(100 * farTicks / allTicks).toFixed(1) : 0,
      medWarnT: med(warnTs),
      medHitT: med(hitTs),
      medWarnWin: med(winTs),
    },
    traces,
  };
}

const out = { block: 'R5-2_nonwipe', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, results: {} };
const capSet = new Set([48001, 48002, 48003, 48004, 48005, 48006]);
const allTraces = {};
for (const [armName, mkBrain] of ARMS) {
  out.results[armName] = {};
  for (const pol of POLICIES) {
    const cap = (armName === 'shoal' && (pol === 'drop_loot_and_run' || pol === 'steal_wreck' || pol === 'feed_and_run' || pol === 'just_run' || pol === 'trade_help' || pol === 'lure_with_wreck' || pol === 'lure_empty')) ? capSet : null;
    const { metrics, traces } = runNonWipe(mkBrain, pol, cap);
    out.results[armName][pol] = metrics;
    if (cap) allTraces[pol] = traces;
    console.log(
      `${armName.padEnd(8)} | ${pol.padEnd(17)} | hit=${String(metrics.hitPct).padStart(5)}% alive=${String(metrics.alivePct).padStart(5)}% esc=${String(metrics.esc65Pct).padStart(5)}% dmg=${String(metrics.meanDmg).padStart(5)} endD=${String(metrics.meanEndDist).padStart(5)}u offP=${String(metrics.meanPackOffPile).padStart(4)}u win=${metrics.medWarnWin ?? '-'}`
    );
  }
}

const pickSeed = (pA, pB, pred) => [...capSet].find(s => pred(allTraces[pA][s], allTraces[pB][s])) ?? 48001;
const sDrop = pickSeed('drop_loot_and_run', 'steal_wreck', (a, b) => a.alive && a.endDist >= 65 && b.dmg > 60);
const sTrade = pickSeed('trade_help', 'steal_wreck', (a, b) => a.dmg < 10 && b.dmg > 60);
const sLure = pickSeed('lure_with_wreck', 'lure_empty', (a, b) => a.alive);
writeFileSync('neon/r5_block2_nonwipe.json', JSON.stringify(out, null, 2));
writeFileSync('neon/trace_r5_feed_vs_run.json', JSON.stringify({ drop_loot_and_run: allTraces.drop_loot_and_run[sDrop], steal_wreck: allTraces.steal_wreck[sDrop] }));
writeFileSync('neon/trace_r5_trade_vs_steal.json', JSON.stringify({ trade_help: allTraces.trade_help[sTrade], steal_wreck: allTraces.steal_wreck[sTrade] }));
writeFileSync('neon/trace_r5_lure_vs_empty.json', JSON.stringify({ lure_with_wreck: allTraces.lure_with_wreck[sLure], lure_empty: allTraces.lure_empty[sLure] }));
console.log('Wrote neon/r5_block2_nonwipe.json & visual traces (seeds:', sDrop, sTrade, sLure, ')');
