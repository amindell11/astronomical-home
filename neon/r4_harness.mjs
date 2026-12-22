// Round 4 shared player policies and benchmark helpers:
//   - Reuses r3_harness players (kite49, kite38, circle, rush, slash, cover, deny_tow, flank_behind)
//   - Adds Lead's ignorant close orbiter (`orbit14lag`, 0.24 s delay, knows nothing about shields)
//   - Adds `human_pace` (slower firing cadence ~4 kills/min calibrated to real-game run logs)
//   - Adds `cut_dock` (intercepts laden ships between the Shoal and their visible drop-off ring)
//   - Adds `strip_then_flank` (tries to kill `Your Last Hull`: strips fragile minions behind cover first, then flanks trophy carrier's bare tail)
import {
  createWorld, step, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine, nose, dash, clamp
} from '../petri/core.mjs';
import { getR3Player } from './r3_harness.mjs';

// Lead's ignorant close orbiter from lead/neon3_check.mjs (knows nothing about shields; 12-tick = 0.24 s delay)
export function makeOrbitLag(R = 14, V = 24, lag = 12) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, T = null;
  const queue = [];
  return {
    name: `orbit${R}lag`,
    act(w, h) {
      const F = foes(w);
      if (w.tick % 20 === 0 || !T?.alive) T = F.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
      if (!T) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const rx = q.x - T.x - T.vx * t, ry = q.y - T.y - T.vy * t, r = Math.hypot(rx, ry) || 1;
          const vt = ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r;
          return 2 * ((r - R) / 8) ** 2 + 2 * ((vt - V) / V) ** 2 + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      queue.push(out);
      const o = queue.length > lag ? queue.shift() : { thrust: 0, strafe: 0 };
      h.cmd.thrust = o.thrust; h.cmd.strafe = o.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 84) && dist(h, T) < g.range * 0.92 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Human-paced player (~4 kills/min instead of bots' ~18 kills/min): realistic 0.24 s steering lag,
// wider orbit (26 u), and intermittent firing bursts (1.0 s on / 2.2 s off) matching real run-log kill cadence.
export function makeHumanPace() {
  const base = makeOrbitLag(26, 18, 12);
  return {
    name: 'human_pace',
    act(w, h) {
      base.act(w, h);
      // Intermittent burst cadence + slight aim settle -> real-game ~4–6 kills/min pace
      const cycle = w.t % 3.2;
      if (cycle > 1.0) h.cmd.fire = false;
    }
  };
}

// Intercepts haulers & laden ships trying to reach the visible Shoal drop-off ring
export function makeCutDock(getDock) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: 'cut_dock',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const dock = getDock?.() ?? null;
      const towShip = w.tethers.find(r => r.b.rank === 'salvage' && r.a.alive)?.a ?? null;
      // Priority: laden ship heading for dock > active hauler > nearest ship to dock
      const laden = alive.filter(s => (s.welds?.length ?? 0) > 0);
      if (laden.length && dock) {
        target = laden.reduce((b, f) => (!b || dist(f, dock) < dist(b, dock)) ? f : b, null);
      } else if (towShip) {
        target = towShip;
      } else if (w.tick % 15 === 0 || !target?.alive) {
        target = dock
          ? alive.reduce((b, f) => (!b || dist(f, dock) < dist(b, dock)) ? f : b, null)
          : alive.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null);
      }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const dT = dist(h, T) || 1;
      const welded = (T.welds?.length ?? 0) > 0;
      const tn = nose(T);
      const frontDot = ((h.x - T.x) * tn.x + (h.y - T.y) * tn.y) / dT;
      if (welded && dT < 28 && frontDot > 0.2) {
        const rightDot = ((h.x - T.x) * tn.y - (h.y - T.y) * tn.x) / dT;
        const side = rightDot >= 0 ? 1 : -1;
        dash(w, h, tn.y * side * 0.85 - tn.x * 0.55, -tn.x * side * 0.85 - tn.y * 0.55);
      }
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let J = 0;
          if (welded) {
            // Stand behind the welded ship's tail (between it and the dock if it faces us, or chasing its bare engine if it sprints home!)
            const bx = ex - tn.x * 14, by = ey - tn.y * 14;
            J += 2.2 * (Math.hypot(q.x - bx, q.y - by) / 9) ** 2;
          } else if (dock) {
            // Sit slightly on the dock-side of the target to cut off escape lanes
            const dx = dock.x - ex, dy = dock.y - ey, dL = Math.hypot(dx, dy) || 1;
            const ix = ex + (dx / dL) * 16, iy = ey + (dy / dL) * 16;
            J += 1.8 * (Math.hypot(q.x - ix, q.y - iy) / 10) ** 2;
          } else {
            J += 1.8 * ((Math.hypot(q.x - ex, q.y - ey) - 18) / 8) ** 2;
          }
          return J + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      const losRate = ((T.x - h.x) * (T.vy - h.vy) - (T.y - h.y) * (T.vx - h.vx)) / Math.max(1, dT * dT);
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head, losRate);
      const cool = g.kind !== 'heat' || g.heatNow < 84;
      const clearOfShield = !welded || frontDot < 0.45;
      h.cmd.fire = cool && clearOfShield && dT < g.range * 0.92 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Counter-player trying to kill `Your Last Hull` (trophy_worn):
//   Phase 1: Strip the fragile unwelded minions first while breaking sightlines to the slow trophy carrier behind rocks.
//   Phase 2: Once the trophy carrier is isolated, dash past its shoulder and hug its bare tail!
export function makeStripThenFlank() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null, orbitSide = 1;
  return {
    name: 'strip_flank',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const unwelded = alive.filter(s => !(s.welds?.length));
      const weldedList = alive.filter(s => (s.welds?.length ?? 0) > 0);
      if (w.tick % 12 === 0 || !target?.alive || (unwelded.length > 0 && (target.welds?.length ?? 0) > 0)) {
        target = unwelded.length
          ? unwelded.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null)
          : alive.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null);
      }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const dT = dist(h, T) || 1;
      const welded = (T.welds?.length ?? 0) > 0;
      const tn = nose(T);
      const rx = (h.x - T.x) / dT, ry = (h.y - T.y) / dT;
      const frontDot = rx * tn.x + ry * tn.y;
      const rightDot = rx * tn.y - ry * tn.x;
      if (Math.abs(rightDot) > 0.35 && frontDot > 0.15) orbitSide = rightDot >= 0 ? 1 : -1;

      if (welded && dT < 32 && frontDot > 0.1) {
        const sx = tn.y * orbitSide, sy = -tn.x * orbitSide;
        dash(w, h, sx * 0.85 - tn.x * 0.55, sy * 0.85 - tn.y * 0.55);
      }

      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 42);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let J = 0;
          if (welded) {
            const qx = q.x - ex, qy = q.y - ey, qL = Math.hypot(qx, qy) || 1;
            const fDot = (qx * tn.x + qy * tn.y) / qL;
            const wantR = 13.5;
            J += 2.2 * ((qL - wantR) / 6) ** 2;
            if (frontDot < -0.25) {
              const bx = ex - tn.x * wantR, by = ey - tn.y * wantR;
              J += 2.4 * (Math.hypot(q.x - bx, q.y - by) / 8) ** 2;
            } else {
              const tx = (qy / qL) * orbitSide, ty = (-qx / qL) * orbitSide;
              const vTan = q.vx * tx + q.vy * ty;
              J += 2.0 * ((vTan - 28) / 14) ** 2;
              J += 2.8 * Math.max(0, fDot + 0.25);
            }
          } else {
            // Focus fragile minion at 22 u while staying out of any welded trophy carrier's long Laser cone!
            J += 1.8 * ((Math.hypot(q.x - ex, q.y - ey) - 22) / 8) ** 2;
            for (const f of unwelded) {
              const df = Math.hypot(q.x - (f.x + f.vx * t), q.y - (f.y + f.vy * t));
              J += 1.4 * Math.max(0, 18 - df) / 18;
            }
            for (const wc of weldedList) {
              const wx = wc.x + wc.vx * t, wy = wc.y + wc.vy * t;
              const wn = nose(wc);
              const qx = q.x - wx, qy = q.y - wy, dW = Math.hypot(qx, qy) || 1;
              const inFront = Math.max(0, (qx * wn.x + qy * wn.y) / dW);
              // Break LOS behind rocks or stay out of the trophy Laser's frontal line
              let hidden = false;
              for (const r of rocks) {
                const dx = wx - q.x, dy = wy - q.y, LL = dx * dx + dy * dy || 1;
                const u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1);
                if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) { hidden = true; break; }
              }
              if (!hidden && dW < 58) J += 2.8 * inFront;
            }
          }
          return J + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }

      const losRate = ((T.x - h.x) * (T.vy - h.vy) - (T.y - h.y) * (T.vx - h.vx)) / Math.max(1, dT * dT);
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head, losRate);
      const cool = g.kind !== 'heat' || g.heatNow < 84;
      const clearOfShield = !welded || frontDot < (T.welds.length >= 2 ? 0.25 : 0.72);
      h.cmd.fire = cool && clearOfShield && dT < g.range * 0.92 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

export function getR4Player(name, brain = null) {
  if (name === 'orbit14lag') return makeOrbitLag(14, 24, 12);
  if (name === 'human_pace') return makeHumanPace();
  if (name === 'cut_dock') return makeCutDock(() => brain?.stats?.().homeDock ?? null);
  if (name === 'strip_flank') return makeStripThenFlank();
  return getR3Player(name, brain);
}
