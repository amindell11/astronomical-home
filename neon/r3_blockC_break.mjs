// Round 3 Block C (Fresh seeds 11301..11324, 24 seeds, 90 s):
// Breaking Our Own Work:
//   - `corpse_bait`: deliberately drops 1 minion to create bait, camps 17 u off the corpse, farms haulers walking onto it
//   - `flank_behind`: dashes/circles round behind slow-turning welded ships and holds fire when lined up on their front shield
//   - `deny_tow` vs standard players (`kite49`, `kite38`, `circle`, `rush`)
// Paired across `weld`, `combat_only`, and `neither` to prove the bait exploit is specific to hauling!
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import scrapWeld, { weldWorldPos } from './brains/scrap_weld.mjs';
import { runBlock, fmtRow, getR3Player } from './r3_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 11701 + i);
const PLAYERS = ['corpse_bait', 'flank_behind', 'deny_tow', 'kite49', 'kite38', 'circle', 'rush'];
const ARMS = [
  ['weld', () => scrapWeld('weld')],
  ['neither', () => scrapWeld('neither')],
  ['combat_only', () => scrapWeld('combat_only')],
];

console.log('=== ROUND 3 BLOCK C: BREAKING SCRAP WELD (24 fresh seeds 11701..11724, 90 s) ===');
const out = {};
for (const [aname, mk] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runBlock(SEEDS, mk, p, { seconds: 90 });
    out[aname][p] = r;
    console.log('  ' + fmtRow(p, r));
  }
}

// Record full visual traces (including bolted weld positions & flash states!) for 200 px unlabelled thumbnails
function recordTrace(arm, playerName, seed, seconds = 70) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = scrapWeld(arm);
  const p = getR3Player(playerName, b);
  const frames = [];
  while (w.t < seconds && w.hero.alive && foes(w).length) {
    p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (w.tick % 5 === 0) {
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [
          +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0,
          (s.welds ?? []).map(wld => {
            const wp = weldWorldPos(s, wld);
            return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0, wld.enableShield ? 1 : 0, wld.enableGun ? 1 : 0];
          })
        ] : null),
        cousins: st.cousins.map(c => c.alive ? [+c.x.toFixed(2), +c.y.toFixed(2), c.hitFlash > 0 ? 1 : 0] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2)]),
      });
    }
  }
  const st = b.stats();
  return {
    arm, playerName, seed, cleared: (w.hero.alive && !foes(w).length) ? 1 : 0, died: !w.hero.alive ? 1 : 0,
    taken: +w.hero.taken.toFixed(1), t: +w.t.toFixed(1), welds: st.weldsCompleted, blocks: st.shieldBlocks,
    rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank), frames,
  };
}

// Find a Block C seed where kite49 feeds >= 2 welds so we can visually compare kite49 vs corpse_bait on the EXACT SAME seed!
let bestSeed = 11701;
for (const sd of SEEDS) {
  const tr = recordTrace('weld', 'kite49', sd, 75);
  if (tr.welds >= 2 && tr.blocks >= 15) {
    bestSeed = sd;
    writeFileSync(new URL('./trace_r3_weld_kite49.json', import.meta.url), JSON.stringify(tr));
    break;
  }
}
writeFileSync(new URL('./trace_r3_weld_bait.json', import.meta.url), JSON.stringify(recordTrace('weld', 'corpse_bait', bestSeed, 75)));
writeFileSync(new URL('./trace_r3_weld_flank.json', import.meta.url), JSON.stringify(recordTrace('weld', 'flank_behind', bestSeed, 75)));
writeFileSync(new URL('./trace_r3_combat_kite49.json', import.meta.url), JSON.stringify(recordTrace('combat_only', 'kite49', bestSeed, 75)));

writeFileSync(new URL('./r3_blockC_break.json', import.meta.url), JSON.stringify({ seedBlock: '11701..11724', seeds: SEEDS, traceSeed: bestSeed, out }, null, 2));
console.log(`\nSaved neon/r3_blockC_break.json and traces (traceSeed=${bestSeed})`);
