// Round 8 Dev Probe 2 (DEV SEEDS ONLY 640001..640016, n=16, NEVER SCORED):
// (A) Lead's middling-hands watch-out: R6 (homeSafe:false) vs R7 default (homeSafe:true, rHome=48) on typical hands.
// (B) Fiction-grounded hook mechanics for typical hands vs easy_everywhere control.
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoal from '../brains/shoal.mjs';
import { TRAWL, trawlHook, trawlThrow, pickTrawlTarget } from '../r6/trawl_util.mjs';
import { weldWorldPos } from '../r6/weld_phys.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { pct, mean, median } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 640001 + i);
const RAD = Math.PI / 180;
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

// Segment-to-ray minimum distance check for snagging a stretched enemy tow rope (a -> b)
function rayHitsSegment(hx, hy, nx, ny, ax, ay, bx, by, maxR, pad) {
  // Sample 9 points along tow cable (fast, exact to <0.5 u on a 6-10 u rope)
  let bestD = Infinity, bestPerp = Infinity;
  for (let i = 0; i <= 8; i++) {
    const f = i / 8, px = ax + (bx - ax) * f, py = ay + (by - ay) * f;
    const rx = px - hx, ry = py - hy, along = rx * nx + ry * ny;
    if (along <= 0 || along > maxR) continue;
    const perp = Math.abs(rx * ny - ry * nx);
    if (perp <= pad && perp < bestPerp) { bestPerp = perp; bestD = along; }
  }
  return bestPerp < Infinity ? { perp: bestPerp, d: bestD } : null;
}

// Fiction-grounded scrap/rope snag target picker:
//   - 'base'       : current narrow pad=1.6 host-center only
//   - 'rope_snag'  : current pad=1.6 on ships, PLUS ray hitting any enemy tow rope (or towed hull) snaps their tow & hooks the hull!
//   - 'scrap_snag' : welded carriers have wider physical snag geometry (catching any bolted plate + scrap grapple margin pad=5.5 on welded/towed scrap; bare ships stay 1.6!)
//   - 'rope_scrap' : BOTH rope_snag AND scrap_snag
//   - 'easy_all'   : CONTROL: pad=5.5 on EVERY ship/target (aiming simply got easier everywhere!)
function pickTargetMode(w, h, cursor, hulls, mode) {
  const dx = cursor.x - h.x, dy = cursor.y - h.y, L = Math.hypot(dx, dy) || 1;
  const nx = dx / L, ny = dy / L;
  if (mode === 'base') return { tgt: pickTrawlTarget(w, h, cursor, hulls, 1.6), cutRope: null };
  if (mode === 'easy_all') return { tgt: pickTrawlTarget(w, h, cursor, hulls, 5.5), cutRope: null };

  // 1. Check enemy tow cables (if rope_snag or rope_scrap)
  let best = null, bestScore = Infinity, cutRope = null;
  if (mode === 'rope_snag' || mode === 'rope_scrap') {
    for (const r of w.tethers) {
      if (r.a.side !== 1 || r.b.rank !== 'salvage' || !r.a.alive || !r.b.alive) continue;
      const hit = rayHitsSegment(h.x, h.y, nx, ny, r.a.x, r.a.y, r.b.x, r.b.y, TRAWL.range, 3.2);
      if (hit && clearLine(w, h, r.b)) {
        const sc = hit.perp * 2.0 + hit.d * 0.2 - 4;
        if (sc < bestScore) { bestScore = sc; best = r.b; cutRope = r; }
      }
    }
  }

  // 2. Check ships & loose hulls
  const cands = [...hulls, ...w.ships.filter(s => s !== h && s.alive && s.side !== 0)];
  for (const b of cands) {
    if (!b.alive) continue;
    const isWelded = (b.welds?.length ?? 0) > 0;
    const isSalvage = b.rank === 'salvage';
    const isTowedByFoe = isSalvage && w.tethers.some(r => r.a.side === 1 && r.b === b);
    const useWide = (mode === 'scrap_snag' || mode === 'rope_scrap') && (isWelded || isTowedByFoe);
    const pad = useWide ? 5.5 : ((mode === 'rope_snag' && isTowedByFoe) ? 4.0 : 1.6);

    // Check host center + (for welded) each bolted plate world pos
    const pts = [{ x: b.x, y: b.y, r: b.d?.radius ?? 1.2 }];
    if (isWelded && (mode === 'scrap_snag' || mode === 'rope_scrap')) {
      for (const wld of b.welds) { const wp = weldWorldPos(b, wld); pts.push({ x: wp.x, y: wp.y, r: wld.r }); }
    }
    for (const pt of pts) {
      const bx = pt.x - h.x, by = pt.y - h.y, d = Math.hypot(bx, by);
      if (d > TRAWL.range || d < 1e-3) continue;
      const along = bx * nx + by * ny;
      if (along <= 0) continue;
      const perp = Math.abs(bx * ny - by * nx);
      if (perp > pt.r + pad) continue;
      if (!clearLine(w, h, b)) continue;
      const sc = perp * 2.5 + d * 0.25 + (isWelded ? -3 : (isSalvage ? -2 : 0));
      if (sc < bestScore) {
        bestScore = sc; best = b;
        cutRope = isTowedByFoe ? (w.tethers.find(r => r.a.side === 1 && r.b === b) ?? null) : null;
      }
    }
  }
  return { tgt: best, cutRope };
}

function runTyp(seeds, { homeSafe, mode, doRip, aimHauler = false }) {
  let a90 = 0, w1 = 0, w2 = 0, w3 = 0, hooks = 0, misses = 0, rips = 0, snags = 0, totK = 0;
  const ts = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoal('shoal', { homeSafe, allowRip: doRip });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: HANDS_TYP, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, maxW = 0;

    while (w.t < 90 && h.alive) {
      more(); basePilot.act(w, h);
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      const F = foes(w);
      for (const s of F) maxW = Math.max(maxW, s.welds?.length ?? 0);

      // Target: nearest welded carrier, OR if aimHauler, also active enemy tow cables (midpoint)
      let tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
      let aimPt = tgt;
      if (!tgt && aimHauler) {
        const tow = w.tethers.filter(r => r.a.side === 1 && r.b.rank === 'salvage' && r.b.armed && r.a.alive && r.b.alive)
          .sort((a, q) => dist(h, a.b) - dist(h, q.b))[0];
        if (tow) { tgt = tow.b; aimPt = { id: tow.b.id, x: (tow.a.x + tow.b.x) / 2, y: (tow.a.y + tow.b.y) / 2, vx: tow.b.vx, vy: tow.b.vy }; }
      }
      if (!tgt && mode === 'easy_all' && !doRip) {
        // Control: easy_all spin also hooks bare nearest ships if no welded target!
        tgt = F.slice().sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
        aimPt = tgt;
      }

      let curAim = aimPt ? { x: aimPt.x, y: aimPt.y } : null;
      if (aimPt) {
        let hist = seenMap.get(aimPt.id); if (!hist) { hist = []; seenMap.set(aimPt.id, hist); }
        hist.push({ t: w.t, x: aimPt.x, y: aimPt.y, vx: aimPt.vx, vy: aimPt.vy });
        while (hist.length > 1 && w.t - hist[1].t >= HANDS_TYP.see) hist.shift();
        const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = HANDS_TYP.start + (HANDS_TYP.wander - HANDS_TYP.start) * Math.min(1, hOn / HANDS_TYP.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP };
      } else hOn = Math.max(0, hOn - 0.04);

      if (mode !== 'guns') {
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
        if (myTow) {
          if (w.t - hookT >= 0.45) {
            const tb = myTow.b, bn = nose(tb);
            const throwCur = { x: tb.x + bn.y * 40, y: tb.y - bn.x * 40 };
            if (doRip && tb.welds?.length) b.press(throwCur);
            else trawlThrow(w, myTow, throwCur);
          }
        } else if (aimPt && ammo > 0 && dist(h, aimPt) < 30 && clearLine(w, h, tgt) && (w.t - hookT) > 1.5) {
          hooks++; ammo--; hookT = w.t;
          const liveH = b.stats().hulls.filter(c => c.alive);
          const { tgt: hit, cutRope } = pickTargetMode(w, h, curAim, liveH, mode);
          if (hit) {
            if (cutRope) { w.tethers = w.tethers.filter(r => r !== cutRope); snags++; }
            trawlHook(w, h, hit);
          } else misses++;
        }
      }
      b.act(w, F); step(w);
      for (; e0 < w.events.length; e0++) if (w.events[e0].e === 'rip_plate') rips++;
    }
    if (h.alive) a90++;
    if (maxW >= 1) w1++; if (maxW >= 2) w2++; if (maxW >= 3) w3++;
    ts.push(w.t);
    totK += w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
  }
  const n = seeds.length;
  return {
    a90Pct: pct(a90, n), medT: median(ts), meanT: mean(ts),
    w1: pct(w1, n), w2: pct(w2, n), w3: pct(w3, n),
    k: +(totK / n).toFixed(2), hooks: +(hooks / n).toFixed(2),
    missPct: hooks ? +(100 * misses / hooks).toFixed(1) : 0,
    rips: +(rips / n).toFixed(2), snags: +(snags / n).toFixed(2),
  };
}

console.log('=== DEV PROBE Q2: Typical Hands Watch-Out & Hook Mechanics (640001..640016, n=16) ===');
for (const [label, opt] of [
  ['R6_guns',       { homeSafe: false, mode: 'guns',       doRip: false }],
  ['R7_guns',       { homeSafe: true,  mode: 'guns',       doRip: false }],
  ['R7_rip_base',   { homeSafe: true,  mode: 'base',       doRip: true }],
  ['R7_rope_snag',  { homeSafe: true,  mode: 'rope_snag',  doRip: true, aimHauler: true }],
  ['R7_scrap_snag', { homeSafe: true,  mode: 'scrap_snag', doRip: true }],
  ['R7_rope+scrap', { homeSafe: true,  mode: 'rope_scrap', doRip: true, aimHauler: true }],
  ['R7_easy_spin',  { homeSafe: true,  mode: 'easy_all',   doRip: false }],
  ['R7_easy_rip',   { homeSafe: true,  mode: 'easy_all',   doRip: true }],
]) {
  const r = runTyp(SEEDS, opt);
  console.log(`${label.padEnd(15)} a90=${String(r.a90Pct).padStart(5)}% medT=${String(r.medT).padStart(5)}s meanT=${String(r.meanT).padStart(5)}s | 1/2/3w=${r.w1}/${r.w2}/${r.w3}% | k=${r.k} hks=${r.hooks} miss=${r.missPct}% rips=${r.rips} snags=${r.snags}`);
}
