// Thin shared-world adapter for Shoal (Round 6 two-faction / one-hull scenes).
// Same single expected-hulls potential H(q) as neon/brains/shoal.mjs (with helpGoodwill deleted),
// except petri/core.mjs step(w) owns 100% of physics, collisions, and tether forces on world-owned hulls (e.g. w.prize).
// Never mutates world-owned hull positions/defs, respects arbitrary team side (e.g. side === 3),
// and evaluates pile containment purely from live geometry (dist(c, pile) <= pile.r - 0.8).
import {
  DT, GUNS, makePlanner, safety, perceive, gunner, tether, rocksNear,
  dist, headingOf, aimYaw, clamp, nose, wrap, clearLine, lead
} from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos, tickBoltedGun, WELD_SLOTS } from './scrap_weld.mjs';

const MASS_UNIT = 215;
const THREAT_LAMBDA = 0.38;
const BASE_DECAY = 0.30;
const HULL_VAL_SCALE = 3.8;
const PILE_R = 10.5;

function hullValue(c) {
  if (typeof c.value === 'number') return c.value;
  if (!c.armed) return 0.92;
  const g = c.gunName ? GUNS[c.gunName] : c.gun;
  return 1.0 + (g ? Math.max(0, (g.range - 30) / 28) : 0);
}

export default function shoalShared({
  pile = null,
  hulls = null,
  holdFire = false,
  noWant = false,
  allowBank = false,
  pileRadius = PILE_R,
} = {}) {
  let resolvedPile = null;
  const minds = new Map();
  const knownTeamIds = new Set();
  const extraArmed = [];
  let packHarm = 0, seenEvents = 0;
  const harmBy = new Map();
  let lastHostility = 0;
  let weldsCompleted = 0;
  let bankedHulls = 0;
  let bankedShips = 0;

  const getMind = (s) => {
    let m = minds.get(s.id);
    if (!m) {
      m = {
        planHero: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        planFree: makePlanner({ samples: 24, steps: 10, dt: 0.17, knots: 3 }),
        out: { thrust: 0, strafe: 0 },
        path: null,
        noseFree: false,
        freeAimPoint: null,
        hCd: 0,
        dropTimer: 0,
      };
      minds.set(s.id, m);
    }
    return m;
  };

  function getPile(w, team) {
    if (typeof pile === 'function') {
      const p = pile(w);
      if (p) return { x: p.x, y: p.y, r: p.r ?? pileRadius };
    } else if (pile) {
      return { x: pile.x, y: pile.y, r: pile.r ?? pileRadius };
    }
    if (resolvedPile) return resolvedPile;
    if (!team.length) return { x: 45, y: 0, r: pileRadius };
    let mx = 0, my = 0;
    for (const s of team) { mx += s.x; my += s.y; }
    mx /= team.length; my /= team.length;
    resolvedPile = { x: mx, y: my, r: pileRadius };
    return resolvedPile;
  }

  function getTargetHulls(w) {
    if (noWant) return [];
    let list;
    if (typeof hulls === 'function') list = hulls(w) ?? [];
    else if (Array.isArray(hulls)) list = hulls;
    else if (w.prize) list = [w.prize];
    else list = w.ships.filter(s => s.alive && s.side === 2 && (s.ward || s.rank === 'salvage'));
    const out = [];
    for (const c of list) if (c && c.alive) out.push(c);
    for (const c of extraArmed) if (c && c.alive) out.push(c);
    return out;
  }

  function effectiveRange(s) {
    let r = s.gun.range;
    if (s.welds) for (const wld of s.welds) if (wld.enableGun && wld.gun.range > r) r = wld.gun.range;
    return r;
  }

  function firePressureAt(q, ex, ey, effRange = 30) {
    const rH = Math.hypot(q.x - ex, q.y - ey);
    if (rH > effRange * 1.15) return 0;
    const optR = Math.min(34, effRange * 0.56);
    const sigR = Math.max(10, effRange * 0.35);
    return 0.72 * Math.exp(-0.5 * ((rH - optR) / sigR) ** 2) + 0.25 * Math.exp(-rH / 65);
  }

  function makeCost(w, s, m, p, rocks, wrecks, mates, activeHulls, myTowHull, host, P, targetAlive) {
    const myMass = s.d.mass / MASS_UNIT;
    const hpFrac = clamp((s.hull + s.shield) / (s.d.hull + s.d.shield), 0.05, 1);
    const vuln = 1.65 - 0.9 * hpFrac;
    const nWelds = s.welds?.length ?? 0;
    const slotsOpen = nWelds < WELD_SLOTS.length;
    const effRange = effectiveRange(s);
    const frontShieldCover = nWelds > 0 ? Math.min(0.65, 0.35 + 0.15 * (nWelds - 1)) : 0;
    const heroAlive = targetAlive && !holdFire;
    const wreckObs = wrecks.map(c => ({ x: c.x, y: c.y, r: c.d.radius, src: c, mate: mates.find(om => om.towHull === c) ?? null }));
    const obs = [...rocks, ...wreckObs];

    return (q, k, t) => {
      for (const wr of wreckObs) {
        if (wr.mate) {
          const gp = wr.mate.path[Math.min(k, wr.mate.path.length - 1)];
          wr.x = wr.src.x + (gp.x - wr.mate.x) * 0.78;
          wr.y = wr.src.y + (gp.y - wr.mate.y) * 0.78;
        } else {
          wr.x = wr.src.x + wr.src.vx * t * 0.8;
          wr.y = wr.src.y + wr.src.vy * t * 0.8;
        }
      }
      const ex = heroAlive ? p.x + p.vx * t * 0.6 : 1e6;
      const ey = heroAlive ? p.y + p.vy * t * 0.6 : 1e6;
      const rx = q.x - ex, ry = q.y - ey, rH = Math.hypot(rx, ry);
      const myFire = heroAlive ? firePressureAt(q, ex, ey, effRange) : 0;
      const activeFire = m.noseFree ? 0 : myFire;

      let mateFireSum = 0;
      for (const om of mates) {
        if (om.noseFree) continue;
        const gp = om.path[Math.min(k, om.path.length - 1)];
        mateFireSum += firePressureAt(gp, ex, ey, om.effRange);
      }

      let eLoose = 0;
      let bestLooseP = 0;
      for (const c of activeHulls) {
        const towedByMe = myTowHull === c;
        const mateHauler = mates.find(om => om.towHull === c);
        const canTake = !myTowHull && (!c.armed || slotsOpen);
        const val = hullValue(c);

        let cx = c.x + c.vx * t * 0.55;
        let cy = c.y + c.vy * t * 0.55;
        if (towedByMe) {
          const dx = q.x - s.x, dy = q.y - s.y;
          cx = c.x + dx * 0.78;
          cy = c.y + dy * 0.78;
        } else if (mateHauler) {
          const gp = mateHauler.path[Math.min(k, mateHauler.path.length - 1)];
          cx = c.x + (gp.x - mateHauler.x) * 0.78;
          cy = c.y + (gp.y - mateHauler.y) * 0.78;
        }

        const dHeroC = heroAlive ? Math.hypot(cx - ex, cy - ey) : 999;
        let dHaul = Math.max(0, Math.hypot(cx - P.x, cy - P.y) - (P.r - 1.8));
        if (c.armed && heroAlive) {
          dHaul = Math.max(0, 32 - dHeroC);
        }

        let tReach = 0;
        if (towedByMe) {
          const ax = P.x - cx, ay = P.y - cy, aL = Math.hypot(ax, ay) || 1;
          const qx = q.x - cx, qy = q.y - cy, qL = Math.hypot(qx, qy) || 1;
          tReach = 0.28 * (1 - (ax * qx + ay * qy) / (aL * qL));
        } else if (mateHauler) {
          tReach = 0;
        } else {
          const tau = 4.5;
          let expSum = canTake ? Math.exp(-Math.hypot(q.x - cx, q.y - cy) / tau) : 0;
          for (const om of mates) {
            if (om.towing || (c.armed && !om.slotsOpen)) continue;
            const gp = om.path[Math.min(k, om.path.length - 1)];
            expSum += Math.exp(-Math.hypot(gp.x - cx, gp.y - cy) / tau);
          }
          const dSoftMin = expSum > 1e-12 ? Math.max(0, -tau * Math.log(expSum)) : 60;
          tReach = dSoftMin / 25;
        }

        const tTotal = tReach + dHaul / 15;
        let interpose = 1.0, escortBonus = 0;
        if (!towedByMe && heroAlive) {
          const hx = cx - ex, hy = cy - ey, hL = Math.hypot(hx, hy) || 1e-6;
          const proj = clamp(((q.x - ex) * hx + (q.y - ey) * hy) / (hL * hL), 0, 1);
          const perp = Math.hypot(q.x - (ex + hx * proj), q.y - (ey + hy * proj));
          interpose = 1.0 + 0.75 * Math.exp(-perp / 14);
          const sx = ex + 0.65 * hx, sy = ey + 0.65 * hy;
          escortBonus = 0.85 * Math.exp(-Math.hypot(q.x - sx, q.y - sy) / 14);
        }
        const totalScreen = mateFireSum + activeFire * interpose + escortBonus;
        const lambdaC = host * THREAT_LAMBDA * Math.exp(-dHeroC / 28) / (1 + 1.65 * totalScreen);
        const pSecure = Math.exp(-lambdaC * tTotal);
        const pDeliver = Math.exp(-(BASE_DECAY + lambdaC) * tTotal);
        eLoose += val * HULL_VAL_SCALE * pDeliver;
        if (c.armed && slotsOpen && !mateHauler) bestLooseP = Math.max(bestLooseP, pSecure);
      }

      const dHeroPile = heroAlive ? Math.hypot(ex - P.x, ey - P.y) : 0;
      const heroHullVal = 2.8 * Math.exp(-Math.max(0, dHeroPile - 45) / 120);
      const pKillHero = heroAlive ? (1 - Math.exp(-0.58 * (mateFireSum + myFire))) : 0;
      const eHero = host * heroHullVal * pKillHero;

      const noseOff = heroAlive ? Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.48 : 3;
      const inNose = heroAlive ? Math.exp(-0.5 * noseOff * noseOff) : 0;
      const lambdaSelf = host * THREAT_LAMBDA * (0.12 + 0.88 * inNose) * Math.exp(-rH / 16) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
      const eSelf = Math.min(1.6, myMass) * Math.exp(-lambdaSelf * 0.9);

      let eBank = 0;
      if (allowBank && nWelds > 0 && !myTowHull) {
        const carriedVal = s.welds.reduce((a, x) => a + (x.value ?? 1.0), 0);
        const pMore = slotsOpen ? clamp(hpFrac * Math.max(bestLooseP, host * pKillHero * 1.45), 0, 1) : 0;
        const bankAdvantage = Math.max(0, carriedVal - (slotsOpen ? (carriedVal + 1.0) * pMore : 0));
        const dPile = Math.hypot(q.x - P.x, q.y - P.y);
        const progPile = Math.exp(-dPile / 110);
        const lambdaHome = host * THREAT_LAMBDA * (0.15 + 0.85 * inNose) * Math.exp(-rH / 48) * vuln * (1 - frontShieldCover) / (1 + 0.4 * mateFireSum);
        eBank = bankAdvantage * HULL_VAL_SCALE * progPile * Math.exp(-lambdaHome * 1.2);
      }

      let eIdlePile = 0;
      if (!activeHulls.length) {
        const dP = Math.hypot(q.x - P.x, q.y - P.y);
        eIdlePile = (1 - host) * 0.65 * Math.exp(-Math.max(0, dP - 14) / 22);
      }

      const H = eLoose + eHero + eSelf + eBank + eIdlePile;
      return -6.0 * H + safety(q, k, s, obs, mates);
    };
  }

  return {
    name: 'shoal:shared',
    stats: () => ({
      pile: resolvedPile ?? (typeof pile === 'object' ? pile : null),
      hostility: +lastHostility.toFixed(3),
      packHarm: +packHarm.toFixed(1),
      weldsCompleted,
      bankedHulls,
      bankedShips,
    }),

    harm: id => harmBy.get(id) ?? 0,

    act(w, team) {
      const activeTeam = team.filter(s => s.alive);
      for (const s of team) knownTeamIds.add(s.id);
      const P = getPile(w, activeTeam);
      resolvedPile = P;
      const targetHulls = getTargetHulls(w);

      // Update sight for non-side-1 teams (petri/core.mjs step(w) only populates seesFoe/seen for side === 1).
      if (!w.contacts && w.hero?.alive) {
        for (const s of activeTeam) if (s.side !== 1) {
          if ((w.tick + s.id) % 5 === 0) s.seesFoe = !w.hero.cloaked && dist(s, w.hero) < 70 && clearLine(w, s, w.hero);
          if (s.seesFoe) s.seen.push({ t: w.t, x: w.hero.x, y: w.hero.y, vx: w.hero.vx, vy: w.hero.vy, yaw: w.hero.yaw, yawRate: w.hero.yawRate });
        }
      }

      // Per-attacker blame from hits on Shoal only (ignores rocks, wrecks, and shots on other factions).
      for (const [id, v] of harmBy) {
        const nv = v * Math.exp(-DT / 16);
        if (nv < 0.05) harmBy.delete(id); else harmBy.set(id, nv);
      }
      for (; seenEvents < w.events.length; seenEvents++) {
        const e = w.events[seenEvents];
        if (holdFire || e.e !== 'hit' || e.by < 0 || !knownTeamIds.has(e.id) || knownTeamIds.has(e.by)) continue;
        const byShip = w.ships.find(q => q.id === e.by);
        if (byShip && (byShip.side === 2 || byShip.rank === 'salvage' || byShip.fixture)) continue;
        harmBy.set(e.by, (harmBy.get(e.by) ?? 0) + e.dmg);
      }
      packHarm = harmBy.get(w.hero?.id ?? -1) ?? 0;

      const hostOf = (q) => {
        if (holdFire || !q || q.alive === false || q.cloaked) return 0;
        const hHarm = harmBy.get(q.id) ?? 0;
        const intrusion = Math.exp(-Math.max(0, dist(q, P) - P.r) / 4.2);
        let theft = 0;
        const hTow = w.tethers.find(r => r.a.id === q.id && targetHulls.includes(r.b));
        if (hTow) {
          const b = hTow.b;
          const px = P.x - b.x, py = P.y - b.y, pL = Math.hypot(px, py) || 1;
          const vToward = (b.vx * px + b.vy * py) / pL;
          if (vToward < -1.5 || (dist(b, P) > P.r + 12 && vToward < 1.0)) theft = 0.95;
        }
        return clamp(hHarm / 22 + theft + 0.95 * intrusion, 0, 1);
      };
      const globalHost = hostOf(w.hero);
      lastHostility = globalHost;

      // Active hulls: any hull outside the pile (live geometry, no sticky sorted flag!)
      const activeHulls = targetHulls.filter(c => c.armed || dist(c, P) > P.r - 0.8);

      for (const s of activeTeam) {
        const m = getMind(s);
        m.hCd = Math.max(0, m.hCd - DT);
        let sHost = globalHost;
        let sTargetAlive = !!(w.hero?.alive && !w.hero.cloaked);
        if (typeof w.contacts === 'function') {
          const cs = w.contacts(s).filter(q => q.visible || (w.t - q.t < 1.5));
          let bestC = null, bestKey = -1, bestH = -1, bestD = Infinity;
          for (const q of cs) {
            const hq = hostOf(q);
            const key = (hq > 0.28 ? 2 : 0) + (q.visible ? 1 : 0);
            const dq = dist(s, q);
            if (key > bestKey || (key === bestKey && hq > bestH + 1e-4) || (key === bestKey && Math.abs(hq - bestH) <= 1e-4 && dq < bestD)) {
              bestC = q; bestKey = key; bestH = hq; bestD = dq;
            }
          }
          if (bestC) {
            sHost = bestH;
            sTargetAlive = true;
            s.known = { t: bestC.sample.t, x: bestC.sample.x, y: bestC.sample.y, vx: bestC.sample.vx, vy: bestC.sample.vy, yaw: bestC.sample.yaw, yawRate: bestC.sample.yawRate };
            s.seesFoe = !!bestC.visible;
          } else {
            sHost = 0;
            sTargetAlive = false;
            s.seesFoe = false;
          }
        }
        const p = perceive(w, s);

        let myTow = w.tethers.find(r => r.a === s && targetHulls.includes(r.b)) ?? null;
        if (myTow) {
          const c = myTow.b;
          if (!c.armed && dist(c, P) <= P.r - 1.2) {
            w.tethers = w.tethers.filter(r => r !== myTow);
            myTow = null;
          }
        }
        if (!myTow && m.hCd <= 0 && activeHulls.length) {
          const best = activeHulls
            .filter(c => {
              if (w.tethers.some(r => r.b === c && activeTeam.includes(r.a))) return false;
              const d = dist(s, c);
              return d < 11.5 && clearLine(w, s, c);
            })
            .sort((a, b) => dist(s, a) - dist(s, b))[0];
          if (best) {
            const d0 = dist(s, best);
            myTow = tether(w, s, best, {
              len: Math.max(4.5, d0 - 0.5),
              min: 4.5,
              reel: 0.9,
              stiffness: 4200,
              damping: 1400,
              maxForce: 11000,
              snap: 14,
              seconds: 35,
            });
            m.hCd = 1.6;
          }
        }

        const myTowHull = myTow ? myTow.b : null;
        if ((w.tick + s.id) % 5 === 0 || !m.path) {
          const rocks = rocksNear(w, s, 40);
          const wrecks = w.ships.filter(o => o.alive && o.side === 2 && dist(s, o) < 40);
          const mates = [];
          for (const o of activeTeam) {
            if (o === s) continue;
            const om = minds.get(o.id);
            if (!om?.path) continue;
            const oTow = w.tethers.find(r => r.a === o && targetHulls.includes(r.b));
            mates.push({
              x: o.x, y: o.y,
              path: om.path,
              towing: !!oTow,
              towHull: oTow ? oTow.b : null,
              noseFree: om.noseFree,
              slotsOpen: (o.welds?.length ?? 0) < WELD_SLOTS.length,
              effRange: effectiveRange(o),
            });
          }

          let freePt = null;
          if (myTowHull) {
            freePt = { x: P.x, y: P.y };
          } else if (activeHulls.length) {
            const nearest = activeHulls.reduce((b, c) => !b || dist(s, c) < dist(s, b) ? c : b, null);
            if (nearest) freePt = { x: nearest.x, y: nearest.y };
          } else {
            freePt = { x: P.x, y: P.y };
          }
          m.freeAimPoint = freePt;

          const freeFace = (q) => freePt
            ? headingOf(freePt.x - q.x, freePt.y - q.y)
            : headingOf(q.vx || -Math.sin(q.yaw), q.vy || Math.cos(q.yaw));
          const heroFace = (q, t) => headingOf(p.x + p.vx * t * 0.6 - q.x, p.y + p.vy * t * 0.6 - q.y);

          m.noseFree = true;
          const cFree = makeCost(w, s, m, p, rocks, wrecks, mates, activeHulls, myTowHull, sHost, P, sTargetAlive);
          const resFree = m.planFree.solve(w, s, cFree, freeFace);

          let win = resFree, useFree = true;
          if (!holdFire && sHost > 0.08 && sTargetAlive) {
            m.noseFree = false;
            const cHero = makeCost(w, s, m, p, rocks, wrecks, mates, activeHulls, myTowHull, sHost, P, sTargetAlive);
            const resHero = m.planHero.solve(w, s, cHero, heroFace);
            if (resHero.cost < resFree.cost) { win = resHero; useFree = false; }
          }
          m.noseFree = useFree;
          m.out = win;
          m.path = win.path;
        }

        s.cmd.thrust = m.out.thrust;
        s.cmd.strafe = m.out.strafe;
        const freeH = m.freeAimPoint
          ? headingOf(m.freeAimPoint.x - s.x, m.freeAimPoint.y - s.y)
          : headingOf(s.vx || -Math.sin(s.yaw), s.vy || Math.cos(s.yaw));

        if (holdFire || !sTargetAlive) {
          s.cmd.yaw = aimYaw(s, freeH);
          s.cmd.fire = false;
        } else if (!m.noseFree) {
          gunner(w, s, { hold: sHost <= 0.28 });
        } else {
          const L = lead(s, p, s.gun.speed);
          const heroH = headingOf(L.x - s.x, L.y - s.y);
          const stareW = clamp((62 - dist(s, p)) / 17, 0, 1) * clamp(1 - (p.age ?? 0) / 1.5, 0, 1);
          const wAim = Math.max(stareW * clamp(1 - (sHost - 0.15) / 0.25, 0, 1), clamp(1.35 * sHost, 0, 1) ** 2);
          const aimH = wrap(freeH + wAim * wrap(heroH - freeH));
          s.cmd.yaw = aimYaw(s, aimH);
          const D = dist(s, p), off = Math.abs(wrap(heroH - s.yaw));
          let ok = sHost > 0.28 && s.seesFoe && D < s.gun.range * 0.95 && off < Math.max(3 * Math.PI / 180, Math.atan(1.6 / D));
          if (ok) {
            const n = nose(s);
            for (const o of activeTeam) if (o !== s) {
              const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y;
              if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { ok = false; break; }
            }
          }
          s.cmd.fire = ok;
        }

        if (!holdFire && s.welds?.length && sTargetAlive && sHost > 0.28) {
          for (const wld of s.welds) tickBoltedGun(w, s, wld, p);
        }
      }
    },

    scene(ctx, w, { X, Y, s }) {
      const P = resolvedPile;
      if (!P) return;
      ctx.save();
      ctx.strokeStyle = 'rgba(255, 180, 84, 0.55)';
      ctx.fillStyle = 'rgba(255, 180, 84, 0.07)';
      ctx.lineWidth = 1.6;
      ctx.setLineDash([6, 5]);
      ctx.beginPath();
      ctx.arc(X(P.x), Y(P.y), P.r * s, 0, 6.283);
      ctx.fill();
      ctx.stroke();
      ctx.restore();
    },
  };
}
