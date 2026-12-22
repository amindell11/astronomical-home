// Neon Bet 3 (Unscripted Marginal-Value Revision): ONE drive, ZERO roles, ZERO morale flags, ZERO HP thresholds.
// Every ship is identical and maximizes its marginal contribution to:
//   U = sum_o V_o * P_arrive(o) - sum_j C_j * P_die(j)
// Supports all 4 layouts (enemy-side, behind-player, single wreck, and self-feeding dead-crew hulls) + 2 controls.
// Always draws wrecks, dead hulls, and extraction rim via `scene()`; Tab `draw()` reveals live marginal values.
import {
  DT, makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, clamp, nose, wrap, clearLine
} from '../../petri/core.mjs';

export const variants = [
  {
    arg: 'enemy_side',
    label: 'Neon · Marginal Salvage (2 Wrecks, Unscripted)',
    note: 'Zero roles/morale flags: every ship picks haul / screen / rescue / flee by marginal expected value V*P(arrive) - Risk.',
    ships: 'shoal',
  },
  {
    arg: 'behind_hero',
    label: 'Neon · Marginal Salvage (Wrecks Behind You)',
    note: 'Same single equation, 2 wrecks start behind the player so crew must flank past you or bait you off them.',
    ships: 'shoal',
  },
  {
    arg: 'one_wreck',
    label: 'Neon · Marginal Salvage (1 Center Wreck)',
    note: 'Same single equation, one contested wreck in the middle.',
    ships: 'shoal',
  },
  {
    arg: 'self_feeding',
    label: 'Neon · Marginal Salvage (No Scenery — Dead Mates Only)',
    note: 'Zero arranged wrecks: every enemy you kill becomes a drifting cousin hull the survivors decide whether to haul home or abandon.',
    ships: 'shoal',
  },
  {
    arg: 'control_4',
    label: 'Neon · Control A (4 Fighters, No Salvage)',
    note: 'Paired control: identical MPC + slip-harpoons, no prizes.',
    ships: 'shoal',
  },
  {
    arg: 'control_2',
    label: 'Neon · Control B (2 Fighters, No Salvage)',
    note: 'Lead 3rd arm: 2 fighters only (no salvage), isolates effect of fewer guns from salvage ecology.',
    ships: 'shoal',
    team: { faction: 'shoal', rivals: 1, minions: 1 },
  },
];

export const EXTRACT_R = 66;

// Single continuous expected-value model (zero role IDs, zero morale/hull thresholds)
const PARAMS = {
  V_SCRAP: 1.25,        // value of a drifting salvage wreck
  V_COUSIN: 1.85,       // value of a dead cousin's hull (family worth more than scrap)
  V_HERO_BOUNTY: 3.60,  // value of disabling/stripping the player Vanguard when no loose prizes exist yet
  C_LIFE: 1.40,         // value each pilot places on its own life
  LAMBDA_BASE: 0.52,    // player threat rate per second at point-blank (Vanguard kills Valis in ~1s)
  SCREEN_K: 1.80,       // how strongly each screener cuts player threat on active hauls
  V_SHIP: 30,           // reference ship hauling speed
  HYST: 0.05,           // tiny commitment hysteresis to avoid tick-to-tick tie jitter
};

function makePrize(id, kind, x, y, vx, vy, mass, value) {
  return {
    id, side: 2, rank: 'salvage', kind, cls: kind === 'cousin' ? 'CousinHull' : 'Salvage',
    alive: true, extracted: false, x, y, vx, vy, yaw: 0, yawRate: 0,
    d: { mass, radius: kind === 'cousin' ? 1.5 : 2.2, linearDrag: 0.45, maxSpeed: 22 },
    pullX: 0, pullY: 0, value,
  };
}

function rockSlide(w, s, ax, ay) {
  for (const k of rocksNear(w, s, 14)) {
    const rx = s.x - k.x, ry = s.y - k.y, L = Math.hypot(rx, ry) || 1e-6;
    const gap = L - k.r - s.d.radius;
    if (gap < 5.5) {
      const nx = rx / L, ny = ry / L;
      const push = (5.5 - gap) / 5.5 * 3.0;
      ax += nx * push; ay += ny * push;
      const sl = ((-ny) * ax + nx * ay) >= 0 ? 1 : -1;
      ax += (-ny) * sl * push * 0.5; ay += nx * sl * push * 0.5;
    }
  }
  return [ax, ay];
}

function driveSprint(s, ux, uy) {
  const L = Math.hypot(ux, uy) || 1;
  ux /= L; uy /= L;
  s.cmd.yaw = aimYaw(s, headingOf(ux, uy));
  const f = nose(s);
  s.cmd.thrust = clamp((f.x * ux + f.y * uy) * 1.4, -0.4, 1);
  s.cmd.strafe = clamp((f.y * ux - f.x * uy) * 1.1, -1, 1);
  s.cmd.fire = false;
}

export default function salvageMarginal(arg = 'enemy_side') {
  const isControl = arg === 'control_4' || arg === 'control_2';
  let prizes = null;
  let knownAliveIds = new Set();
  let lastTick = -1;
  let escapedCount = 0;
  const roleSwaps = []; // { t, shipId, from, to }
  const minds = new Map();

  const getMind = s => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        plan: makePlanner({ samples: 36 }),
        out: { thrust: 0, strafe: 0 },
        path: null,
        hCd: 0,
        rope: null,
        flying: null,
        choice: { kind: isControl ? 'fight' : 'screen', prizeId: null, delta: 0 },
        nextDecide: (s.id % 5) * 0.08, // staggered decision phase so identical ships break symmetry cleanly
      };
      minds.set(s.id, m);
    }
    return m;
  };

  function initPrizes(w, team) {
    if (prizes) return;
    prizes = [];
    for (const s of team) knownAliveIds.add(s.id);
    if (isControl || arg === 'self_feeding') return;

    const ref = team[0] ?? { x: 45, y: 0 };
    const baseAng = Math.atan2(ref.y, ref.x);
    const specs = arg === 'behind_hero'
      ? [[baseAng + Math.PI - 0.35, 22], [baseAng + Math.PI + 0.35, 26]]
      : arg === 'one_wreck'
        ? [[baseAng, 18]]
        : [[baseAng - 0.32, 20], [baseAng + 0.32, 24]];

    specs.forEach(([a, R], idx) => {
      const k = makePrize(100 + idx, 'scrap', Math.cos(a) * R, Math.sin(a) * R, 0, 0, 300, PARAMS.V_SCRAP);
      for (const r of rocksNear(w, k, 4)) {
        const L = dist(k, r) || 1;
        k.x = r.x + (k.x - r.x) / L * (r.r + 5);
        k.y = r.y + (k.y - r.y) / L * (r.r + 5);
      }
      prizes.push(k);
    });
  }

  function spawnDeadCousinPrizes(w) {
    if (isControl) return;
    for (const s of w.ships) {
      if (s.side !== 1) continue;
      if (!s.alive && knownAliveIds.has(s.id)) {
        knownAliveIds.delete(s.id);
        // Only spawn a dead hull if killed inside the arena (not an escaped survivor)
        if (!s._escaped) {
          prizes.push(makePrize(200 + s.id, 'cousin', s.x, s.y, s.vx * 0.4, s.vy * 0.4, s.d.mass, PARAMS.V_COUSIN));
        }
      }
    }
  }

  function tickPrizes(w) {
    if (!prizes || w.tick === lastTick) return;
    lastTick = w.tick;
    for (const k of prizes) { k.pullX = 0; k.pullY = 0; }
    for (const r of w.tethers) {
      if (r.b.rank === 'salvage' && r.b.alive) {
        const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
        if (L > r.len) {
          const nx = dx / L, ny = dy / L;
          const sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
          const pull = clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce);
          r.b.pullX -= nx * pull / r.b.d.mass;
          r.b.pullY -= ny * pull / r.b.d.mass;
        }
      }
    }
    const drag = 1 / (1 + 0.45 * DT);
    for (const k of prizes) {
      if (!k.alive) continue;
      k.vx = k.vx * drag + k.pullX * DT;
      k.vy = k.vy * drag + k.pullY * DT;
      const sp = Math.hypot(k.vx, k.vy);
      if (sp > k.d.maxSpeed) { k.vx *= k.d.maxSpeed / sp; k.vy *= k.d.maxSpeed / sp; }
      k.x += k.vx * DT; k.y += k.vy * DT;
      for (const rock of rocksNear(w, k, k.d.radius)) {
        const dx = k.x - rock.x, dy = k.y - rock.y, L = Math.hypot(dx, dy) || 1e-6;
        const pen = rock.r + k.d.radius - L;
        if (pen <= 0) continue;
        const nx = dx / L, ny = dy / L;
        k.x += nx * pen; k.y += ny * pen;
        const vn = k.vx * nx + k.vy * ny;
        if (vn < 0) { k.vx -= 1.3 * vn * nx; k.vy -= 1.3 * vn * ny; }
      }
      if (Math.hypot(k.x, k.y) >= EXTRACT_R) {
        k.alive = false;
        k.extracted = true;
        w.events.push({ t: w.t, e: 'extract', id: k.id, kind: k.kind, x: k.x, y: k.y });
      }
    }
  }

  // ---------- THE SINGLE EXPECTED-VALUE EQUATION (NO ROLES, NO FLAGS, NO THRESHOLDS) ----------
  function expectedPrizeSum(livePrizes, haulCounts, nScreen, screenBoost, p, extraApproachByPrize = null) {
    let sum = 0;
    for (const o of livePrizes) {
      const nh = haulCounts.get(o.id) ?? 0;
      if (nh <= 0) continue;
      const alpha = o.d.mass / 215; // real mass ratio (~1.4 for scrap, ~1.0 for cousin hull)
      const vHaul = PARAMS.V_SHIP * (nh / (nh + alpha));
      const dRim = Math.max(0, EXTRACT_R - Math.hypot(o.x, o.y));
      const tApp = extraApproachByPrize ? (extraApproachByPrize.get(o.id) ?? 0) : 0;
      const tExt = dRim / Math.max(2, vHaul) + tApp;
      const dHeroObj = Math.hypot(p.x - o.x, p.y - o.y);
      const lambda0 = PARAMS.LAMBDA_BASE * Math.exp(-dHeroObj / 28);
      const effLambda = lambda0 / (1 + PARAMS.SCREEN_K * nScreen + screenBoost);
      const pArrive = Math.exp(-effLambda * tExt);
      sum += o.value * pArrive;
    }
    return sum;
  }

  function selfRisk(s, actionKind, targetPrize, nScreenWithMe, p) {
    const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
    // Smooth vulnerability curve: rises continuously as hull/shield drop (zero discrete threshold!)
    const vuln = 1 / ((0.22 + 0.78 * hpFrac) ** 2);
    let exp = 0;
    if (actionKind === 'home') {
      exp = 0.04 * Math.exp(-Math.hypot(s.x - p.x, s.y - p.y) / 22);
    } else if (actionKind === 'haul') {
      const dHP = Math.hypot(p.x - targetPrize.x, p.y - targetPrize.y);
      const dSP = Math.hypot(s.x - p.x, s.y - p.y);
      const nearThreat = Math.max(Math.exp(-dHP / 26), 0.7 * Math.exp(-dSP / 22));
      exp = 0.28 * nearThreat / (1 + 0.65 * nScreenWithMe);
    } else {
      // 'screen' or 'hunt_hero': engaging near player carries higher personal risk, diluted by fellow screeners
      exp = 0.34 / (1 + 0.45 * Math.max(0, nScreenWithMe - 1));
    }
    return PARAMS.C_LIFE * (1 - Math.exp(-exp * vuln));
  }

  function decideAction(w, s, team, livePrizes, p) {
    const m = getMind(s);
    // Count what ALL OTHER crewmates are currently doing (strictly observable!)
    const otherHauls = new Map();
    let otherScreeners = 0;
    let otherHookBoost = 0;
    for (const o of team) {
      if (o === s) continue;
      const om = getMind(o);
      if (om.choice.kind === 'haul' && om.choice.prizeId != null) {
        otherHauls.set(om.choice.prizeId, (otherHauls.get(om.choice.prizeId) ?? 0) + 1);
      } else if (om.choice.kind === 'screen' || om.choice.kind === 'hunt_hero') {
        otherScreeners++;
        if (om.rope && om.rope.b === w.hero) otherHookBoost += 0.8;
      }
    }

    const basePrizeU = expectedPrizeSum(livePrizes, otherHauls, otherScreeners, otherHookBoost, p);
    const riskHome = selfRisk(s, 'home', null, otherScreeners, p);

    // Candidate 0: go home (baseline marginal contribution = 0)
    let best = { kind: 'home', prizeId: null, delta: 0 };

    // Candidate 1..K: haul each live prize o (loose scrap OR dead cousin hull!)
    for (const o of livePrizes) {
      const hMap = new Map(otherHauls);
      const curN = hMap.get(o.id) ?? 0;
      hMap.set(o.id, curN + 1);
      const alreadyHooked = w.tethers.some(r => r.a === s && r.b === o);
      const tAppMap = new Map([[o.id, alreadyHooked ? 0 : (dist(s, o) / 28)]]);
      const newPrizeU = expectedPrizeSum(livePrizes, hMap, otherScreeners, otherHookBoost, p, tAppMap);
      const dRisk = selfRisk(s, 'haul', o, otherScreeners, p) - riskHome;
      const hyst = (m.choice.kind === 'haul' && m.choice.prizeId === o.id) ? PARAMS.HYST : 0;
      const delta = (newPrizeU - basePrizeU) - dRisk + hyst;
      if (delta > best.delta) best = { kind: 'haul', prizeId: o.id, delta };
    }

    // Candidate K+1: screen/engage the player to protect active hauls (ONLY pays when hauls are active and threatened!)
    if (livePrizes.length > 0 && otherHauls.size > 0) {
      const myHookBoost = (m.rope && m.rope.b === w.hero) ? 0.8 : 0;
      const newPrizeU = expectedPrizeSum(livePrizes, otherHauls, otherScreeners + 1, otherHookBoost + myHookBoost, p);
      const dRisk = selfRisk(s, 'screen', null, otherScreeners + 1, p) - riskHome;
      const hyst = (m.choice.kind === 'screen') ? PARAMS.HYST : 0;
      const delta = (newPrizeU - basePrizeU) - dRisk + hyst;
      if (delta > best.delta) best = { kind: 'screen', prizeId: null, delta };
    }

    // Candidate K+2: hunt player as live scrap opportunity (when NO loose prizes exist yet — self-feeding fight!)
    // Smoothly decays if loose prizes exist or as crew shrinks; powered by the exact same Value * P_win - Risk law!
    if (livePrizes.length === 0) {
      const nFighters = otherScreeners + 1;
      // Probability crew wins a straight skirmish rises smoothly with crew count and drops as ship weakens
      const pWin = 1 - Math.exp(-0.42 * nFighters);
      const pWinWithoutMe = 1 - Math.exp(-0.42 * otherScreeners);
      const dBounty = PARAMS.V_HERO_BOUNTY * (pWin - pWinWithoutMe);
      const dRisk = selfRisk(s, 'hunt_hero', null, nFighters, p) - riskHome;
      const hyst = (m.choice.kind === 'hunt_hero') ? PARAMS.HYST : 0;
      const delta = dBounty - dRisk + hyst;
      if (delta > best.delta) best = { kind: 'hunt_hero', prizeId: null, delta };
    }

    // Record real mid-fight role swaps (ignoring initial assignment on t < 0.2s)
    if (w.t > 0.25 && m.choice.kind !== best.kind) {
      roleSwaps.push({ t: +w.t.toFixed(2), shipId: s.id, rank: s.rank, from: m.choice.kind, to: best.kind, delta: +best.delta.toFixed(2) });
    }
    // If dropping a prize rope because screening or fleeing now pays more marginal value, release the tow!
    if (m.choice.kind === 'haul' && (best.kind !== 'haul' || best.prizeId !== m.choice.prizeId)) {
      w.tethers = w.tethers.filter(r => !(r.a === s && r.b.rank === 'salvage'));
    }
    m.choice = best;
  }

  return {
    name: 'neon:marginal_' + arg,
    stats: () => ({
      extracted: prizes ? prizes.filter(k => k.extracted).length : 0,
      extractedScrap: prizes ? prizes.filter(k => k.extracted && k.kind === 'scrap').length : 0,
      extractedCousins: prizes ? prizes.filter(k => k.extracted && k.kind === 'cousin').length : 0,
      totalPrizes: prizes ? prizes.length : 0,
      escapedCount,
      roleSwaps,
      prizes,
    }),
    act(w, team) {
      initPrizes(w, team);
      spawnDeadCousinPrizes(w);
      tickPrizes(w);
      const livePrizes = prizes.filter(k => k.alive);

      for (const s of team) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        if (m.rope && !w.tethers.includes(m.rope)) m.rope = null;
        const p = perceive(w, s);

        if (!isControl && w.t >= m.nextDecide) {
          decideAction(w, s, team, livePrizes, p);
          m.nextDecide = w.t + 0.36;
        }

        // Escape off-map once a ship decides 'home' (or after finishing a haul past the rim)
        const rOrigin = Math.hypot(s.x, s.y);
        if (!isControl && m.choice.kind === 'home' && rOrigin >= EXTRACT_R + 4) {
          s._escaped = true;
          s.alive = false;
          escapedCount++;
          w.events.push({ t: w.t, e: 'escape', id: s.id });
          continue;
        }

        // Execute the chosen physical action
        if (!isControl && m.choice.kind === 'home') {
          const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
          const [ax, ay] = rockSlide(w, s, (s.x - p.x) / dp + 0.55 * s.x / (rOrigin || 1), (s.y - p.y) / dp + 0.55 * s.y / (rOrigin || 1));
          driveSprint(s, ax, ay);
          continue;
        }

        if (!isControl && m.choice.kind === 'haul') {
          const targetObj = livePrizes.find(k => k.id === m.choice.prizeId);
          if (!targetObj) { m.nextDecide = 0; continue; }
          const myTow = w.tethers.find(r => r.a === s && r.b === targetObj);
          if (myTow) {
            // Haul outward away from player & toward extraction rim (posture debt: nose points outward!)
            const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
            const [ax, ay] = rockSlide(w, s, 0.78 * s.x / (rOrigin || 1) + 0.42 * (s.x - p.x) / dp, 0.78 * s.y / (rOrigin || 1) + 0.42 * (s.y - p.y) / dp);
            driveSprint(s, ax, ay);
          } else if (dist(s, targetObj) < 9.5 && m.hCd <= 0) {
            tether(w, s, targetObj, { len: 6.8, reel: 0.3, min: 5, snap: 12, seconds: 25 });
            m.hCd = 2.5;
          } else {
            // Approach prize; if hero sits directly between ship and prize (e.g. behind_hero layout), curve slightly around hero!
            let gx = targetObj.x - s.x, gy = targetObj.y - s.y;
            const dT = Math.hypot(gx, gy) || 1;
            gx /= dT; gy /= dT;
            const hx = p.x - s.x, hy = p.y - s.y, dH = Math.hypot(hx, hy) || 1;
            const along = (hx * gx + hy * gy);
            if (along > 0 && along < dT && Math.abs(hx * gy - hy * gx) < 16) {
              const side = (hx * gy - hy * gx) >= 0 ? -1 : 1;
              gx += (-gy) * side * 0.85;
              gy += gx * side * 0.85;
            }
            const [ax, ay] = rockSlide(w, s, gx, gy);
            driveSprint(s, ax, ay);
          }
          continue;
        }

        // 'screen' | 'hunt_hero' | control ('fight'): MPC fighter + dodgeable slip-harpoon
        const activeTow = !isControl ? w.tethers.find(r => r.b.rank === 'salvage') : null;
        const protectObj = activeTow?.b ?? (!isControl ? livePrizes[0] : null);
        const dHero = dist(s, p);

        if (m.flying && (m.flying.t -= DT) <= 0) {
          const f = m.flying; m.flying = null;
          if (Math.hypot(w.hero.x - f.x, w.hero.y - f.y) < 3.2 && clearLine(w, s, w.hero)) {
            m.rope = tether(w, s, w.hero, { seconds: 10, reel: 1.5, min: 8, slip: 1.1 });
          }
        }
        if (!m.rope && !m.flying && m.hCd <= 0 && s.seesFoe && dHero < 22 && dHero > 5 && (!protectObj || dist(p, protectObj) < 40)) {
          const ft = dHero / 55;
          m.flying = { t: ft, x: p.x + p.vx * ft, y: p.y + p.vy * ft };
          m.hCd = 7.0;
        }

        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 38);
          const mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
            const rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
            let J = 2.0 * ((r - 17) / 8) ** 2;
            if (protectObj && m.choice.kind === 'screen') {
              const gx = ex * 0.6 + protectObj.x * 0.4, gy = ey * 0.6 + protectObj.y * 0.4;
              J += 1.8 * (Math.hypot(q.x - gx, q.y - gy) / 14) ** 2;
            }
            const a = Math.atan2(ry, rx);
            for (const o of mates) {
              const gp = o.path[Math.min(k, o.path.length - 1)];
              const da = wrap(a - Math.atan2(gp.y - ey, gp.x - ex)) / 0.8;
              J += 2.2 * Math.exp(-0.5 * da * da);
            }
            const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
            J += 2.0 * clamp((40 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off);
            return J + safety(q, k, s, rocks, mates);
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        gunner(w, s);
      }
    },
    // Always drawn (Lead's new play.html hook!): player always sees the extraction rim, scrap wrecks & dead cousin hulls!
    scene(ctx, w, { X, Y, s }) {
      if (isControl || !prizes) return;
      ctx.save();
      ctx.strokeStyle = 'rgba(242,204,96,0.28)';
      ctx.lineWidth = 1.5;
      ctx.setLineDash([7, 7]);
      ctx.beginPath();
      ctx.arc(X(0), Y(0), EXTRACT_R * s, 0, Math.PI * 2);
      ctx.stroke();
      ctx.setLineDash([]);
      for (const k of prizes) {
        if (!k.alive) continue;
        const isCousin = k.kind === 'cousin';
        ctx.fillStyle = isCousin ? '#c9a3ff' : '#f2cc60';
        ctx.strokeStyle = '#0b0e14';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        if (isCousin) {
          ctx.arc(X(k.x), Y(k.y), k.d.radius * s, 0, Math.PI * 2);
        } else {
          const rr = k.d.radius * s;
          ctx.moveTo(X(k.x), Y(k.y) - rr);
          ctx.lineTo(X(k.x) + rr, Y(k.y));
          ctx.lineTo(X(k.x), Y(k.y) + rr);
          ctx.lineTo(X(k.x) - rr, Y(k.y));
          ctx.closePath();
        }
        ctx.fill(); ctx.stroke();
        ctx.fillStyle = isCousin ? '#c9a3ff' : '#f2cc60';
        ctx.font = '10px monospace';
        ctx.fillText(isCousin ? 'COUSIN HULL' : 'SCRAP', X(k.x) + 10, Y(k.y) + 3);
      }
      ctx.restore();
    },
    // Shown on Tab: each ship's live marginal ΔValue and spontaneously chosen action!
    draw(ctx, w, { X, Y }) {
      ctx.save();
      ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id);
        if (!m || !sh.alive) continue;
        const col = m.choice.kind === 'haul' ? '#7ee787' : m.choice.kind === 'home' ? '#8b949e' : '#ffd27f';
        ctx.fillStyle = col;
        ctx.fillText(`${m.choice.kind} (Δ${m.choice.delta.toFixed(2)})`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
