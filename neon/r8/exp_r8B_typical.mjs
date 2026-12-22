// Round 8 Held-Out Block R8-B (fresh untouched seeds 642001..642048, n=48, friends=game, bump=game, heals=all, soft):
// Question 2: Helping typical middling players join in at 1 hull + fair "aiming got easier everywhere" controls,
// tested on BOTH restored R6 default (homeSafe: false) AND R7 boss option (homeSafe: true, rHome: 48).
// Usage: node exp_r8B_typical.mjs p1 | p2 | merge
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoal from '../brains/shoal.mjs';
import { TRAWL, trawlHook, trawlThrow, pickTrawlTarget } from '../r6/trawl_util.mjs';
import { weldWorldPos } from '../r6/weld_phys.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean, median } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 642001 + i);
const RAD = Math.PI / 180;
const HANDS_TYP  = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const HANDS_EASY = { see: 0.3, wander: 12, start: 24, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

// Fiction-grounded scrap grapple: bulky welded carriers (protruding dead hulls + no dodge thrusters on dead plates)
// catch within widePad (5.5 u) around carrier or bolted plates; bare nimble ships stay tight (1.6 u).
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

function runArm(seeds, { homeSafe, mode, doRip, hands = HANDS_TYP }) {
  let a90 = 0, w1 = 0, w2 = 0, w3 = 0, hooks = 0, misses = 0, rips = 0, totK = 0, totBlk = 0, farN = 0, totN = 0;
  const ts = [], hms = [], kms = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoal('shoal', { homeSafe, allowRip: doRip });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, hits = 0, maxW = 0;

    while (w.t < 90 && h.alive) {
      more(); basePilot.act(w, h);
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      const F = foes(w);
      for (const s of F) maxW = Math.max(maxW, s.welds?.length ?? 0);
      // Matched target selection across ALL harpoon arms: welded carriers ONLY (no unfair bare-ship hook spam!)
      const tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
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
          const hit = mode === 'scrap_snag'
            ? pickScrapSnag(w, h, curAim, liveH, 5.5)
            : pickTrawlTarget(w, h, curAim, liveH, (mode === 'easy_spin' || mode === 'easy_rip') ? 5.5 : 1.6);
          if (hit) trawlHook(w, h, hit); else misses++;
        }
      }
      b.act(w, F); step(w);
      if (w.tick % 5 === 0) { const F2 = foes(w); totN++; if (F2.length && F2.every(s => dist(s, h) > 60)) farN++; }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0) hits++;
        if (e.e === 'rip_plate') rips++;
      }
    }
    const mins = Math.max(0.05, w.t / 60);
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    if (h.alive) a90++;
    if (maxW >= 1) w1++; if (maxW >= 2) w2++; if (maxW >= 3) w3++;
    ts.push(w.t); hms.push(hits / mins); kms.push(k / mins);
    totK += k; totBlk += b.stats().shieldBlocks;
  }
  const n = seeds.length;
  return {
    n, a90, a90Pct: pct(a90, n), medT: median(ts), meanT: mean(ts),
    hm: mean(hms), km: mean(kms), k: +(totK / n).toFixed(2),
    w1Pct: pct(w1, n), w2Pct: pct(w2, n), w3Pct: pct(w3, n),
    hooks: +(hooks / n).toFixed(2), missPct: hooks ? +(100 * misses / hooks).toFixed(1) : 0,
    rips: +(rips / n).toFixed(2), blk: +(totBlk / n).toFixed(2),
    farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
  };
}

const ARMS_P1 = [
  ['R6_guns',       { homeSafe: false, mode: 'guns',       doRip: false }],
  ['R6_rip_base',   { homeSafe: false, mode: 'base',       doRip: true }],
  ['R6_scrap_snag', { homeSafe: false, mode: 'scrap_snag', doRip: true }],
  ['R6_easy_spin',  { homeSafe: false, mode: 'easy_spin',  doRip: false }],
  ['R6_easy_rip',   { homeSafe: false, mode: 'easy_rip',   doRip: true }],
  ['R6_easy_guns',  { homeSafe: false, mode: 'guns',       doRip: false, hands: HANDS_EASY }],
];
const ARMS_P2 = [
  ['R7_guns',       { homeSafe: true,  mode: 'guns',       doRip: false }],
  ['R7_rip_base',   { homeSafe: true,  mode: 'base',       doRip: true }],
  ['R7_scrap_snag', { homeSafe: true,  mode: 'scrap_snag', doRip: true }],
  ['R7_easy_spin',  { homeSafe: true,  mode: 'easy_spin',  doRip: false }],
  ['R7_easy_rip',   { homeSafe: true,  mode: 'easy_rip',   doRip: true }],
  ['R7_easy_guns',  { homeSafe: true,  mode: 'guns',       doRip: false, hands: HANDS_EASY }],
];

const part = process.argv[2] ?? 'p1';
if (part === 'p1' || part === 'p2') {
  const list = part === 'p1' ? ARMS_P1 : ARMS_P2;
  console.log(`=== Held-Out Block R8-B ${part} (642001..642048, n=48, typical hands, friends+bump+heals+soft) ===`);
  const out = {};
  for (const [name, opt] of list) {
    const r = runArm(SEEDS, opt);
    out[name] = r;
    console.log(`${name.padEnd(14)} a90=${String(r.a90Pct).padStart(5)}% (${r.a90}/48) medT=${String(r.medT).padStart(5)}s h/m=${r.hm} k/m=${r.km} | 1/2/3w=${r.w1Pct}/${r.w2Pct}/${r.w3Pct}% | hks=${r.hooks} miss=${r.missPct}% rips=${r.rips} blk=${r.blk} >60u=${r.farPct}%`);
  }
  fs.writeFileSync(new URL(`./blockR8B_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
  console.log(`Saved blockR8B_${part}.json`);
} else if (part === 'merge') {
  const p1 = JSON.parse(fs.readFileSync(new URL('./blockR8B_p1.json', import.meta.url), 'utf8'));
  const p2 = JSON.parse(fs.readFileSync(new URL('./blockR8B_p2.json', import.meta.url), 'utf8'));
  const arms = { ...p1, ...p2 };
  const ci = {
    R6_snag_vs_guns:     newcombe(arms.R6_scrap_snag.a90, 48, arms.R6_guns.a90, 48),
    R6_snag_vs_ripbase:  newcombe(arms.R6_scrap_snag.a90, 48, arms.R6_rip_base.a90, 48),
    R6_snag_vs_easyspin: newcombe(arms.R6_scrap_snag.a90, 48, arms.R6_easy_spin.a90, 48),
    R6_snag_vs_easyrip:  newcombe(arms.R6_scrap_snag.a90, 48, arms.R6_easy_rip.a90, 48),
    R6_snag_vs_easyguns: newcombe(arms.R6_scrap_snag.a90, 48, arms.R6_easy_guns.a90, 48),
    R7_snag_vs_guns:     newcombe(arms.R7_scrap_snag.a90, 48, arms.R7_guns.a90, 48),
    R7_snag_vs_ripbase:  newcombe(arms.R7_scrap_snag.a90, 48, arms.R7_rip_base.a90, 48),
    R7_snag_vs_easyspin: newcombe(arms.R7_scrap_snag.a90, 48, arms.R7_easy_spin.a90, 48),
    R7_snag_vs_easyrip:  newcombe(arms.R7_scrap_snag.a90, 48, arms.R7_easy_rip.a90, 48),
    R7_snag_vs_easyguns: newcombe(arms.R7_scrap_snag.a90, 48, arms.R7_easy_guns.a90, 48),
    R7_guns_vs_R6_guns:  newcombe(arms.R7_guns.a90, 48, arms.R6_guns.a90, 48),
  };
  console.log('Block R8-B CIs:', JSON.stringify(ci, null, 2));
  fs.writeFileSync(new URL('./blockR8B_typical.json', import.meta.url), JSON.stringify({ seeds: '642001..642048', arms, ci }, null, 2));
  console.log('Saved blockR8B_typical.json');
}
