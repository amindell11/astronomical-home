// Round 6 Held-Out Block C:
//   C1 (623001..623048, n=48, 90s): 1v4 Stalemate fix + No-Harpoon players (guns & engines only)
//      vs Round 5 shoal (noHelp) and today:shoal.
//   C2 (623501..623524, n=24, 90s/180s): Endless reinforced fights via petri/more.mjs (3-hull boss preservation!).
//   C3 (623901..623904): Records 1v4 kite49 leaving trajectory frames for neon/r6_leave_strip.png.
import fs from 'node:fs';
import { createWorld, step, foes, dist, dash } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import today from '../../petri/brains/today.mjs';
import ablate from '../../lead/neon5/shoal_ablate.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { getR5Player, flyTo } from '../r5_harness.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean, median } from './stats.mjs';
const HANDS = { best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 }, typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 } };
const brush = (P, every) => every ? { act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } } : P;

const SEEDS48 = Array.from({ length: 48 }, (_, i) => 623001 + i);
const SEEDS24 = Array.from({ length: 24 }, (_, i) => 623501 + i);

function mkPunt(keep, brain) {
  let done = false;
  return {
    act(w, h) {
      const st = brain.stats?.(), P = st?.pile;
      if (!P) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const a = Math.atan2(P.y, P.x), ax = P.x - Math.cos(a) * 145, ay = P.y - Math.sin(a) * 145;
      const c = st.hulls.filter(x => x.alive && !x.armed && !w.tethers.some(r => r.b === x)).sort((p, q) => dist(h, p) - dist(h, q))[0];
      if (done || !c || w.t > 24) return flyTo(w, h, ax, ay, 22);
      if (!keep && dist(c, P) > P.r + 24 && c.lastHeroPushT != null) {
        done = true;
        if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y);
        return flyTo(w, h, ax, ay, 22);
      }
      const dx = c.x - P.x, dy = c.y - P.y, d = Math.hypot(dx, dy) || 1;
      const al = ((c.x - h.x) * dx + (c.y - h.y) * dy) / ((dist(h, c) || 1) * d);
      if (al > 0.85 && dist(h, c) < 11) flyTo(w, h, c.x + dx / d * 4, c.y + dy / d * 4, 18);
      else flyTo(w, h, c.x - dx / d * 4.5, c.y - dy / d * 4.5, 16);
    },
  };
}

function run1v4(seeds, mkBrain, pilotName, dur = 90) {
  let clr = 0, bank = 0, unf = 0, died = 0, hit = 0, farTicks = 0, totTicks = 0, totHits = 0, totKills = 0, totSec = 0;
  const dmgs = [], ts = [], kills = [], sorts = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain();
    const p = pilotName === 'punt_leave' ? mkPunt(false, b)
      : pilotName === 'flank_best10' ? brush(late(ring26(w, { hands: HANDS.best10 })), 5)
        : pilotName === 'kite49_best10' ? brush(late(ring26(w, { R: 49, clear: 44, side: 'front', pull: 0, hands: HANDS.best10 })), 5)
          : getR5Player(pilotName, b);
    let e0 = 0, hits = 0;
    while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
      }
      const F = foes(w);
      if (F.length && w.tick % 10 === 0) {
        totTicks++;
        if (Math.min(...F.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
    }
    const st = b.stats?.() ?? {};
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    dmgs.push(w.hero.taken); ts.push(w.t); kills.push(k); sorts.push(st.sortedDerelicts ?? 0);
    totHits += hits; totKills += k; totSec += w.t;
    if (w.hero.taken > 0) hit++;
    if (!w.hero.alive) died++;
    else if (foes(w).length) unf++;
    else if ((st.bankedShips ?? 0) > 0) bank++;
    else clr++;
  }
  const n = seeds.length, totMin = Math.max(0.05, totSec / 60);
  return {
    n, clr, clrPct: pct(clr, n), bank, bankPct: pct(bank, n), unf, unfPct: pct(unf, n),
    died, diedPct: pct(died, n), alivePct: pct(n - died, n), hit, hitPct: pct(hit, n),
    dmg: mean(dmgs), farPct: pct(farTicks, totTicks || 1), sec: mean(ts), kills: mean(kills),
    hitsPerMin: +(totHits / totMin).toFixed(1), killsPerMin: +(totKills / totMin).toFixed(2), sort: mean(sorts),
  };
}

function runEndless(seeds, mkBrain, pilotName) {
  let b90 = 0, b180 = 0, a90 = 0, a180 = 0, farTicks = 0, totTicks = 0;
  const kpm = [], wpm = [], bpm = [], dpm = [], t3s = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal', { keep: 2, gap: 2, size: 2, ring: 55, rivalEach: 3 });
    const b = mkBrain();
    const p = getR5Player(pilotName, b);
    let hit90 = false, hit180 = false, aliveAt90 = false, t3 = null;
    while (w.t < 180 && w.hero.alive) {
      more();
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      if (w.t >= 90 && !aliveAt90) aliveAt90 = w.hero.alive;
      const F = foes(w);
      if (F.some(s => (s.welds?.length ?? 0) >= 3)) {
        if (t3 === null) t3 = w.t;
        if (w.t <= 90) hit90 = true;
        hit180 = true;
      }
      if (F.length && w.tick % 10 === 0) {
        totTicks++;
        if (Math.min(...F.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
    }
    if (aliveAt90 || (w.t >= 90 && w.hero.alive)) a90++;
    if (w.hero.alive && w.t >= 180) a180++;
    if (hit90) b90++;
    if (hit180) b180++;
    if (t3 !== null) t3s.push(t3);
    const mins = Math.max(0.1, w.t / 60);
    const st = b.stats?.() ?? {};
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    kpm.push(k / mins); wpm.push((st.weldsCompleted ?? 0) / mins);
    bpm.push((st.bankedHulls ?? 0) / mins); dpm.push(w.hero.taken / mins);
  }
  const n = seeds.length;
  return {
    n, alive90: pct(a90, n), alive180: pct(a180, n),
    boss90: pct(b90, n), boss180: pct(b180, n),
    kpm: mean(kpm), wpm: mean(wpm), bpm: mean(bpm), dpm: mean(dpm),
    farPct: pct(farTicks, totTicks || 1), medT3: median(t3s),
  };
}

const part = process.argv[2] ?? 'all';
const parts = new Set(part.split(','));
const hasPart = (p) => part === 'all' || parts.has(p);
const out = { part, c1_1v4: {}, c2_endless: {} };
const arms = [
  ['shoal_r6', () => shoalR6('shoal', {})],
  ['shoal_r5_nohelp', () => ablate('shoal', { noHelp: true })],
  ['today', () => today('shoal')],
];
const pilots = [
  ['kite49', 90], ['kite49_best10', 90], ['kite38', 90], ['flank_behind', 90], ['flank_best10', 90],
  ['orbit14lag', 90], ['circle', 90], ['rush', 90], ['deny_tow', 90],
  ['quiet_pass', 35], ['shove_help', 35], ['quiet_intrude', 35], ['punt_leave', 35],
];
if (part === 'all' || [...parts].some(x => x.startsWith('c1_'))) {
  console.log(`=== Held-Out Block C1 (${part}): 1v4 Stalemate & No-Harpoon Suite (623001..623048, n=48) ===`);
  for (const [armName, mk] of arms) {
    if (!hasPart(`c1_${armName}`)) continue;
    out.c1_1v4[armName] = {};
    for (const [pil, dur] of pilots) {
      if (armName === 'today' && ['shove_help', 'punt_leave'].includes(pil)) continue;
      out.c1_1v4[armName][pil] = run1v4(SEEDS48, mk, pil, dur);
      console.log(armName.padEnd(16), pil.padEnd(14), JSON.stringify(out.c1_1v4[armName][pil]));
    }
  }
}

if (hasPart('c2_endless')) {
  console.log('\n=== Held-Out Block C2: Endless 180s Boss Preservation (623501..623524, n=24) ===');
  for (const [armName, mk] of arms) {
    out.c2_endless[armName] = {};
    for (const pil of ['kite49', 'kite38', 'orbit14lag']) {
      out.c2_endless[armName][pil] = runEndless(SEEDS24, mk, pil);
      console.log(armName.padEnd(16), pil.padEnd(12), JSON.stringify(out.c2_endless[armName][pil]));
    }
  }
}

// Record one clean kite49 leaving episode for 200-px visual strip
let leaveTrace = null;
if (hasPart('c1_shoal_r6')) {
  for (let sd = 623901; sd <= 623912; sd++) {
    const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {});
    const p = getR5Player('kite49', b);
    const frames = [];
    while (w.t < 90 && w.hero.alive && foes(w).length) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      if (w.tick % 5 === 0) {
        const st = b.stats();
        frames.push({
          t: +w.t.toFixed(2),
          hero: [+w.hero.x.toFixed(2), +w.hero.y.toFixed(2), +w.hero.yaw.toFixed(3)],
          foes: foes(w).map(s => [s.id, +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.welds?.length ?? 0]),
          hulls: st.hulls.filter(c => c.alive).map(c => [+c.x.toFixed(2), +c.y.toFixed(2), c.armed ? 1 : 0, c.sorted ? 1 : 0]),
          deps: st.departures.map(d => [+d.t0.toFixed(2), +d.x.toFixed(2), +d.y.toFixed(2), d.nw]),
        });
      }
    }
    const st = b.stats();
    if (w.hero.alive && !foes(w).length && st.bankedShips >= 2 && w.t >= 20 && w.t <= 75) {
      leaveTrace = { seed: sd, tEnd: +w.t.toFixed(1), pile: st.pile, bankedShips: st.bankedShips, bankedHulls: st.bankedHulls, frames };
      break;
    }
  }
}

if (out.c1_1v4.shoal_r6 && out.c1_1v4.shoal_r5_nohelp) {
  console.log('\nkite49 unfinished r6 vs r5 CI:', newcombe(out.c1_1v4.shoal_r6.kite49.unf, 48, out.c1_1v4.shoal_r5_nohelp.kite49.unf, 48));
}
fs.writeFileSync(new URL(`./blockC_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
if (leaveTrace) fs.writeFileSync(new URL('./r6_leave_trace.json', import.meta.url), JSON.stringify(leaveTrace));
console.log(`Saved blockC_${part}.json`, leaveTrace ? `and r6_leave_trace.json (seed ${leaveTrace.seed}, tEnd=${leaveTrace.tEnd}s)` : '');
