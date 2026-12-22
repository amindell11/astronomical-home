// Complementary 1v4 checks for Block I on 628601..628648 (n=48, game+soft, full gun):
//  - flank_best10 against marg_wrong (completes 3-arm 1v4 comparison: as_is vs live vs wrong)
//  - quiet_pass and shove_help against live (marg) to confirm no-harpoon peaceful/helper rows stay intact
import fs from 'node:fs';
import { createWorld, step, foes, dist } from '../../petri/core.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { getR5Player } from '../r5_harness.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { pct, mean } from './stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 628601 + i);
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function run1v4(seeds, liveMode, pilName) {
  let clr = 0, bank = 0, unf = 0, alive = 0, hit = 0, farN = 0, totN = 0;
  const dmgs = [], hms = [], kms = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', { live: liveMode }), h = w.hero;
    const p = pilName === 'flank_best10'
      ? brush(late(ring26(w, { hands: HANDS_B10 })), 5)
      : getR5Player(pilName, b);
    const maxT = pilName === 'flank_best10' ? 90 : 45;
    let e0 = 0, hits = 0;
    while (w.t < maxT && h.alive && foes(w).length) {
      p.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
      }
    }
    const st = b.stats();
    if (h.alive) alive++;
    if (h.taken > 0) hit++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) bank++; else clr++; } else if (h.alive) unf++;
    dmgs.push(h.taken);
    const mins = Math.max(0.1, w.t / 60);
    const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
    hms.push(hits / mins); kms.push(kills / mins);
  }
  const N = seeds.length;
  return { n: N, clrPct: pct(clr, N), bankPct: pct(bank, N), unfPct: pct(unf, N), alivePct: pct(alive, N), hitPct: pct(hit, N), dmg: mean(dmgs), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1), hm: mean(hms), km: mean(kms) };
}

const out = {
  seeds: '628601..628648',
  flank_best10_wrong: run1v4(SEEDS, 'marg_wrong', 'flank_best10'),
  quiet_pass_live: run1v4(SEEDS, 'marg', 'quiet_pass'),
  shove_help_live: run1v4(SEEDS, 'marg', 'shove_help'),
};
for (const [k, v] of Object.entries(out)) if (k !== 'seeds') console.log(k.padEnd(20), JSON.stringify(v));
fs.writeFileSync(new URL('./blockI_v4extra.json', import.meta.url), JSON.stringify(out, null, 2));
