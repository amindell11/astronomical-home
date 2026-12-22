// Experiment 1B: Tiny Readable 2-Phase Committed Cost Genome directly over Petri's real MPC (`makePlanner`).
// Ports straight to Unity's MPC / Petri browser! Zero global cheating: uses ONLY perceive(w, s), s.seesFoe, rocksNear.
import {
  DT, createWorld, step, over, foes,
  makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, wrap, clamp, nose, clearLine
} from '../petri/core.mjs';
import { ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeFastTrainBot } from './common.mjs';

export { ALL_BOTS, TRAIN_BOTS, HELDOUT_BOTS, getFullBot, makeFastTrainBot };

// 30-float readable tactical genome (all values in [-1, 1]):
//   Rival  [0..13]:
//     P0 (Setup/Stalk): [0] ringR (-1..1 -> 7..34u), [1] tanSpeed (-1..1 -> -26..+26),
//                       [2] spread (-1..1 -> -2.5 clump .. +4.5 pincer), [3] expose (-1..1 -> -3 tankNose .. +4 evadeNose),
//                       [4] rock (-1..1 -> -3 pinPlayerToRock .. +3 rockCover), [5] fireMode (-1..1: <-0.25 SPRINT hold-fire, else fire inside range)
//     P1 (Commit/Strike): [6] ringR1, [7] tanSpeed1, [8] spread1, [9] expose1, [10] rock1, [11] fireMode1
//     Commitment/Trigger: [12] holdSec (-1..1 -> 0.4..2.6s), [13] trMix (selects trigger axis: <-0.33 dist, mid inNose-mateInNose, >0.33 gunReady/hurt)
//   Minion [14..27]: identical 14 genes (enables spontaneous role specialization!)
//   Squad Coupling [28..29]:
//     [28] harpoonGene (-1..1: <0 OFF, >=0 throw dodgeable slip-harpoon inside 12..24u)
//     [29] herdGene    (-1..1: <-0.33 cut ahead of player velocity, mid neutral, >0.33 pull behind player / drag to rock when hooked)
export const GENOME_LEN_MPC = 30;

export function decodeRoleMpc(g, off) {
  const decPhase = (o) => ({
    R: 7 + (g[o + 0] + 1) * 0.5 * 27,       // 7..34u
    tanV: g[o + 1] * 26,                    // -26..+26 u/s tangential bias
    spread: g[o + 2] * 4.0,                 // >0 spread/pincer around player, <0 stack/wall with mates
    expose: g[o + 3] * 3.8,                 // >0 avoid player nose cone, <0 step INTO nose cone (body-block/bait!)
    rock: g[o + 4] * 3.2,                   // >0 hug rock cover shadow, <0 position opposite rock near player (rock-pin!)
    fire: g[o + 5],                         // <-0.25 nose-unlocked sprint (hold fire), else aim+fire
  });
  return {
    p0: decPhase(off),
    p1: decPhase(off + 6),
    holdSec: 0.4 + (g[off + 12] + 1) * 0.5 * 2.2,
    trAxis: g[off + 13],
  };
}

export function describeGenomeMpc(g) {
  const fmtP = (p) => {
    const post = p.fire < -0.25 ? 'SPRINT(nose-free,hold-fire)' : `FIRE(r<${Math.round((0.45 + 0.55 * clamp((p.fire + 0.25) / 1.25, 0, 1)) * 100)}%)`;
    const sp = p.spread > 0.6 ? `pincer(${p.spread.toFixed(1)})` : p.spread < -0.6 ? `stack(${p.spread.toFixed(1)})` : `sp(${p.spread.toFixed(1)})`;
    const ex = p.expose > 0.6 ? `evadeNose(${p.expose.toFixed(1)})` : p.expose < -0.6 ? `tankNose(${p.expose.toFixed(1)})` : `nose(${p.expose.toFixed(1)})`;
    const rk = p.rock > 0.6 ? `rockCover(${p.rock.toFixed(1)})` : p.rock < -0.6 ? `rockPin(${p.rock.toFixed(1)})` : `rock(${p.rock.toFixed(1)})`;
    return `${post} [R=${p.R.toFixed(0)}u, vT=${p.tanV.toFixed(0)}, ${sp}, ${ex}, ${rk}]`;
  };
  const fmtR = (nm, r) => {
    const trig = r.trAxis < -0.33 ? 'close(d<20u)' : r.trAxis > 0.33 ? 'reloading/hurt' : 'mate-in-nose (bait&hook)';
    return `${nm} (hold=${r.holdSec.toFixed(2)}s, P1 when ${trig}):\n    P0: ${fmtP(r.p0)}\n    P1: ${fmtP(r.p1)}`;
  };
  const h = g[28], hd = g[29];
  const hStr = h < 0 ? 'OFF' : `ON (r<${(12 + h * 12).toFixed(0)}u, slip-reel)`;
  const hdStr = hd < -0.33 ? `cut-ahead(${(-hd).toFixed(2)})` : hd > 0.33 ? `tail/rock-drag(${hd.toFixed(2)})` : 'neutral';
  return fmtR('Rival ', decodeRoleMpc(g, 0)) + '\n' + fmtR('Minion', decodeRoleMpc(g, 14)) + `\nCoupling: Harpoon=${hStr} | Herd=${hdStr}`;
}

export function makeMpcGenomeBrain(genome, { label = 'qd_mpc', fast = false, ablate = {} } = {}) {
  const g = genome.slice();
  if (ablate.mirrorRoles) { for (let i = 0; i < 14; i++) g[14 + i] = g[i]; }
  if (ablate.zeroRock) { g[4] = 0; g[10] = 0; g[18] = 0; g[24] = 0; }
  if (ablate.noHarpoon) { g[28] = -1; }

  const roles = { rival: decodeRoleMpc(g, 0), minion: decodeRoleMpc(g, 14) };
  const harpoonGene = g[28];
  const herdGene = g[29];
  const plannerOpts = fast
    ? { samples: 20, steps: 8, dt: 0.20, knots: 3 }
    : { samples: 44, steps: 10, dt: 0.17, knots: 3 };
  const replanEvery = fast ? 8 : 6;
  const minds = new Map();

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        plan: makePlanner(plannerOpts),
        out: { thrust: 0, strafe: 0 },
        path: null,
        phase: 0,
        holdLeft: 0,
        rope: null,
        flying: null,
        hooks: 2,
        wait: 0.8 + s.rand() * 0.6,
        sign: s.id % 2 === 0 ? 1 : -1,
      };
      minds.set(s.id, m);
    }
    return m;
  };

  return {
    name: label,
    act(w, team) {
      const h = w.hero;
      // Precompute honest per-ship perceptions & nose exposure
      const perc = new Map();
      for (const s of team) {
        const p = perceive(w, s);
        const dx = p.x - s.x, dy = p.y - s.y, d = Math.hypot(dx, dy) || 1e-6;
        const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw);
        const inNose = Math.max(0, (-dx / d) * pfx + (-dy / d) * pfy);
        perc.set(s.id, { p, d, inNose });
      }

      for (const s of team) {
        const m = getMind(s);
        const R = roles[s.rank === 'rival' ? 'rival' : 'minion'];
        const me = perc.get(s.id);
        const p = me.p;

        if (m.rope && !w.tethers.includes(m.rope)) m.rope = null;

        // Dodgeable thrown slip-harpoon (identical honest flight physics to lead/auction.mjs: 55 u/s hook)
        m.wait = Math.max(0, m.wait - DT);
        if (m.hooks < 2 && (m.load = (m.load ?? 6) - DT) <= 0) { m.hooks++; m.load = 6; }
        if (m.flying && (m.flying.t -= DT) <= 0) {
          const f = m.flying; m.flying = null;
          if (Math.hypot(h.x - f.x, h.y - f.y) < 3.2 && clearLine(w, s, h)) {
            m.rope = tether(w, s, h, { seconds: 11, reel: 2.0, min: 8, slip: 1.1 });
          }
        }
        const hookReach = 14 + Math.max(0, harpoonGene) * 12; // 14..26u
        if (harpoonGene >= 0 && !m.rope && !m.flying && m.hooks > 0 && m.wait <= 0 && s.seesFoe && me.d < hookReach && me.d > 5) {
          if (Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw)) < 0.55) {
            const ft = me.d / 55;
            m.flying = { t: ft, x: p.x + p.vx * ft, y: p.y + p.vy * ft };
            m.hooks--; m.wait = 1.6;
            w.events.push({ t: w.t, e: 'throw', id: s.id });
          }
        }

        // Committed 2-phase stimulus switch
        m.holdLeft -= DT;
        if (m.holdLeft <= 0) {
          if (ablate.freezePhase0) {
            m.phase = 0;
          } else {
            let mateInNose = 0;
            for (const o of team) if (o !== s) mateInNose = Math.max(mateInNose, perc.get(o.id).inNose);
            const gunDown = (s.gun.reloading > 0 || s.gun.locked) || (s.hull < s.d.hull * 0.55);
            let trig = false;
            if (R.trAxis < -0.33) trig = me.d < 20;
            else if (R.trAxis > 0.33) trig = gunDown;
            else trig = (mateInNose > 0.72 && me.inNose < 0.55); // Bait-and-hook trigger: mate is targeted, I'm free!
            m.phase = trig ? 1 : 0;
          }
          m.holdLeft = R.holdSec;
        }

        const P = m.phase === 1 ? R.p1 : R.p0;
        const explicitSprint = P.fire < -0.25;
        const outOfReach = me.d > Math.max(s.gun.range * 0.98, P.R + 6) && P.R < 26;
        const sprintMode = !ablate.lockNose && (explicitSprint || outOfReach);

        if ((w.tick + s.id * 2) % replanEvery === 0) {
          const rocks = rocksNear(w, s, 38);
          const mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
          const pRocks = P.rock < -0.3 ? rocksNear(w, p, 26) : [];
          const sp = Math.hypot(p.vx, p.vy), esc = Math.atan2(p.vy, p.vx);

          // In sprintMode, nose points along intercept when closing or along velocity when flanking/extending!
          const closingSprint = me.d > P.R + 5;
          const faceFn = sprintMode
            ? (q, t) => {
                if (closingSprint) {
                  const lt = Math.min(1.4, Math.hypot(p.x - q.x, p.y - q.y) / 30);
                  return headingOf((p.x + p.vx * (t + lt)) - q.x, (p.y + p.vy * (t + lt)) - q.y);
                }
                const vx = q.vx, vy = q.vy;
                if (vx * vx + vy * vy > 9) return headingOf(vx, vy);
                return headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);
              }
            : (q, t) => headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);

          const targetR = (s.gun.reloading > 0 || s.gun.locked) ? Math.min(34, P.R + 7) : P.R;

          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
            const rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
            const a = Math.atan2(ry, rx);

            // 1. Ring distance cost
            let J = 2.0 * ((r - targetR) / 9) ** 2;

            // 2. Tangential speed preference (signed or orbiting)
            if (Math.abs(P.tanV) > 2) {
              const vt = ((q.vx - p.vx) * -ry + (q.vy - p.vy) * rx) / r;
              const wantV = P.tanV * m.sign;
              J += 1.8 * ((vt - wantV) / 18) ** 2;
            }

            // 3. Pairwise angular spread (+ pincer/surround, - stack/wall)
            if (Math.abs(P.spread) > 0.2 && mates.length > 0) {
              let spSum = 0;
              for (const o of mates) {
                const gpos = o.path[Math.min(k, o.path.length - 1)];
                const d = wrap(a - Math.atan2(gpos.y - ey, gpos.x - ex)) / 0.85;
                spSum += Math.exp(-0.5 * d * d);
              }
              J += P.spread * spSum;
            }

            // 4. Nose-cone exposure (+ evade player nose, - step INTO nose to tank/bait!)
            if (Math.abs(P.expose) > 0.2) {
              const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.58;
              J += P.expose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off);
            }

            // 5. Herd / Cutoff (- cut across player's escape velocity, + flank behind player's tail)
            if (sp > 1.5 && Math.abs(herdGene) > 0.2) {
              const cosEsc = Math.cos(a - esc);
              // herdGene < 0 => reward cosEsc = +1 (ahead of escape velocity); > 0 => reward behind tail
              J += Math.abs(herdGene) * 2.2 * 0.5 * (herdGene < 0 ? (1 - cosEsc) : (1 + cosEsc));
            }

            // 6. Rock coupling (+ hug cover shadow behind rock, - pin opposite rock near player!)
            if (P.rock > 0.25 && rocks.length > 0) {
              let best = 0;
              for (const o of rocks) {
                const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1;
                const e = (L - o.r - 4.5) / 4.5;
                const hx = ex - o.x, hy = ey - o.y;
                best = Math.max(best, Math.exp(-0.5 * e * e) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1));
              }
              J += P.rock * (1 - best);
            } else if (P.rock < -0.25 && pRocks.length > 0) {
              // Pinning: reward standing on the OPPOSITE side of the player from a nearby asteroid (herding player toward rock!)
              let bestPin = 0;
              for (const o of pRocks) {
                const hx = ex - o.x, hy = ey - o.y, hL = Math.hypot(hx, hy) || 1;
                if (hL - o.r > 20) continue;
                const align = (rx * hx + ry * hy) / (r * hL); // +1 when ship is opposite rock across player!
                bestPin = Math.max(bestPin, Math.max(0, align));
              }
              J += (-P.rock) * (1 - bestPin);
            }

            // 7. When holding a live harpoon rope: pull hard perpendicular / toward rock (if herdGene > 0.33)
            if (m.rope) {
              if (herdGene > 0.33 && rocks.length > 0) {
                let dmin = 50;
                for (const o of rocks) dmin = Math.min(dmin, Math.hypot(q.x - o.x, q.y - o.y) - o.r);
                J += 0.15 * dmin; // drag tethered player toward rocks!
              } else {
                J += 1.5 * ((r - 13) / 6) ** 2; // hold player trapped in ripper kill-zone!
              }
            }

            return J + safety(q, k, s, rocks, mates);
          }, faceFn);
          m.path = m.out.path;
        }

        s.cmd.thrust = m.out.thrust;
        s.cmd.strafe = m.out.strafe;
        if (sprintMode) {
          // Honest sightline tracking continues while sprinting with visual contact, nose aligns along sprint direction
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          const vx = s.vx, vy = s.vy;
          const head = (vx * vx + vy * vy > 9) ? headingOf(vx, vy) : headingOf(p.x - s.x, p.y - s.y);
          s.cmd.yaw = aimYaw(s, head);
          s.cmd.fire = false;
        } else {
          const maxFireDist = s.gun.range * (0.45 + 0.55 * clamp((P.fire + 0.25) / 1.25, 0, 1));
          const holdFire = explicitSprint || (me.d > maxFireDist);
          gunner(w, s, { hold: holdFire });
        }
      }
    },
    draw(ctx, w, { X, Y, s }) {
      ctx.save();
      ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id);
        if (!m || !sh.alive) continue;
        ctx.fillStyle = m.phase === 1 ? '#ff7b72' : '#7fd4ff';
        const tag = `P${m.phase}${m.rope ? '+HOOK' : ''}`;
        ctx.fillText(tag, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
