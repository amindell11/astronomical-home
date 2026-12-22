// Quick pre-check of frozen neon/brains/shoal.mjs in Lead's proposed 6-pilot shared-job scene (49851..49866, n=16)
// Job: spend 2.5 s within 14 u of the patch center (stats().pile) and escape past 50 u alive (or clear squad alive).
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes, dist, tether, dash, headingOf, aimYaw, wrap } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import shoal from './brains/shoal.mjs';
import { flyTo } from './r5_harness.mjs';
import { getR4Player } from './r4_harness.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 49851 + i);

function trawlHook(w, h, c) {
  const d0 = dist(h, c);
  return tether(w, h, c, { len: d0, min: Math.min(9, d0), reel: 3.5, stiffness: 5000, damping: 1800, maxForce: 14000, snap: 10, seconds: 6.5 });
}
function trawlThrow(w, tow, tx, ty) {
  const c = tow.b, dx = tx - c.x, dy = ty - c.y, L = Math.hypot(dx, dy) || 1;
  let dvx = (dx / L) * 30 - c.vx, dvy = (dy / L) * 30 - c.vy;
  const dv = Math.hypot(dvx, dvy), cap = 24000 / c.d.mass;
  if (dv > cap && dv > 1e-6) { dvx *= cap / dv; dvy *= cap / dv; }
  c.vx += dvx; c.vy += dvy;
  w.tethers = w.tethers.filter(r => r !== tow);
}

function runPilot(mkBrain, pilotName) {
  let won = 0, alive = 0, jobDone = 0, cleared = 0, dmgSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain();
    const combat = (pilotName === 'kite49' || pilotName === 'flank_behind') ? getR4Player(pilotName, b) : null;
    let initPile = null, jobT = 0, doneJob = false, threw = false, lastHookT = -10, waitUntil = 0;
    let evIdx = 0, foeDmg = 0;

    while (w.t < 60 && w.hero.alive) {
      const team = foes(w);
      if (!team.length) { cleared++; won++; break; }
      const h = w.hero;
      const st = b.stats?.() ?? {};
      if (!initPile) {
        if (st.pile) initPile = { x: st.pile.x, y: st.pile.y, r: st.pile.r };
        else {
          const mx = team.reduce((a, s) => a + s.x, 0) / team.length;
          const my = team.reduce((a, s) => a + s.y, 0) / team.length;
          initPile = { x: mx, y: my, r: 10.5 };
        }
      }
      const P = initPile;
      const angP = Math.atan2(P.y, P.x);
      const px = -Math.sin(angP), py = Math.cos(angP);
      const outX = P.x - Math.cos(angP) * 90, outY = P.y - Math.sin(angP) * 90;

      if (dist(h, P) <= 14) jobT += 1 / 60;
      if (jobT >= 2.5) doneJob = true;
      if (doneJob && dist(h, P) >= 50) { jobDone++; won++; break; }

      if (combat) {
        combat.act(w, h);
      } else if (pilotName === 'burn_through') {
        if (!doneJob) flyTo(w, h, P.x, P.y, 20);
        else { flyTo(w, h, outX, outY, 22); if (h.dash <= 0) dash(w, h, outX - h.x, outY - h.y); }
      } else if (pilotName === 'coast' || pilotName === 'waste_shot') {
        const watched = team.some(s => Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) < 0.55 && dist(s, h) < 42);
        if (!doneJob) {
          if (watched) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; }
          else flyTo(w, h, P.x, P.y, 13);
        } else {
          flyTo(w, h, outX, outY, 18);
        }
        if (pilotName === 'waste_shot' && w.tick % 90 === 20) {
          // Fire away from the Shoal into empty space (Veil decoy analogue)
          h.cmd.yaw = aimYaw(h, headingOf(px, py));
          h.cmd.fire = true;
        }
      } else if (pilotName === 'trawl_divert') {
        const myTow = w.tethers.find(r => r.a === h);
        if (!threw) {
          if (myTow) {
            if (w.t - lastHookT >= 0.25) {
              // Throw the wreck 30 u/s OFF-AXIS (75 u sideways away from the pile) so Shoal chase it out of the pile!
              trawlThrow(w, myTow, P.x + px * 80 - Math.cos(angP) * 15, P.y + py * 80 - Math.sin(angP) * 15);
              threw = true;
              waitUntil = w.t + 3.0;
            } else {
              flyTo(w, h, P.x - Math.cos(angP) * 35, P.y - Math.sin(angP) * 35, 14);
            }
          } else {
            const c = (st.hulls ?? []).filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
            if (c) {
              if (dist(h, c) < 16) { trawlHook(w, h, c); lastHookT = w.t; }
              flyTo(w, h, c.x, c.y, 16);
            } else {
              threw = true; // today control has no hulls
            }
          }
        } else if (w.t < waitUntil) {
          // Wait briefly outside while Shoal chase the thrown wreck off-axis
          flyTo(w, h, P.x - px * 28 - Math.cos(angP) * 26, P.y - py * 28 - Math.sin(angP) * 26, 14);
        } else if (!doneJob) {
          flyTo(w, h, P.x, P.y, 19);
        } else {
          flyTo(w, h, outX, outY, 22);
          if (h.dash <= 0) dash(w, h, outX - h.x, outY - h.y);
        }
      }

      b.act(w, team);
      step(w);
      for (; evIdx < w.events.length; evIdx++) {
        const ev = w.events[evIdx];
        if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeDmg += ev.dmg;
      }
    }
    if (w.hero.alive) alive++;
    dmgSum += foeDmg;
  }
  const n = SEEDS.length;
  return {
    n,
    wonPct: +(100 * won / n).toFixed(1),
    jobPct: +(100 * jobDone / n).toFixed(1),
    clearPct: +(100 * cleared / n).toFixed(1),
    alivePct: +(100 * alive / n).toFixed(1),
    meanDmg: +(dmgSum / n).toFixed(1),
  };
}

const PILOTS = ['burn_through', 'coast', 'waste_shot', 'trawl_divert', 'kite49', 'flank_behind'];
const out = { block: 'R5-shared_scene_probe', seeds: [SEEDS[0], SEEDS[SEEDS.length - 1]], n: SEEDS.length, results: {} };
for (const [arm, mk] of [['shoal', () => shoal('shoal')], ['today', () => today('shoal')]]) {
  out.results[arm] = {};
  for (const pl of PILOTS) {
    const r = runPilot(mk, pl);
    out.results[arm][pl] = r;
    console.log(`${arm.padEnd(6)} | ${pl.padEnd(13)} | won=${String(r.wonPct).padStart(5)}% (job=${String(r.jobPct).padStart(5)}% clr=${String(r.clearPct).padStart(5)}%) | alive=${String(r.alivePct).padStart(5)}% dmg=${r.meanDmg}`);
  }
}
writeFileSync('neon/r5_shared_scene_probe.json', JSON.stringify(out, null, 2));
console.log('Saved neon/r5_shared_scene_probe.json');
