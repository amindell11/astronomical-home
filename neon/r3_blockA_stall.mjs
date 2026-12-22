// Round 3 Block A (Fresh seeds 11101..11124, 24 seeds, 90 s):
// Quantifies the Round 2 >60 u stall (62% -> fixed) and verifies root-cause elimination with NO leash.
import { writeFileSync } from 'node:fs';
import today from '../petri/brains/today.mjs';
import oldField from './brains/salvage_field.mjs';
import scrapWeld from './brains/scrap_weld.mjs';
import { runBlock, fmtRow } from './r3_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 11101 + i);
const PLAYERS = ['kite49', 'kite38', 'circle', 'rush'];
const ARMS = [
  ['today:shoal', () => today('shoal')],
  ['r2_old_combat', () => oldField('control_combat')],
  ['r2_old_graft', () => oldField('graft_field')],
  ['r3_combat_only', () => scrapWeld('combat_only')],
  ['r3_weld', () => scrapWeld('weld')],
];

console.log('=== ROUND 3 BLOCK A: STALL DIAGNOSIS & FIX (24 fresh seeds 11101..11124, 90 s) ===');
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
writeFileSync(new URL('./r3_blockA_stall.json', import.meta.url), JSON.stringify({ seedBlock: '11101..11124', seeds: SEEDS, out }, null, 2));
console.log('\nSaved neon/r3_blockA_stall.json');
