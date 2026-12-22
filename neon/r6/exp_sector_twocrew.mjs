// Round 6 Held-Out Block E: One-Hull Two-Crew Scene on Astra's exact astra/r5/sector.mjs!
//   E1 (625001..625048, n=48): Nobody there (quiet + live gunfire) vs Shoal-only, Bastion-only, noS controls.
//   E2 (625101..625132, n=32): Player Harpoons.cs Trawl throw between the two crews vs single-crew controls.
//   E3 (625201..625212, n=12): Track-only blind judging panels (saved to twocrew_panels.json + twocrew_key.json).
import fs from 'node:fs';
import { dist, rng, DT } from '../../petri/core.mjs';
import { run, press } from '../../astra/r5/sector.mjs';
import { flyTo } from '../r5_harness.mjs';
import { newcombe, pct, mean } from './stats.mjs';

const N = +(process.argv[2] ?? 48);
const s0 = +(process.argv[3] ?? 625001);
const SEEDS = Array.from({ length: N }, (_, i) => s0 + i);

function summarize(rows) {
  const n = rows.length;
  const cnt = fn => rows.filter(fn).length;
  return {
    n,
    endPile: cnt(r => r.end === 'pile'),
    endShade: cnt(r => r.end === 'shade'),
    endLost: cnt(r => r.end === 'lost'),
    endNone: cnt(r => r.end === 'none'),
    firstPile: cnt(r => r.first === 'pile'),
    firstShade: cnt(r => r.first === 'shade'),
    pilePct: pct(cnt(r => r.end === 'pile'), n),
    shadePct: pct(cnt(r => r.end === 'shade'), n),
    lostPct: pct(cnt(r => r.end === 'lost'), n),
    meanSwaps: mean(rows.map(r => r.swaps)),
    meanPullS: mean(rows.map(r => r.pull)),
    meanPushS: mean(rows.map(r => r.push)),
    meanOverlapS: mean(rows.map(r => r.overlap)),
    meanPileT: mean(rows.map(r => r.sT)),
    meanShadeT: mean(rows.map(r => r.bT)),
    meanBDead: mean(rows.map(r => r.bDead)),
    meanSDead: mean(rows.map(r => r.sDead)),
    meanBShots: mean(rows.map(r => r.bShots)),
    meanSShots: mean(rows.map(r => r.sShots)),
    meanEndX: mean(rows.map(r => r.x)),
    heroAlivePct: pct(cnt(r => !r.died), n),
    meanHurt: mean(rows.map(r => r.hurt)),
  };
}

const out = { seeds_empty: `${s0}..${s0 + N - 1}`, empty: {}, trawl: {} };

console.log(`=== E1: Nobody There on astra/r5/sector.mjs (n=${N}, seeds ${s0}..${s0 + N - 1}) ===`);
for (const [name, opts] of [
  ['both_quiet', { mode: 'both', quiet: true, seconds: 60 }],
  ['both_live', { mode: 'both', quiet: false, seconds: 60 }],
  ['ctrl_shoal_only', { mode: 'shoal', quiet: true, seconds: 60 }],
  ['ctrl_bastion_only', { mode: 'bastion', quiet: true, seconds: 60 }],
  ['ctrl_shoal_noWant', { mode: 'noS', quiet: true, seconds: 60 }],
]) {
  const rows = SEEDS.map(sd => run(sd, opts));
  out.empty[name] = summarize(rows);
  console.log(name.padEnd(18), JSON.stringify(out.empty[name]));
}

console.log('both_quiet endPile vs ctrl_shoal_noWant CI:', newcombe(out.empty.both_quiet.endPile, N, out.empty.ctrl_shoal_noWant.endPile, N));
console.log('both_live  endPile vs endShade          CI:', newcombe(out.empty.both_live.endPile, N, out.empty.both_live.endShade, N));

// E2: Player throws w.prize with exact Harpoons.cs Trawl (press) toward Bastion shade vs Shoal pile vs no-throw
const tN = Math.min(32, N);
const tSeeds = Array.from({ length: tN }, (_, i) => s0 + 100 + i);
out.seeds_trawl = `${tSeeds[0]}..${tSeeds[tSeeds.length - 1]}`;
console.log(`\n=== E2: Player Trawl Throw Between Two Crews (n=${tN}, seeds ${out.seeds_trawl}) ===`);

function mkTrawlAction(dir) {
  let stage = 0, hookT = -1;
  return (w, h) => {
    const p = w.prize;
    if (dir === 'none' || stage === 2 || !p.alive) {
      flyTo(w, h, 0, -45, 16);
      return;
    }
    if (w.trawl.cable) {
      if (stage === 0) { stage = 1; hookT = w.t; }
      if (w.t - hookT >= 0.35) {
        const tgt = dir === 'to_bastion' ? { x: -15, y: 0 } : { x: 22, y: 0 };
        press(w, tgt);
        stage = 2;
      } else flyTo(w, h, 0, -24, 10);
    } else if (!w.trawl.flight && stage === 0) {
      if (dist(h, p) < 26) press(w, { x: p.x, y: p.y });
      flyTo(w, h, p.x, p.y - 12, 18);
    } else {
      flyTo(w, h, 0, -45, 16);
    }
  };
}

for (const [name, opts, dir] of [
  ['both_no_throw', { mode: 'both', player: true, quiet: false, seconds: 45 }, 'none'],
  ['both_throw_bast', { mode: 'both', player: true, quiet: false, seconds: 45 }, 'to_bastion'],
  ['both_throw_shoal', { mode: 'both', player: true, quiet: false, seconds: 45 }, 'to_shoal'],
  ['bast_throw_bast', { mode: 'bastion', player: true, quiet: false, seconds: 45 }, 'to_bastion'],
  ['shoal_throw_bast', { mode: 'shoal', player: true, quiet: false, seconds: 45 }, 'to_bastion'],
]) {
  const rows = tSeeds.map(sd => run(sd, opts, 0, mkTrawlAction(dir)));
  out.trawl[name] = summarize(rows);
  console.log(name.padEnd(18), JSON.stringify(out.trawl[name]));
}

// E3: 12-panel unlabelled track-only sheet from Astra's exact capture(A)
const pSeeds = Array.from({ length: 12 }, (_, i) => s0 + 200 + i);
const specs = [
  ...Array(6).fill({ kind: 'both', mode: 'both' }),
  ...Array(3).fill({ kind: 'bastion', mode: 'bastion' }),
  ...Array(3).fill({ kind: 'shoal', mode: 'shoal' }),
];
const rShuf = rng(625999);
for (let i = specs.length - 1; i > 0; i--) { const j = Math.floor(rShuf() * (i + 1)); [specs[i], specs[j]] = [specs[j], specs[i]]; }
const panels = [], key = [];
specs.forEach((sp, idx) => {
  const flip = rShuf() < 0.5;
  const ep = run(pSeeds[idx], { mode: sp.mode, quiet: true, seconds: 35 }, 5);
  const frames = ep.frames.map(f => {
    const prizeS = f.s.find(q => q[1] === 2);
    return {
      t: +f.t.toFixed(2),
      prize: prizeS ? [+prizeS[2].toFixed(2), +prizeS[3].toFixed(2)] : [0, 0],
      bastion: f.s.filter(q => q[1] === 1).map(q => [+q[2].toFixed(2), +q[3].toFixed(2), +q[4].toFixed(3)]),
      shoal: f.s.filter(q => q[1] === 3).map(q => [+q[2].toFixed(2), +q[3].toFixed(2), +q[4].toFixed(3)]),
      tethers: f.rope.map(([aid]) => {
        const sh = f.s.find(q => q[0] === aid);
        return sh ? [sh[1], +sh[2].toFixed(2), +sh[3].toFixed(2)] : null;
      }).filter(Boolean),
    };
  });
  panels.push({ panel: idx + 1, flip, sunRock: ep.rock, pile: ep.pile, frames });
  key.push({
    panel: idx + 1, seed: pSeeds[idx], kind: sp.kind, end: ep.row.end, first: ep.row.first,
    bastionSide: sp.mode !== 'shoal' ? (flip ? 'east' : 'west') : null,
    shoalSide: sp.mode !== 'bastion' ? (flip ? 'west' : 'east') : null,
  });
});

fs.writeFileSync(new URL('./blockE_sector.json', import.meta.url), JSON.stringify(out, null, 2));
fs.writeFileSync(new URL('./twocrew_panels.json', import.meta.url), JSON.stringify(panels));
fs.writeFileSync(new URL('./twocrew_key.json', import.meta.url), JSON.stringify(key, null, 2));
console.log('\nSaved blockE_sector.json, twocrew_panels.json, twocrew_key.json');
