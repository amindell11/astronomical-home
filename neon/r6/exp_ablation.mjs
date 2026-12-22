// Round 6 Held-Out Block A: Deletion & Simplification Ablation Table (seeds 621001..621032, n=32)
// Tests each real deletion from Round 5 shoal.mjs (976 lines) -> lean shoal_r6.mjs -> destructive cuts:
//   "What I deleted | Lines | What broke"
import fs from 'node:fs';
import { createWorld, step, foes, dist, dash, clearLine } from '../../petri/core.mjs';
import shoalR5 from './shoal_r5_orig.mjs';
import ablateR5 from '../../lead/neon5/shoal_ablate.mjs';
import shoalR6 from '../brains/shoal.mjs';
import shoalAbl from './shoal_r6_ablate.mjs';
import { getR5Player, flyTo } from '../r5_harness.mjs';
import { trawlHook, trawlThrow, applyTrawlDrag } from './trawl_util.mjs';
import { pct, mean } from './stats.mjs';

const SEEDS = Array.from({ length: 32 }, (_, i) => 621001 + i);

function runDropTrawl(seeds, mkBrain) {
  let esc = 0, alive = 0; const dmgs = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain(), h = w.hero;
    let state = 'go', hookT = -1;
    while (w.t < 45 && h.alive) {
      const st = b.stats(), P = st.pile ?? { x: 45, y: 0, r: 10.5 }, ang = Math.atan2(P.y, P.x);
      const ax = P.x - Math.cos(ang) * 145, ay = P.y - Math.sin(ang) * 145;
      const tow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (state === 'run') {
        flyTo(w, h, ax, ay, 22);
        if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y);
      } else if (tow) {
        if (dist(tow.b, P) > P.r + 20 || w.t - hookT > 1.8) {
          trawlThrow(w, tow, P);
          state = 'run';
          flyTo(w, h, ax, ay, 22);
          if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y);
        } else flyTo(w, h, ax, ay, 17);
      } else {
        const c = st.hulls.filter(x => x.alive && !x.armed).sort((p, q) => dist(h, p) - dist(h, q))[0];
        if (c) {
          if (dist(h, c) < 18 && clearLine(w, h, c)) { trawlHook(w, h, c); hookT = w.t; }
          flyTo(w, h, c.x, c.y, 16);
        } else flyTo(w, h, ax, ay, 16);
      }
      b.act(w, foes(w));
      applyTrawlDrag(w);
      step(w);
    }
    const F = foes(w), sep = F.length ? Math.min(...F.map(s => dist(s, h))) : 999;
    if (h.alive) alive++;
    if (h.alive && sep > 65) esc++;
    dmgs.push(h.taken);
  }
  return { alivePct: pct(alive, seeds.length), escPct: pct(esc, seeds.length), dmg: mean(dmgs) };
}

function runPilot(seeds, mkBrain, pil, dur) {
  let clr = 0, bank = 0, unf = 0, died = 0, hit = 0; const dmgs = [], sorts = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain(), p = getR5Player(pil, b);
    while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
    }
    const st = b.stats();
    dmgs.push(w.hero.taken); sorts.push(st.sortedDerelicts);
    if (w.hero.taken > 0) hit++;
    if (!w.hero.alive) died++;
    else if (foes(w).length) unf++;
    else if (st.bankedShips > 0) bank++;
    else clr++;
  }
  const n = seeds.length;
  return { clrPct: pct(clr, n), bankPct: pct(bank, n), unfPct: pct(unf, n), alivePct: pct(n - died, n), hitPct: pct(hit, n), dmg: mean(dmgs), sort: mean(sorts) };
}

const r5Lines = fs.readFileSync(new URL('./shoal_r5_orig.mjs', import.meta.url), 'utf8').split('\n').length;
const r6Lines = fs.readFileSync(new URL('../brains/shoal.mjs', import.meta.url), 'utf8').split('\n').length;

const steps = [
  ['R5 baseline (shoal.mjs)', r5Lines, () => shoalR5('shoal')],
  ['Delete helpGoodwill (R5)', r5Lines - 24, () => ablateR5('shoal', { noHelp: true })],
  ['Lean R6 (shoal.mjs)', r6Lines, () => shoalR6('shoal', {})],
  ['Delete theft', r6Lines - 10, () => shoalAbl('shoal', { noTheft: true })],
  ['Delete screen/escort', r6Lines - 6, () => shoalAbl('shoal', { noScreen: true })],
  ['Delete eIdle', r6Lines - 1, () => shoalAbl('shoal', { noIdlePile: true })],
  ['Delete dropTimer', r6Lines - 4, () => shoalAbl('shoal', { noDropTimer: true })],
  ['Delete dual planner', r6Lines - 16, () => shoalAbl('shoal', { noDualPlan: true })],
  ['Delete banking (noBank)', r6Lines - 24, () => shoalAbl('shoal', { allowBank: false })],
];

const sIdx = +(process.argv[2] ?? 0);
const eIdx = +(process.argv[3] ?? steps.length);
const tag = process.argv[4] ?? 'all';
const results = [];
console.log(`=== Held-Out Block A (${tag}, ${sIdx}..${eIdx}): Deletion Ablation Table (621001..621032, n=32) ===`);
for (const [label, lines, mk] of steps.slice(sIdx, eIdx)) {
  const row = {
    label, lines,
    kite49: runPilot(SEEDS, mk, 'kite49', 90),
    flank: runPilot(SEEDS, mk, 'flank_behind', 90),
    quiet: runPilot(SEEDS, mk, 'quiet_pass', 35),
    shove: runPilot(SEEDS, mk, 'shove_help', 35),
    steal: runPilot(SEEDS, mk, 'steal_wreck', 35),
    trawlDrop: runDropTrawl(SEEDS, mk),
  };
  results.push(row);
  console.log(label.padEnd(25), `L=${String(lines).padStart(3)}`,
    `| k49 clr=${row.kite49.clrPct}% bank=${row.kite49.bankPct}% unf=${row.kite49.unfPct}%`,
    `| flk=${row.flank.clrPct}%`,
    `| qp hit=${row.quiet.hitPct}% sort=${row.quiet.sort}`,
    `| shv=${row.shove.alivePct}%`,
    `| stl dmg=${row.steal.dmg} alive=${row.steal.alivePct}%`,
    `| trwEsc=${row.trawlDrop.escPct}% dmg=${row.trawlDrop.dmg}`);
}

fs.writeFileSync(new URL(`./blockA_${tag}.json`, import.meta.url), JSON.stringify({ seeds: '621001..621032', tag, results }, null, 2));
console.log(`Saved blockA_${tag}.json`);
