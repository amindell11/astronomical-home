// Quick dev check of scrap_snag vs controls on restored R6 default (homeSafe: false, 640001..640016, n=16, NEVER SCORED)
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
const HANDS_EASY = { see: 0.3, wander: 12, start: 24, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function pickScrapSnag(w, h, cursor, hulls, widePad = 5.5) {
  const dx = cursor.x - h.x, dy = cursor.y - h.y, L = Math.hypot(dx, dy) || 1;
  const nx = dx / L, ny = dy / L;
  let best = null, bestScore = Infinity;
  const cands = [...hulls, ...w.ships.filter(s => s !== h && s.alive && s.side !== 0)];
  for (const b of cands) {
    if (!b.alive) continue;
    const isWelded = (b.welds?.length ?? 0) > 0;
    const isSalvage = b.rank === 'salvage';
    const pad = isWelded ? widePad : 1.6;
    const pts = [{ x: b.x, y: b.y, r: b.d?.radius ?? 1.2 }];
    if (isWelded) for (const wld of b.welds) { const wp = weldWorldPos(b, wld); pts.push({ x: wp.x, y: wp.y, r: wld.r }); }
    for (const pt of pts) {
      const bx = pt.x - h.x, by = pt.y - h.y, d = Math.hypot(bx, by);
      if (d > TRAWL.range || d < 1e-3) continue;
      const along = bx * nx + by * ny;
      if (along <= 0) continue;
      const perp = Math.abs(bx * ny - by * nx);
      if (perp > pt.r + pad) continue;
      if (!clearLine(w, h, b)) continue;
      const sc = perp * 2.5 + d * 0.25 + (isWelded ? -3 : (isSalvage ? -2 : 0));
      if (sc < bestScore) { bestScore = sc; best = b; }
    }
  }
  return best;
}

function runArm(seeds, { mode, doRip, hands = HANDS_TYP }) {
  let a90 = 0, hooks = 0, misses = 0, rips = 0, totK = 0;
  const ts = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoal('shoal', { homeSafe: false, allowRip: doRip });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0;
    while (w.t < 90 && h.alive) {
      more(); basePilot.act(w, h);
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      const F = foes(w);
      let tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
      if (!tgt && mode === 'easy_spin') tgt = F.slice().sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
      let curAim = tgt ? { x: tgt.x, y: tgt.y } : null;
      if (tgt) {
        let hist = seenMap.get(tgt.id); if (!hist) { hist = []; seenMap.set(tgt.id, hist); }
        hist.push({ t: w.t, x: tgt.x, y: tgt.y, vx: tgt.vx, vy: tgt.vy });
        while (hist.length > 1 && w.t - hist[1].t >= hands.see) hist.shift();
        const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = hands.start + (hands.wander - hands.start) * Math.min(1, hOn / hands.tighten);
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
        } else if (tgt && ammo > 0 && dist(h, tgt) < 30 && clearLine(w, h, tgt) && (w.t - hookT) > 1.5) {
          hooks++; ammo--; hookT = w.t;
          const liveH = b.stats().hulls.filter(c => c.alive);
          const hit = mode === 'scrap_snag' ? pickScrapSnag(w, h, curAim, liveH, 5.5)
            : pickTrawlTarget(w, h, curAim, liveH, (mode === 'easy_spin' || mode === 'easy_rip') ? 5.5 : 1.6);
          if (hit) trawlHook(w, h, hit); else misses++;
        }
      }
      b.act(w, F); step(w);
      for (; e0 < w.events.length; e0++) if (w.events[e0].e === 'rip_plate') rips++;
    }
    if (h.alive) a90++;
    ts.push(w.t);
    totK += w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
  }
  const n = seeds.length;
  return { a90: pct(a90, n), medT: median(ts), k: +(totK / n).toFixed(2), hks: +(hooks / n).toFixed(2), miss: hooks ? +(100 * misses / hooks).toFixed(1) : 0, rips: +(rips / n).toFixed(2) };
}

console.log('=== DEV Q2 on Restored R6 Default (homeSafe:false, 640001..640016, n=16) ===');
for (const [label, opt] of [
  ['R6_guns',       { mode: 'guns',       doRip: false }],
  ['R6_rip_base',   { mode: 'base',       doRip: true }],
  ['R6_scrap_snag', { mode: 'scrap_snag', doRip: true }],
  ['R6_easy_spin',  { mode: 'easy_spin',  doRip: false }],
  ['R6_easy_rip',   { mode: 'easy_rip',   doRip: true }],
  ['R6_easy_guns',  { mode: 'guns',       doRip: false, hands: HANDS_EASY }],
]) {
  const r = runArm(SEEDS, opt);
  console.log(`${label.padEnd(15)} a90=${String(r.a90).padStart(5)}% medT=${String(r.medT).padStart(5)}s k=${r.k} hks=${r.hks} miss=${r.miss}% rips=${r.rips}`);
}
