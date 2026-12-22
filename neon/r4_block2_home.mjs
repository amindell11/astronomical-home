// Round 4 Block 2 (Fresh seeds 32001..32048, 48 seeds, 90 s):
// Requirement 2: Break the 90 s standoff WITHOUT a rule, phase, or threshold — using ONE continuous
// carriedMass^1.35 * homeDock term inside Phi(q) (frozen wHome=5.2, HOME_DIST=72 from dev block 30001..30016).
// Paired controls: weld_nodock (exact same brain + dock drawn, wHome=0), combat_only, today:shoal.
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld, { weldWorldPos } from './brains/scrap_weld.mjs';
import { getR4Player } from './r4_harness.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 32001 + i);
const PLAYERS = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'cut_dock', 'flank_behind'];
const ARMS = [
  ['weld_home',   () => scrapWeld('weld_home')],
  ['weld_nodock', () => scrapWeld('weld', { home: false, showDock: true, wHome: 0 })],
  ['combat_only', () => scrapWeld('combat_only')],
  ['today',       () => today('shoal')],
];

function runArm(mkBrain, playerName) {
  let pureClr = 0, bankExit = 0, died = 0, unfin = 0;
  let dmg = 0, welds = 0, banked = 0, blocks = 0, tSum = 0, far = 0, ticks = 0, killsSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain();
    const p = getR4Player(playerName, b);
    while (w.t < 90 && w.hero.alive && foes(w).length) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (w.tick % 10 === 0) for (const s of foes(w)) { ticks++; if (dist(s, w.hero) > 60) far++; }
    }
    const st = b.stats?.() ?? {};
    const bh = st.bankedHulls ?? 0;
    if (!w.hero.alive) died++;
    else if (foes(w).length) unfin++;
    else if (bh > 0) bankExit++;
    else pureClr++;
    dmg += w.hero.taken;
    welds += st.weldsCompleted ?? 0;
    banked += bh;
    blocks += st.shieldBlocks ?? 0;
    tSum += w.t;
    killsSum += w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
  }
  const N = SEEDS.length;
  const mins = Math.max(1 / 60, (tSum / N) / 60);
  return {
    n: N,
    pureClr: +(pureClr / N).toFixed(3),
    bankExit: +(bankExit / N).toFixed(3),
    died: +(died / N).toFixed(3),
    unfinished: +(unfin / N).toFixed(3),
    dmg: +(dmg / N).toFixed(1),
    welds: +(welds / N).toFixed(2),
    banked: +(banked / N).toFixed(2),
    blocks: +(blocks / N).toFixed(1),
    sec: +(tSum / N).toFixed(1),
    killsPerMin: +((killsSum / N) / mins).toFixed(2),
    far60: +(far / Math.max(1, ticks)).toFixed(3),
  };
}

console.log('=== ROUND 4 BLOCK 2: BREAKING THE STANDOFF VIA CONTINUOUS eHome (48 fresh seeds 32001..32048, 90 s) ===');
const out = {};
for (const [aname, mk] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runArm(mk, p);
    out[aname][p] = r;
    console.log(`  ${p.padEnd(12)} pureClr=${(100*r.pureClr).toFixed(0).padStart(3)}% bankExit=${(100*r.bankExit).toFixed(0).padStart(3)}% died=${(100*r.died).toFixed(0).padStart(3)}% unfin=${(100*r.unfinished).toFixed(0).padStart(3)}% bnk=${r.banked.toFixed(2)} w=${r.welds.toFixed(2)} blk=${r.blocks.toFixed(1).padStart(4)} d=${r.dmg.toFixed(0).padStart(3)} t=${r.sec.toFixed(0).padStart(2)}s >60u=${(100*r.far60).toFixed(0).padStart(2)}%`);
  }
}

// Record paired visual traces on the exact same seed where weld_home banks vs kite49 AND cut_dock stops it!
function recHome(arm, playerName, seed) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = arm === 'weld_home' ? scrapWeld('weld_home') : scrapWeld('weld', { home: false, showDock: true, wHome: 0 });
  const p = getR4Player(playerName, b);
  const frames = [];
  while (w.t < 85 && w.hero.alive && foes(w).length) {
    p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (w.tick % 6 === 0) {
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [
          +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0,
          (s.welds ?? []).map(wld => { const wp = weldWorldPos(s, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; })
        ] : null),
        cousins: st.cousins.map(c => c.alive ? [+c.x.toFixed(2), +c.y.toFixed(2)] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2)]),
      });
    }
  }
  const st = b.stats();
  return {
    arm, playerName, seed, banked: st.bankedHulls, welds: st.weldsCompleted, t: +w.t.toFixed(1),
    homeDock: st.homeDock, rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank), frames,
  };
}

let traceSeed = 32001;
for (const sd of SEEDS) {
  const tk = recHome('weld_home', 'kite49', sd);
  const tc = recHome('weld_home', 'cut_dock', sd);
  if (tk.banked >= 1 && tk.t < 75 && tc.banked === 0) {
    traceSeed = sd;
    writeFileSync(new URL('./trace_r4_home_kite49.json', import.meta.url), JSON.stringify(tk));
    writeFileSync(new URL('./trace_r4_home_cutdock.json', import.meta.url), JSON.stringify(tc));
    break;
  }
}

writeFileSync(new URL('./r4_block2_home.json', import.meta.url), JSON.stringify({ seedBlock: '32001..32048', seeds: SEEDS, traceSeed, out }, null, 2));
console.log(`\nSaved neon/r4_block2_home.json (traceSeed=${traceSeed})`);
