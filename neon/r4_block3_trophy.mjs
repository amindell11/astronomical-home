// Round 4 Block 3 (Fresh seeds 33001..33048, 48 seeds, 90 s) + Block 4 Weapon Mirror (34001..34024, 24 seeds):
// Requirement 3 ("Go Somewhere Strange"): `Your Last Hull` (neon/brains/trophy_hull.mjs, Wonder's #2 loss).
// Compares trophy_worn & trophy_race against ALL 4 paired controls (trophy_shield_only, trophy_gun_only,
// trophy_minion, combat_only) across 8 player styles trying to kill it, plus 3 hero weapons (Lasers, TurboLasers, Rippers).
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist } from '../petri/core.mjs';
import { weldWorldPos } from './brains/scrap_weld.mjs';
import trophyHull from './brains/trophy_hull.mjs';
import { getR4Player } from './r4_harness.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 33001 + i);
const PLAYERS = ['kite49', 'kite38', 'circle', 'rush', 'cover', 'orbit14lag', 'deny_tow', 'strip_flank'];
const ARMS = [
  ['trophy_worn',        () => trophyHull('trophy_worn')],
  ['trophy_race',        () => trophyHull('trophy_race')],
  ['trophy_shield_only', () => trophyHull('trophy_shield_only')],
  ['trophy_gun_only',    () => trophyHull('trophy_gun_only')],
  ['trophy_minion',      () => trophyHull('trophy_minion')],
  ['combat_only',        () => trophyHull('combat_only')],
];

function runArm(seeds, mkBrain, playerName, heroGun = 'Lasers') {
  let clr = 0, died = 0, unfin = 0, dmg = 0, tShots = 0, blks = 0, reclaimed = 0, raceWelded = 0, tSum = 0, far = 0, ticks = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, heroGun, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain();
    const p = getR4Player(playerName, b);
    while (w.t < 90 && w.hero.alive && foes(w).length) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (w.tick % 10 === 0) for (const s of foes(w)) { ticks++; if (dist(s, w.hero) > 60) far++; }
    }
    if (!w.hero.alive) died++;
    else if (foes(w).length) unfin++;
    else clr++;
    const st = b.stats();
    dmg += w.hero.taken;
    tShots += st.trophyGunShots;
    blks += st.trophyBlocks;
    if (st.trophyReclaimed) reclaimed++;
    if (st.trophyWeldedInRace) raceWelded++;
    tSum += w.t;
  }
  const N = seeds.length;
  return {
    n: N,
    cleared: +(clr / N).toFixed(3),
    died: +(died / N).toFixed(3),
    unfinished: +(unfin / N).toFixed(3),
    dmg: +(dmg / N).toFixed(1),
    tShots: +(tShots / N).toFixed(1),
    blocks: +(blks / N).toFixed(1),
    reclaimed: +(reclaimed / N).toFixed(3),
    raceWelded: +(raceWelded / N).toFixed(3),
    sec: +(tSum / N).toFixed(1),
    far60: +(far / Math.max(1, ticks)).toFixed(3),
  };
}

console.log('=== ROUND 4 BLOCK 3: YOUR LAST HULL (48 fresh seeds 33001..33048, 90 s, Lasers) ===');
const out = {};
for (const [aname, mk] of ARMS) {
  out[aname] = {};
  console.log(`\n--- ${aname} ---`);
  for (const p of PLAYERS) {
    const r = runArm(SEEDS, mk, p, 'Lasers');
    out[aname][p] = r;
    console.log(`  ${p.padEnd(12)} clr=${(100*r.cleared).toFixed(0).padStart(3)}% died=${(100*r.died).toFixed(0).padStart(3)}% unfin=${(100*r.unfinished).toFixed(0).padStart(3)}% dmg=${r.dmg.toFixed(0).padStart(3)} tSh=${r.tShots.toFixed(1).padStart(4)} blk=${r.blocks.toFixed(1).padStart(4)} rec=${(100*r.reclaimed).toFixed(0).padStart(3)}% t=${r.sec.toFixed(0).padStart(2)}s >60u=${(100*r.far60).toFixed(0).padStart(2)}%`);
  }
}

// Block 4: Weapon-Mirror test (24 fresh seeds 34001..34024) — does YOUR loadout from your last death change the fight?
const SEEDS_W = Array.from({ length: 24 }, (_, i) => 34001 + i);
const WEAPONS = ['Lasers', 'TurboLasers', 'Rippers'];
const weaponMirror = {};
console.log('\n=== ROUND 4 BLOCK 4: WEAPON MIRROR (24 fresh seeds 34001..34024, 90 s) ===');
for (const gun of WEAPONS) {
  weaponMirror[gun] = {};
  console.log(`\n--- heroGun & trophyGun = ${gun} ---`);
  for (const arm of ['trophy_worn', 'trophy_minion']) {
    weaponMirror[gun][arm] = {};
    for (const p of ['kite49', 'circle', 'strip_flank']) {
      const r = runArm(SEEDS_W, () => trophyHull(arm), p, gun);
      weaponMirror[gun][arm][p] = r;
      console.log(`  ${(arm + ' ' + p).padEnd(26)} clr=${(100*r.cleared).toFixed(0).padStart(3)}% died=${(100*r.died).toFixed(0).padStart(3)}% unfin=${(100*r.unfinished).toFixed(0).padStart(3)}% dmg=${r.dmg.toFixed(0).padStart(3)} tSh=${r.tShots.toFixed(1).padStart(4)} blk=${r.blocks.toFixed(1).padStart(4)} >60u=${(100*r.far60).toFixed(0).padStart(2)}%`);
    }
  }
}

// Record crisp visual traces on a Block 3 seed where trophy_worn kills kite49 AND strip_flank beats it!
function recTrophy(arm, playerName, seed) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = trophyHull(arm);
  const p = getR4Player(playerName, b);
  const frames = [];
  while (w.t < 70 && w.hero.alive && foes(w).length) {
    p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (w.tick % 5 === 0) {
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [
          +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0,
          (s.welds ?? []).map(wld => {
            const wp = weldWorldPos(s, wld);
            return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0, wld.isTrophy ? 1 : 0];
          })
        ] : null),
        shots: w.shots.map(q => [+q.x.toFixed(1), +q.y.toFixed(1), q.by.side, q.trophy ? 1 : 0]),
        cousins: st.cousins.map(c => c.alive ? [+c.x.toFixed(2), +c.y.toFixed(2), c.isTrophy ? 1 : 0] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2)]),
      });
    }
  }
  const st = b.stats();
  return {
    arm, playerName, seed, cleared: (w.hero.alive && !foes(w).length) ? 1 : 0, died: !w.hero.alive ? 1 : 0,
    taken: +w.hero.taken.toFixed(1), t: +w.t.toFixed(1), tShots: st.trophyGunShots, blocks: st.trophyBlocks,
    reclaimed: st.trophyReclaimed, rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank), frames,
  };
}

let traceSeed = 33001;
for (const sd of SEEDS) {
  const tk = recTrophy('trophy_worn', 'kite49', sd);
  const ts = recTrophy('trophy_worn', 'strip_flank', sd);
  if (tk.died === 1 && tk.blocks >= 8 && ts.cleared === 1) {
    traceSeed = sd;
    writeFileSync(new URL('./trace_r4_trophy_kite49.json', import.meta.url), JSON.stringify(tk));
    writeFileSync(new URL('./trace_r4_trophy_strip.json', import.meta.url), JSON.stringify(ts));
    break;
  }
}

writeFileSync(new URL('./r4_block3_trophy.json', import.meta.url), JSON.stringify({
  seedBlock: '33001..33048', weaponBlock: '34001..34024', traceSeed, out, weaponMirror,
}, null, 2));
console.log(`\nSaved neon/r4_block3_trophy.json (traceSeed=${traceSeed})`);
