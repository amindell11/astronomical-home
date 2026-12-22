// Shared Round 3 player policies (including Law D kite49, deny_tow, corpse_bait ambusher, and flank_behind shield-breaker)
// plus Lead's exact metric runner (cleared, died, unfinished, damage, welds, blocks, swaps, seconds, % time > 60 u).
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine, nose, dash } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';

export function makeLongKite(targetR = 49) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: `kite${targetR}`,
    act(w, h) {
      if (w.tick % 20 === 0 || !target?.alive) target = nearest(w, h);
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40), all = foes(w);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let c = 1.6 * ((Math.hypot(q.x - ex, q.y - ey) - targetR) / 8) ** 2;
          for (const f of all) c += 2.2 * Math.max(0, 47 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 47;
          return c + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.96 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

export function makeDenyTow() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: 'deny_tow',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const towShip = w.tethers.find(r => r.b.rank === 'salvage' && r.a.alive)?.a ?? null;
      if (towShip) target = towShip;
      else if (w.tick % 20 === 0 || !target?.alive) {
        target = alive.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null);
      }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const wantR = towShip ? 11 : 22;
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          return 2.0 * ((Math.hypot(q.x - ex, q.y - ey) - wantR) / 8) ** 2 + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Adversarial Player 1 (Requirement 3): Corpse-Baiting Ambush Farmer!
// Deliberately focuses the weakest minion to drop 1 corpse quickly, then camps 17 u off the corpse
// and executes every survivor whose flight cost draws it nose-free onto the bait!
export function makeCorpseBait(getCousins) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: 'corpse_bait',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const liveC = (getCousins?.() ?? []).filter(c => c.alive);
      const towShip = w.tethers.find(r => r.b.rank === 'salvage' && r.a.alive)?.a ?? null;

      if (towShip) {
        target = towShip;
      } else if (liveC.length > 0) {
        // Pick whichever survivor is closest to any live corpse (the one walking into the trap!)
        const bait = liveC[0];
        target = alive.reduce((b, f) => (!b || dist(f, bait) < dist(b, bait)) ? f : b, null);
      } else if (w.tick % 15 === 0 || !target?.alive) {
        // Phase 1: drop 1 fragile minion as fast as possible to manufacture bait
        target = alive.reduce((b, f) => {
          const v = (f.hull + f.shield) + dist(f, h) * 0.9;
          return (!b || v < b.v) ? { f, v } : b;
        }, null)?.f;
      }

      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const bait = liveC[0] ?? null;
      const welded = (T.welds?.length ?? 0) > 0;
      const tn = nose(T);
      if (welded && dist(h, T) < 28 && (tn.x * (h.x - T.x) + tn.y * (h.y - T.y)) > 0) {
        const cross = (h.x - T.x) * tn.y - (h.y - T.y) * tn.x;
        const side = cross >= 0 ? 1 : -1;
        dash(w, h, tn.y * side - tn.x * 0.6, -tn.x * side - tn.y * 0.6);
      }

      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let J = 0;
          if (bait && !towShip) {
            // Camp 17 u off the corpse (holding CLEAR_R < 34 u AND ready to snipe anyone approaching the bait!)
            const dB = Math.hypot(q.x - bait.x, q.y - bait.y);
            J += 2.2 * ((dB - 17) / 8) ** 2;
            // Stay slightly outside 13 u of other alive fighters so we don't trade face-to-face
            for (const f of alive) {
              const df = Math.hypot(q.x - (f.x + f.vx * t), q.y - (f.y + f.vy * t));
              J += 1.4 * Math.max(0, 18 - df) / 18;
            }
          } else if (welded) {
            // Get behind a welded ship's tail!
            const bx = ex - tn.x * 15, by = ey - tn.y * 15;
            J += 2.4 * (Math.hypot(q.x - bx, q.y - by) / 10) ** 2;
          } else {
            const wantR = towShip ? 12 : 22;
            J += 1.8 * ((Math.hypot(q.x - ex, q.y - ey) - wantR) / 8) ** 2;
          }
          return J + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }

      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      const cool = g.kind !== 'heat' || g.heatNow < 82;
      // Don't waste heat shooting straight into a welded prow shield when we can circle around it
      const frontDot = welded ? ((h.x - T.x) * tn.x + (h.y - T.y) * tn.y) / (dist(h, T) || 1) : -1;
      const clearOfShield = !welded || frontDot < 0.72;
      h.cmd.fire = cool && clearOfShield && dist(h, T) < g.range * 0.92 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

// Adversarial Player 2 (Requirement 2 & 3): Smart Shield-Flanker!
// Fights unwelded targets cleanly at 25 u; against ANY welded ship, commits to a tight close-in orbit
// to out-turn its slow parallel-axis inertia, dashes past its shoulder behind its bare tail, and fires into its back!
export function makeFlankBehind() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null, orbitSide = 1;
  return {
    name: 'flank_behind',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      if (w.tick % 15 === 0 || !target?.alive) {
        target = alive.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null);
      }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const welded = (T.welds?.length ?? 0) > 0;
      const tn = nose(T);
      const dT = dist(h, T) || 1;
      const rx = (h.x - T.x) / dT, ry = (h.y - T.y) / dT;
      const frontDot = rx * tn.x + ry * tn.y;
      // Right/starboard unit vector is (+tn.y, -tn.x)
      const rightDot = rx * tn.y - ry * tn.x;
      if (Math.abs(rightDot) > 0.35 && frontDot > 0.2) orbitSide = rightDot >= 0 ? 1 : -1;

      // Dash tangentially past the shoulder toward its bare tail (NOT across its nose!)
      if (welded && dT < 32 && frontDot > 0.1) {
        const sx = tn.y * orbitSide, sy = -tn.x * orbitSide;
        dash(w, h, sx * 0.85 - tn.x * 0.55, sy * 0.85 - tn.y * 0.55);
      }

      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let J = 0;
          if (welded) {
            const qx = q.x - ex, qy = q.y - ey, qL = Math.hypot(qx, qy) || 1;
            const fDot = (qx * tn.x + qy * tn.y) / qL;
            const wantR = 13.5;
            J += 2.2 * ((qL - wantR) / 6) ** 2;
            if (frontDot < -0.25) {
              // Already behind its tail: stay parked behind -tn and match its turn!
              const bx = ex - tn.x * wantR, by = ey - tn.y * wantR;
              J += 2.4 * (Math.hypot(q.x - bx, q.y - by) / 8) ** 2;
            } else {
              // In front or on the flank: sprint tangentially past the shoulder to get behind its slow-turning back
              const tx = (qy / qL) * orbitSide, ty = (-qx / qL) * orbitSide;
              const vTan = q.vx * tx + q.vy * ty;
              J += 2.0 * ((vTan - 28) / 14) ** 2;
              J += 2.8 * Math.max(0, fDot + 0.25);
            }
          } else {
            J += 1.6 * ((Math.hypot(q.x - ex, q.y - ey) - 26) / 8) ** 2;
            for (const f of alive) {
              const df = Math.hypot(q.x - (f.x + f.vx * t), q.y - (f.y + f.vy * t));
              J += 1.6 * Math.max(0, 20 - df) / 20;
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

export function getR3Player(name, brain = null) {
  if (name === 'kite49') return makeLongKite(49);
  if (name === 'kite38' || name === 'kite') return BOTS.kite();
  if (name === 'deny_tow') return makeDenyTow();
  if (name === 'corpse_bait') return makeCorpseBait(() => brain?.stats?.().cousins ?? []);
  if (name === 'flank_behind') return makeFlankBehind();
  return BOTS[name]();
}

export function runBlock(seeds, makeBrain, playerName, { seconds = 90, team = { faction: 'shoal', minions: 3, rivals: 1 }, setupWorld = null } = {}) {
  let cleared = 0, died = 0, unfinished = 0, taken = 0, welds = 0, blocks = 0, swaps = 0, tSum = 0, far = 0, ticks = 0;
  let maxWeldDist = [0, 0, 0, 0]; // fights where max welds on any ship reached 0, 1, 2, 3
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team });
    const b = makeBrain();
    if (setupWorld) setupWorld(w, b);
    const p = getR3Player(playerName, b);
    let maxW = 0;
    while (w.t < seconds && w.hero.alive && foes(w).length) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (w.tick % 10 === 0) {
        for (const s of foes(w)) {
          ticks++;
          if (dist(s, w.hero) > 60) far++;
          if ((s.welds?.length ?? 0) > maxW) maxW = s.welds.length;
        }
      }
    }
    const st = b.stats?.() ?? {};
    if (!w.hero.alive) died++;
    else if (!foes(w).length) cleared++;
    else unfinished++;
    taken += w.hero.taken;
    welds += st.weldsCompleted ?? st.graftsCompleted ?? 0;
    blocks += st.shieldBlocks ?? 0;
    tSum += w.t;
    if ((st.obsSwaps ?? []).some(e => e.from === 'tow' || e.to === 'tow')) swaps++;
    maxWeldDist[Math.min(3, maxW)]++;
  }
  const N = seeds.length;
  return {
    n: N,
    cleared: +(cleared / N).toFixed(3),
    died: +(died / N).toFixed(3),
    unfinished: +(unfinished / N).toFixed(3),
    damage: +(taken / N).toFixed(1),
    welds: +(welds / N).toFixed(2),
    blocks: +(blocks / N).toFixed(1),
    haulingSeen: +(swaps / N).toFixed(3),
    seconds: +(tSum / N).toFixed(1),
    far60: +(far / Math.max(1, ticks)).toFixed(3),
    maxWeldDist,
  };
}

export function fmtRow(label, r) {
  const pc = x => String(Math.round(x * 100)).padStart(3) + '%';
  return `${label.padEnd(22)} clr=${pc(r.cleared)}  died=${pc(r.died)}  unfin=${pc(r.unfinished)}  dmg=${r.damage.toFixed(0).padStart(3)}  weld=${r.welds.toFixed(2)}  blk=${r.blocks.toFixed(1).padStart(4)}  haul=${pc(r.haulingSeen)}  t=${r.seconds.toFixed(0).padStart(2)}s  >60u=${pc(r.far60)}`;
}
