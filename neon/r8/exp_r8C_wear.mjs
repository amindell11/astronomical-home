// Round 8 Held-Out Block R8-C (fresh untouched seeds 643201..643248, n=48, friends=game, bump=game, heals=all, soft):
// Question 3: "Shoal teach you their trick" - Player nose-clamp second harpoon mode (exact +215 t, I=762.569 on every wear,
// exact I=210.800 restored on every rip, 71.7 deg shield, exact Shoal rules and zero player bonuses) on restored R6 default.
// Usage: node exp_r8C_wear.mjs p1a | p1b | p2a | p2b | merge
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean, median } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 643201 + i);
const RAD = Math.PI / 180;
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runEndless(seeds, handName, { doWear = false, wearGun = true, doRip = false, shoalWants = true }) {
  const hand = HANDS[handName];
  let a90 = 0, totK = 0, totWear = 0, totHBlk = 0, totSHooks = 0, totSRips = 0, flankN = 0, wearTicks = 0, farN = 0, totN = 0;
  const ts = [], hms = [], kms = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalR8('shoal', { homeSafe: false, allowRip: doRip, wearGun, shoalWantsHeroHull: shoalWants });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: hand, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19), wr = rng(seed * 9137 + 7);
    const seenMap = new Map(), seenWear = new Map();
    let hwx = 0, hOn = 0, wwx = 0, wOn = 0, hookT = -9, wearCd = -9, e0 = 0, hits = 0;

    while (w.t < 90 && h.alive) {
      more(); basePilot.act(w, h);
      const F = foes(w), st = b.stats();

      if (doWear && !(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl)) {
        const loose = st.hulls.filter(c => c.alive && dist(h, c) < 32 && clearLine(w, h, c))
          .sort((a, q) => (q.armed - a.armed) || (dist(h, a) - dist(h, q)))[0];
        if (loose) {
          let hist = seenWear.get(loose.id); if (!hist) { hist = []; seenWear.set(loose.id, hist); }
          hist.push({ t: w.t, x: loose.x, y: loose.y, vx: loose.vx, vy: loose.vy });
          while (hist.length > 1 && w.t - hist[1].t >= hand.see) hist.shift();
          const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
          wOn += 0.02; wwx += -wwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * wr.gauss();
          const sigDeg = hand.start + (hand.wander - hand.start) * Math.min(1, wOn / hand.tighten);
          const errAng = Math.atan2(py - h.y, px - h.x) + wwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
          if ((w.t - wearCd) > 2.5) {
            wearCd = w.t;
            b.wear({ x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 });
          }
        } else wOn = Math.max(0, wOn - 0.04);
      }
      if (doRip && !w.tethers.some(r => r.a === h && r.isWearWinch)) {
        const tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
        let curAim = tgt ? { x: tgt.x, y: tgt.y, pad: 1.6 } : null;
        if (tgt) {
          let hist = seenMap.get(tgt.id); if (!hist) { hist = []; seenMap.set(tgt.id, hist); }
          hist.push({ t: w.t, x: tgt.x, y: tgt.y, vx: tgt.vx, vy: tgt.vy });
          while (hist.length > 1 && w.t - hist[1].t >= hand.see) hist.shift();
          const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
          hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
          const sigDeg = hand.start + (hand.wander - hand.start) * Math.min(1, hOn / hand.tighten);
          const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
          curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
        } else hOn = Math.max(0, hOn - 0.04);
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl && !r.isWearWinch);
        if (myTow) {
          if (w.t - hookT >= 0.45) { const tb = myTow.b, bn = nose(tb); b.press({ x: tb.x + bn.y * 40, y: tb.y - bn.x * 40 }); }
        } else if (tgt && dist(h, tgt) < 30 && clearLine(w, h, tgt) && (w.t - hookT) > 2.0) {
          hookT = w.t; b.press(curAim);
        }
      }
      b.act(w, F); step(w);
      if (w.tick % 5 === 0) {
        const F2 = foes(w); totN++;
        if (F2.length && F2.every(s => dist(s, h) > 60)) farN++;
        if ((h.welds?.length ?? 0) > 0 && F2.length) {
          wearTicks++;
          const hn = nose(h);
          if (F2.some(s => { const dx = s.x - h.x, dy = s.y - h.y, L = Math.hypot(dx, dy) || 1; return L < 32 && (dx * hn.x + dy * hn.y) / L < 0.35; })) flankN++;
        }
      }
      for (; e0 < w.events.length; e0++) if (w.events[e0].e === 'hit' && w.events[e0].by === 0) hits++;
    }
    const st = b.stats(), mins = Math.max(0.05, w.t / 60);
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    if (h.alive) a90++;
    ts.push(w.t); hms.push(hits / mins); kms.push(k / mins);
    totK += k; totWear += st.heroWeldsDone; totHBlk += st.heroShieldBlocks;
    totSHooks += st.shoalHeroHooks; totSRips += st.shoalHeroRips;
  }
  const n = seeds.length;
  return {
    n, a90, a90Pct: pct(a90, n), medT: median(ts), hm: mean(hms), km: mean(kms), k: +(totK / n).toFixed(2),
    wears: +(totWear / n).toFixed(2), hBlk: +(totHBlk / n).toFixed(1),
    sHooks: +(totSHooks / n).toFixed(2), sRips: +(totSRips / n).toFixed(2),
    flankPct: wearTicks ? +(100 * flankN / wearTicks).toFixed(1) : 0,
    farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
  };
}

function run1v4(seeds, { doWear = false, wearGun = true, doRip = false, shoalWants = true }) {
  const hand = HANDS.best10;
  let clr = 0, bank = 0, unf = 0, alive = 0, totHBlk = 0, totSHooks = 0, totSRips = 0, farN = 0, totN = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR8('shoal', { homeSafe: false, allowRip: doRip, wearGun, shoalWantsHeroHull: shoalWants });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: hand, side: 'plain', pull: 0 })), 5);
    const wr = rng(seed * 9137 + 7), seenWear = new Map();
    let wwx = 0, wOn = 0, wearCd = -9;
    while (w.t < 90 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      const F = foes(w), st = b.stats();
      if (doWear && !(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl)) {
        const loose = st.hulls.filter(c => c.alive && dist(h, c) < 32 && clearLine(w, h, c))
          .sort((a, q) => (q.armed - a.armed) || (dist(h, a) - dist(h, q)))[0];
        if (loose) {
          let hist = seenWear.get(loose.id); if (!hist) { hist = []; seenWear.set(loose.id, hist); }
          hist.push({ t: w.t, x: loose.x, y: loose.y, vx: loose.vx, vy: loose.vy });
          while (hist.length > 1 && w.t - hist[1].t >= hand.see) hist.shift();
          const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
          wOn += 0.02; wwx += -wwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * wr.gauss();
          const sigDeg = hand.start + (hand.wander - hand.start) * Math.min(1, wOn / hand.tighten);
          const errAng = Math.atan2(py - h.y, px - h.x) + wwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
          if ((w.t - wearCd) > 2.5) {
            wearCd = w.t;
            b.wear({ x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 });
          }
        } else wOn = Math.max(0, wOn - 0.04);
      }
      b.act(w, F); step(w);
      if (w.tick % 5 === 0) { const F2 = foes(w); totN++; if (F2.length && F2.every(s => dist(s, h) > 60)) farN++; }
    }
    const st = b.stats();
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) bank++; else clr++; } else if (h.alive) unf++;
    totHBlk += st.heroShieldBlocks; totSHooks += st.shoalHeroHooks; totSRips += st.shoalHeroRips;
  }
  const n = seeds.length;
  return { n, clr, clrPct: pct(clr, n), bankPct: pct(bank, n), unfPct: pct(unf, n), alivePct: pct(alive, n), hBlk: +(totHBlk / n).toFixed(1), sHooks: +(totSHooks / n).toFixed(2), sRips: +(totSRips / n).toFixed(2), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1) };
}

const ARMS = [
  ['bare_guns',       { doWear: false, doRip: false }],
  ['bare_rip',        { doWear: false, doRip: true }],
  ['wear_shield',     { doWear: true,  wearGun: false, doRip: false, shoalWants: true }],
  ['wear_full',       { doWear: true,  wearGun: true,  doRip: false, shoalWants: true }],
  ['wear_and_rip',    { doWear: true,  wearGun: true,  doRip: true,  shoalWants: true }],
  ['wear_full_blind', { doWear: true,  wearGun: true,  doRip: false, shoalWants: false }],
];

const part = process.argv[2] ?? 'p1a';
if (part === 'p1a' || part === 'p1b') {
  const slice = part === 'p1a' ? ARMS.slice(0, 3) : ARMS.slice(3);
  console.log(`=== Held-Out Block R8-C ${part}: best10 endless (643201..643248, n=48, restored R6 default) ===`);
  const out = { best10: {}, v4_best10: {} };
  for (const [name, opt] of slice) {
    const r = runEndless(SEEDS, 'best10', opt);
    out.best10[name] = r;
    console.log(`b10 ${name.padEnd(16)} a90=${String(r.a90Pct).padStart(5)}% (${r.a90}/48) k=${r.k} h/m=${r.hm} k/m=${r.km} | w=${r.wears} hBlk=${r.hBlk} sHk=${r.sHooks} sRip=${r.sRips} flk=${r.flankPct}% >60u=${r.farPct}%`);
  }
  if (part === 'p1b') {
    for (const name of ['bare_guns', 'wear_full', 'wear_full_blind']) {
      const opt = ARMS.find(a => a[0] === name)[1];
      const r = run1v4(SEEDS, opt);
      out.v4_best10[name] = r;
      console.log(`1v4 ${name.padEnd(16)} clr=${r.clrPct}% bnk=${r.bankPct}% unf=${r.unfPct}% alive=${r.alivePct}% | hBlk=${r.hBlk} sHk=${r.sHooks} sRip=${r.sRips} >60u=${r.farPct}%`);
    }
  }
  fs.writeFileSync(new URL(`./blockR8C_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
  console.log(`Saved blockR8C_${part}.json`);
} else if (part === 'p2a' || part === 'p2b') {
  const slice = part === 'p2a' ? ARMS.slice(0, 3) : ARMS.slice(3);
  console.log(`=== Held-Out Block R8-C ${part}: typical endless (643201..643248, n=48, restored R6 default) ===`);
  const out = { typical: {} };
  for (const [name, opt] of slice) {
    const r = runEndless(SEEDS, 'typical', opt);
    out.typical[name] = r;
    console.log(`typ ${name.padEnd(16)} a90=${String(r.a90Pct).padStart(5)}% (${r.a90}/48) k=${r.k} h/m=${r.hm} k/m=${r.km} | w=${r.wears} hBlk=${r.hBlk} sHk=${r.sHooks} sRip=${r.sRips} flk=${r.flankPct}% >60u=${r.farPct}%`);
  }
  fs.writeFileSync(new URL(`./blockR8C_${part}.json`, import.meta.url), JSON.stringify(out, null, 2));
  console.log(`Saved blockR8C_${part}.json`);
} else if (part === 'merge') {
  const p1a = JSON.parse(fs.readFileSync(new URL('./blockR8C_p1a.json', import.meta.url), 'utf8'));
  const p1b = JSON.parse(fs.readFileSync(new URL('./blockR8C_p1b.json', import.meta.url), 'utf8'));
  const p2a = JSON.parse(fs.readFileSync(new URL('./blockR8C_p2a.json', import.meta.url), 'utf8'));
  const p2b = JSON.parse(fs.readFileSync(new URL('./blockR8C_p2b.json', import.meta.url), 'utf8'));
  const best10 = { ...p1a.best10, ...p1b.best10 };
  const v4_best10 = p1b.v4_best10;
  const typical = { ...p2a.typical, ...p2b.typical };
  const ci = {};
  for (const h of ['best10', 'typical']) {
    const A = h === 'best10' ? best10 : typical;
    ci[h] = {
      wearFull_vs_bareGuns:  newcombe(A.wear_full.a90, 48, A.bare_guns.a90, 48),
      wearFull_vs_bareRip:   newcombe(A.wear_full.a90, 48, A.bare_rip.a90, 48),
      wearFull_vs_shield:    newcombe(A.wear_full.a90, 48, A.wear_shield.a90, 48),
      wearFull_vs_blind:     newcombe(A.wear_full.a90, 48, A.wear_full_blind.a90, 48),
      wearRip_vs_bareRip:    newcombe(A.wear_and_rip.a90, 48, A.bare_rip.a90, 48),
      wearShield_vs_bareGuns: newcombe(A.wear_shield.a90, 48, A.bare_guns.a90, 48),
    };
  }
  ci.v4_best10 = {
    wearFull_vs_bareGuns_clr: newcombe(v4_best10.wear_full.clr, 48, v4_best10.bare_guns.clr, 48),
    wearFull_vs_blind_clr:    newcombe(v4_best10.wear_full.clr, 48, v4_best10.wear_full_blind.clr, 48),
    wearFull_vs_bareGuns_bnk: newcombe(Math.round(v4_best10.wear_full.bankPct * 48 / 100), 48, Math.round(v4_best10.bare_guns.bankPct * 48 / 100), 48),
  };
  console.log('Block R8-C CIs:', JSON.stringify(ci, null, 2));
  fs.writeFileSync(new URL('./blockR8C_wear.json', import.meta.url), JSON.stringify({ seeds: '643201..643248', best10, v4_best10, typical, ci }, null, 2));
  console.log('Saved blockR8C_wear.json');
}
