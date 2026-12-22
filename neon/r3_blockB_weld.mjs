// Round 3 Block B (Fresh seeds 11201..11224, 24 seeds, 90 s):
// Physical Scrap Weld + Complete Paired Controls:
//   weld (shield + bolted gun + mass/inertia, ZERO stat buffs)
//   shield_only (shield + mass/inertia, no bolted gun)
//   gun_only (bolted gun + mass/inertia, no shield)
//   neither (haul clear & release, neither shield nor gun nor mass)
//   combat_only (same stall-fixed brain, no corpses)
//   gift (same physical weld handed out FREE on mate death without hauling!)
//   today (shipped today:shoal)
import { writeFileSync } from 'node:fs';
import { foes, dist } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld, { attachPhysicalWeld } from './brains/scrap_weld.mjs';
import { runBlock, fmtRow } from './r3_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 11601 + i);
const PLAYERS = ['kite49', 'kite38', 'slash', 'circle', 'rush', 'deny_tow'];

// Free physical weld on mate death (Lead's missing control from Round 2, applied to physical weld!)
function makePhysicalGift() {
  const base = scrapWeld('combat_only');
  const known = new Map();
  let n = 0;
  return {
    name: 'shoal:gift_physical',
    act(w, team) {
      for (const s of w.ships) {
        if (s.side !== 1) continue;
        if (known.get(s.id) && !s.alive) {
          const m = foes(w).filter(f => (f.welds?.length ?? 0) < 3).sort((a, b) => dist(a, s) - dist(b, s))[0];
          if (m && attachPhysicalWeld(w, m, { id: 200 + s.id, cls: s.cls, gunName: s.gun.name, vx: s.vx * 0.4, vy: s.vy * 0.4, yawRate: 0, inertia: s.d.inertia, d: { mass: s.d.mass } }, { enableShield: true, enableGun: true })) {
            n++;
          }
        }
        known.set(s.id, s.alive);
      }
      base.act(w, foes(w));
    },
    stats: () => ({ ...base.stats(), weldsCompleted: n }),
  };
}

const ARMS = [
  ['weld', () => scrapWeld('weld')],
  ['shield_only', () => scrapWeld('shield_only')],
  ['gun_only', () => scrapWeld('gun_only')],
  ['neither', () => scrapWeld('neither')],
  ['combat_only', () => scrapWeld('combat_only')],
  ['gift_free', makePhysicalGift],
  ['today', () => today('shoal')],
];

console.log('=== ROUND 3 BLOCK B: PHYSICAL WELD & CONTROLS (24 fresh seeds 11601..11624, 90 s) ===');
const out = {};
for (const [aname, mk] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runBlock(SEEDS, mk, p, { seconds: 90 });
    out[aname][p] = r;
    console.log('  ' + fmtRow(p, r) + (aname === 'weld' ? `  maxW=${JSON.stringify(r.maxWeldDist)}` : ''));
  }
}
writeFileSync(new URL('./r3_blockB_weld.json', import.meta.url), JSON.stringify({ seedBlock: '11601..11624', seeds: SEEDS, out }, null, 2));
console.log('\nSaved neon/r3_blockB_weld.json');
