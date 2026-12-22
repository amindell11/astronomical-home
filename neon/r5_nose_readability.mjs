// Round 5 bonus readability check (fresh seeds 49501..49524, 24 seeds — runs AFTER frozen validation)
// Directly answers Lead's BOARD.md nose-readability yardstick: on slow approach, just before first shot,
// how closely do Shoal noses point toward the approaching player vs a 120-deg decoy around the pile?
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist, headingOf, wrap } from '../petri/core.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 24 }, (_, i) => 49501 + i);
const RAD2DEG = 180 / Math.PI;

function meanNoseErrDeg(team, target) {
  let sum = 0;
  for (const s of team) {
    const want = headingOf(target.x - s.x, target.y - s.y);
    sum += Math.abs(wrap(want - s.yaw)) * RAD2DEG;
  }
  return team.length ? sum / team.length : 90;
}

function circularMeanYaw(team) {
  let sx = 0, sy = 0;
  for (const s of team) { sx += -Math.sin(s.yaw); sy += Math.cos(s.yaw); }
  return headingOf(sx, sy);
}

const rows = [];
let traceWarn = null;
for (const seed of SEEDS) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = shoal('shoal');
  const p = getR5Player('slow_approach', b);
  let evIdx = 0, foeShotDmg = 0;
  let snapAt30 = null, snapPreShot = null, firstHitT = null;
  const hist = [];
  const rec = seed === 49502 ? [] : null;

  while (w.t < 35 && w.hero.alive) {
    p.act(w, w.hero);
    b.act(w, foes(w));
    step(w);
    for (; evIdx < w.events.length; evIdx++) {
      const ev = w.events[evIdx];
      if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
    }
    const st = b.stats();
    const P = st.pile;
    const team = foes(w);
    if (P && team.length && w.tick % 5 === 0) {
      const dP = dist(w.hero, P);
      const angH = Math.atan2(w.hero.y - P.y, w.hero.x - P.x);
      const decoy = { x: P.x + Math.cos(angH + (2 * Math.PI / 3)) * dP, y: P.y + Math.sin(angH + (2 * Math.PI / 3)) * dP };
      const meanYaw = circularMeanYaw(team);
      const cx = team.reduce((a, s) => a + s.x, 0) / team.length;
      const cy = team.reduce((a, s) => a + s.y, 0) / team.length;
      const groupErrReal = Math.abs(wrap(headingOf(w.hero.x - cx, w.hero.y - cy) - meanYaw)) * RAD2DEG;
      const groupErrDecoy = Math.abs(wrap(headingOf(decoy.x - cx, decoy.y - cy) - meanYaw)) * RAD2DEG;
      const recRow = {
        t: +w.t.toFixed(2),
        dPile: +dP.toFixed(1),
        meanErrReal: +meanNoseErrDeg(team, w.hero).toFixed(1),
        meanErrDecoy: +meanNoseErrDeg(team, decoy).toFixed(1),
        groupErrReal: +groupErrReal.toFixed(1),
        groupErrDecoy: +groupErrDecoy.toFixed(1),
        host: st.hostility,
      };
      hist.push(recRow);
      if (!snapAt30 && dP <= 30.5) snapAt30 = recRow;
      if (rec) {
        rec.push({
          t: +w.t.toFixed(2), dPile: +dP.toFixed(1), host: st.hostility,
          hero: { x: +w.hero.x.toFixed(1), y: +w.hero.y.toFixed(1), yaw: +w.hero.yaw.toFixed(2), alive: true },
          ships: team.map(s => ({ id: s.id, x: +s.x.toFixed(1), y: +s.y.toFixed(1), yaw: +s.yaw.toFixed(2), nw: 0 })),
          hulls: st.hulls.filter(c => c.alive).map(c => ({ id: c.id, x: +c.x.toFixed(1), y: +c.y.toFixed(1), sorted: c.sorted, armed: c.armed })),
          tethers: w.tethers.map(r => ({ ax: +r.a.x.toFixed(1), ay: +r.a.y.toFixed(1), bx: +r.b.x.toFixed(1), by: +r.b.y.toFixed(1), side: r.a.side })),
          shots: [], pile: P,
        });
      }
    }
    if (foeShotDmg > 1) {
      firstHitT = +w.t.toFixed(2);
      snapPreShot = hist.length >= 3 ? hist[hist.length - 3] : hist[hist.length - 1];
      break;
    }
  }
  if (rec) traceWarn = { seed, firstHitT, pile: b.stats().pile, frames: rec };
  rows.push({ seed, firstHitT, snapAt30, snapPreShot });
}

const avg = (arr) => arr.length ? +(arr.reduce((a, v) => a + v, 0) / arr.length).toFixed(1) : null;
const pre = rows.map(r => r.snapPreShot).filter(Boolean);
const at30 = rows.map(r => r.snapAt30).filter(Boolean);
const summary = {
  seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]],
  n: rows.length,
  at30u: {
    meanNoseErrRealDeg: avg(at30.map(x => x.meanErrReal)),
    meanNoseErrDecoyDeg: avg(at30.map(x => x.meanErrDecoy)),
    groupHeadingErrRealDeg: avg(at30.map(x => x.groupErrReal)),
    groupHeadingErrDecoyDeg: avg(at30.map(x => x.groupErrDecoy)),
  },
  preShot_0p3s: {
    meanDPile: avg(pre.map(x => x.dPile)),
    meanNoseErrRealDeg: avg(pre.map(x => x.meanErrReal)),
    meanNoseErrDecoyDeg: avg(pre.map(x => x.meanErrDecoy)),
    groupHeadingErrRealDeg: avg(pre.map(x => x.groupErrReal)),
    groupHeadingErrDecoyDeg: avg(pre.map(x => x.groupErrDecoy)),
  },
  medFirstHitS: avg(rows.map(r => r.firstHitT).filter(Boolean)),
};
console.log(JSON.stringify(summary, null, 2));
writeFileSync('neon/r5_nose_readability.json', JSON.stringify({ summary, rows }, null, 2));
if (traceWarn) writeFileSync('neon/trace_r5_nose_warn.json', JSON.stringify(traceWarn));
