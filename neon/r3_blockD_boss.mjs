// Round 3 Block D (Fresh seeds 11401..11424, 24 seeds, 90 s):
// What does a ship carrying THREE physically welded dead friends look like, and is it a boss nobody designed?
// Compares a 1-vs-1 ValisRival carrying 3 physically welded ValisMinions (prow + port + starboard, 860 t,
// 4 Rippers, 200-deg physical shield, slow turning, ZERO stat buffs) against:
//   - 3-weld shield_only (no bolted guns)
//   - 3-weld gun_only (no shield)
//   - unwelded 1v1 ValisRival (neither)
// Plus checks organic 3-weld emergence in a 1v5 Shoal fight (1 rival + 4 minions) against kite49!
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes } from '../petri/core.mjs';
import scrapWeld, { attachPhysicalWeld, weldWorldPos } from './brains/scrap_weld.mjs';
import { runBlock, fmtRow, getR3Player } from './r3_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 11801 + i);
const PLAYERS = ['kite49', 'kite38', 'circle', 'rush', 'slash', 'flank_behind'];

function weldThreeMinions(w, opts) {
  const rival = foes(w)[0];
  if (!rival) return;
  for (let i = 0; i < 3; i++) {
    attachPhysicalWeld(w, rival, {
      id: 300 + i, cls: 'ValisMinion', gunName: 'LightRippers', vx: rival.vx, vy: rival.vy, yawRate: rival.yawRate, inertia: 100, d: { mass: 215 }
    }, opts);
  }
}

const ARMS = [
  ['boss_3weld_full',   () => scrapWeld('weld'),        w => weldThreeMinions(w, { enableShield: true, enableGun: true })],
  ['boss_3weld_shield', () => scrapWeld('shield_only'), w => weldThreeMinions(w, { enableShield: true, enableGun: false })],
  ['boss_3weld_gun',    () => scrapWeld('gun_only'),    w => weldThreeMinions(w, { enableShield: false, enableGun: true })],
  ['boss_unwelded_1v1', () => scrapWeld('combat_only'), null],
];

console.log('=== ROUND 3 BLOCK D: 3-WELD ACCIDENTAL BOSS DUEL (24 fresh seeds 11801..11824, 90 s) ===');
const out = {};
for (const [aname, mk, setup] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runBlock(SEEDS, mk, p, { seconds: 90, team: { faction: 'shoal', minions: 0, rivals: 1 }, setupWorld: setup });
    out[aname][p] = r;
    console.log('  ' + fmtRow(p, r));
  }
}

// Organic 3-weld emergence test in 1v5 Shoal fight (1 rival + 4 minions) vs kite49 on Block D seeds
console.log('\n--- Organic 3-weld emergence in 1v5 (1 rival + 4 minions) vs kite49 ---');
const org1v5 = runBlock(SEEDS, () => scrapWeld('weld'), 'kite49', { seconds: 90, team: { faction: 'shoal', minions: 4, rivals: 1 } });
console.log('  ' + fmtRow('1v5 vs kite49', org1v5) + '  maxW(0,1,2,3)=' + JSON.stringify(org1v5.maxWeldDist));

// Record crisp 3-weld boss duel traces (kite49 vs rush vs flank_behind on seed 11403) + organic 3-weld growth trace!
function recBoss(playerName, seed) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 0, rivals: 1 } });
  const b = scrapWeld('weld');
  weldThreeMinions(w, { enableShield: true, enableGun: true });
  const p = getR3Player(playerName, b);
  const frames = [];
  while (w.t < 50 && w.hero.alive && foes(w).length) {
    p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (w.tick % 4 === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [
          +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0,
          (s.welds ?? []).map(wld => {
            const wp = weldWorldPos(s, wld);
            return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0, 1, 1];
          })
        ] : null),
        shots: w.shots.map(q => [+q.x.toFixed(1), +q.y.toFixed(1), q.by.side]),
        cousins: [], tethers: [],
      });
    }
  }
  const st = b.stats();
  return {
    playerName, seed, cleared: (w.hero.alive && !foes(w).length) ? 1 : 0, died: !w.hero.alive ? 1 : 0,
    taken: +w.hero.taken.toFixed(1), t: +w.t.toFixed(1), blocks: st.shieldBlocks,
    rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank), frames,
  };
}

// Find a Block D seed where boss kills rush or blocks kite49 cleanly AND flank_behind beats it!
let bossSeed = 11801;
for (const sd of SEEDS) {
  const tk = recBoss('kite49', sd);
  const tf = recBoss('flank_behind', sd);
  if (tk.blocks >= 12 && tf.cleared === 1) {
    bossSeed = sd;
    writeFileSync(new URL('./trace_r3_boss_kite49.json', import.meta.url), JSON.stringify(tk));
    writeFileSync(new URL('./trace_r3_boss_flank.json', import.meta.url), JSON.stringify(tf));
    writeFileSync(new URL('./trace_r3_boss_circle.json', import.meta.url), JSON.stringify(recBoss('circle', sd)));
    break;
  }
}

writeFileSync(new URL('./r3_blockD_boss.json', import.meta.url), JSON.stringify({ seedBlock: '11801..11824', seeds: SEEDS, bossSeed, out, org1v5 }, null, 2));
console.log(`\nSaved neon/r3_blockD_boss.json and boss traces (bossSeed=${bossSeed})`);
