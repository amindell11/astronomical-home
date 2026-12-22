// Round 7 Held-Out Block R7-A (fresh seeds 631001..631048, n=48, friends=game, bump=game, heals=all, wrecks=soft):
// Question 1: "Does it work at one hull?"
// Ordinary Shoal squad (3 minions + 1 rival, nobody pre-welded), current unmodified neon/brains/shoal.mjs,
// squads landing via petri/more.mjs (reinforce(w, 'shoal')), against best10 and typical hands with human misses.
// Paired arms:
//   - guns : ignore welded ships, shoot normally (also provides baseline 30/60/90 s emergence rates!)
//   - spin : hook welded ship (>=1 weld) with wandering human aim and spin/throw WITHOUT ripping
//   - rip  : identical cast trigger and wandering human aim on welded ship, ripping the bolted hull off!
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { trawlHook, trawlThrow, applyTrawlDrag } from '../r6/trawl_util.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean, median } from '../r6/stats.mjs';

const RAD = Math.PI / 180;
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runCell(seeds, handName, mode) {
  const handCfg = HANDS[handName];
  const rows = [];
  for (const seed of seeds) {
    const w = createWorld({
      seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
      team: { faction: 'shoal', minions: 3, rivals: 1 },
    });
    const more = reinforce(w, 'shoal');
    const b = shoalR6('shoal', { allowRip: mode === 'rip' });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: handCfg })), 5);
    const hr = rng(seed * 7331 + 19);

    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, ammoShadow = 3, reloadShadow = 0;
    let hooksFired = 0, hookMisses = 0, rips = 0, hits = 0, e0 = 0;
    let maxW30 = 0, maxW60 = 0, maxW90 = 0, firstWeldT = null, weldedKills = 0;
    let farN = 0, totN = 0;
    const deadWeldedCheck = new Set();

    while (w.t < 90 && h.alive) {
      more();
      basePilot.act(w, h);
      if (ammoShadow < 3 && (reloadShadow += 0.02) >= 6) { ammoShadow++; reloadShadow = 0; }

      const F = foes(w);
      // Track max welds reached by any living ship at 30/60/90 s checkpoints
      let curMaxW = 0;
      for (const s of F) {
        const nw = s.welds?.length ?? 0;
        if (nw > curMaxW) curMaxW = nw;
        if (nw > 0 && firstWeldT === null) firstWeldT = w.t;
      }
      if (w.t <= 30) maxW30 = Math.max(maxW30, curMaxW);
      if (w.t <= 60) maxW60 = Math.max(maxW60, curMaxW);
      maxW90 = Math.max(maxW90, curMaxW);

      // Pick nearest welded target within 30 u for harpoon rip/spin arms
      const weldedFoes = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q));
      const tgt = weldedFoes[0] ?? null;

      // Update delayed position & OU wander for current welded target
      let curAim = tgt ? { x: tgt.x, y: tgt.y, pad: 1.6 } : null;
      if (tgt) {
        let hist = seenMap.get(tgt.id);
        if (!hist) { hist = []; seenMap.set(tgt.id, hist); }
        hist.push({ t: w.t, x: tgt.x, y: tgt.y, vx: tgt.vx, vy: tgt.vy });
        while (hist.length > 1 && w.t - hist[1].t >= handCfg.see) hist.shift();
        const sb = hist[0], age = w.t - sb.t;
        const px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02;
        hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = handCfg.start + (handCfg.wander - handCfg.start) * Math.min(1, hOn / handCfg.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
        const dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
      } else {
        hOn = Math.max(0, hOn - 0.04);
      }

      if (mode !== 'guns') {
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
        if (myTow) {
          if (w.t - hookT >= 0.45) {
            const tb = myTow.b, bn = nose(tb);
            const throwCur = { x: tb.x + bn.y * 40, y: tb.y - bn.x * 40 };
            if (mode === 'rip') b.press(throwCur);
            else trawlThrow(w, myTow, throwCur);
          }
        } else if (tgt && ammoShadow > 0 && dist(h, tgt) < 30 && clearLine(w, h, tgt) && (w.t - hookT) > 1.5) {
          hooksFired++; ammoShadow--; hookT = w.t;
          if (mode === 'rip') {
            b.press(curAim);
          } else {
            // Same wandering miss geometry for spin control!
            const dx = curAim.x - h.x, dy = curAim.y - h.y, L = Math.hypot(dx, dy) || 1;
            const nx = dx / L, ny = dy / L, bx = tgt.x - h.x, by = tgt.y - h.y;
            const along = bx * nx + by * ny, perp = Math.abs(bx * ny - by * nx);
            if (along > 0 && perp <= (tgt.d?.radius ?? 1.2) + curAim.pad && clearLine(w, h, tgt)) {
              trawlHook(w, h, tgt);
            } else {
              hookMisses++;
            }
          }
        }
      }

      b.act(w, F);
      if (mode === 'spin') applyTrawlDrag(w);
      step(w);

      if (w.tick % 5 === 0) {
        const F2 = foes(w); totN++;
        if (F2.length && F2.every(s => dist(s, h) > 60)) farN++;
      }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
        if (e.e === 'trawl_miss') hookMisses++;
        if (e.e === 'rip_plate') rips++;
        if (e.e === 'weld' && firstWeldT === null) firstWeldT = e.t;
      }
      for (const s of w.ships) {
        if (s.side === 1 && !s.alive && !s.banked && (s.welds?.length ?? 0) > 0 && !deadWeldedCheck.has(s.id)) {
          deadWeldedCheck.add(s.id);
          weldedKills++;
        }
      }
    }
    const st = b.stats();
    const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    const mins = Math.max(0.05, w.t / 60);
    rows.push({
      seed, alive90: h.alive, t: +w.t.toFixed(1), dmg: +h.taken.toFixed(1),
      kills, weldedKills, hm: +(hits / mins).toFixed(1), km: +(kills / mins).toFixed(2),
      maxW30, maxW60, maxW90, firstWeldT: firstWeldT != null ? +firstWeldT.toFixed(1) : null,
      weldsTotal: st.weldsCompleted, bankedHulls: st.bankedHulls, bankedShips: st.bankedShips,
      shieldBlocks: st.shieldBlocks, hooksFired, hookMisses, rips,
      farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
    });
  }
  const n = rows.length;
  const totH = rows.reduce((a, r) => a + r.hooksFired, 0), totM = rows.reduce((a, r) => a + r.hookMisses, 0);
  const fw = rows.map(r => r.firstWeldT).filter(x => x != null);
  return {
    summary: {
      n,
      alive90: rows.filter(r => r.alive90).length,
      alive90Pct: pct(rows.filter(r => r.alive90).length, n),
      meanT: mean(rows.map(r => r.t)),
      dmg: mean(rows.map(r => r.dmg)),
      kills: mean(rows.map(r => r.kills)),
      weldedKills: mean(rows.map(r => r.weldedKills)),
      hm: mean(rows.map(r => r.hm)),
      km: mean(rows.map(r => r.km)),
      w1_30: pct(rows.filter(r => r.maxW30 >= 1).length, n),
      w1_60: pct(rows.filter(r => r.maxW60 >= 1).length, n),
      w1_90: pct(rows.filter(r => r.maxW90 >= 1).length, n),
      w2_90: pct(rows.filter(r => r.maxW90 >= 2).length, n),
      w3_90: pct(rows.filter(r => r.maxW90 >= 3).length, n),
      medFirstWeldT: median(fw),
      weldsTotal: mean(rows.map(r => r.weldsTotal)),
      bankedHulls: mean(rows.map(r => r.bankedHulls)),
      shieldBlocks: mean(rows.map(r => r.shieldBlocks)),
      hooksFired: mean(rows.map(r => r.hooksFired)),
      hookMissPct: totH ? +(100 * totM / totH).toFixed(1) : 0,
      rips: mean(rows.map(r => r.rips)),
      farPct: mean(rows.map(r => r.farPct)),
    },
    rows,
  };
}

function bootDiff(a, b, iters = 4000) {
  const d = a.map((x, i) => x - b[i]), n = d.length;
  const r = rng(9001);
  const s = [];
  for (let k = 0; k < iters; k++) { let sum = 0; for (let i = 0; i < n; i++) sum += d[Math.floor(r() * n)]; s.push(sum / n); }
  s.sort((x, y) => x - y);
  return { diff: +mean(d).toFixed(2), lo: +s[Math.floor(iters * 0.025)].toFixed(2), hi: +s[Math.floor(iters * 0.975)].toFixed(2) };
}

const SEEDS = Array.from({ length: 48 }, (_, i) => 631001 + i);
const out = { seeds: '631001..631048', results: {}, comparisons: {} };

console.log('=== Held-Out Block R7-A: Ordinary Squad 1-Hull Emergence & Ripping (631001..631048, n=48, friends+bump+heals) ===');
for (const hand of ['best10', 'typical']) {
  out.results[hand] = {};
  for (const mode of ['guns', 'spin', 'rip']) {
    const res = runCell(SEEDS, hand, mode);
    out.results[hand][mode] = res;
    const s = res.summary;
    console.log(`${(hand + '_' + mode).padEnd(14)} alive90=${String(s.alive90Pct).padStart(5)}% (${s.alive90}/48) t=${s.meanT}s dmg=${s.dmg} k=${s.kills} h/m=${s.hm} k/m=${s.km} | >=1w 30/60/90=${s.w1_30}/${s.w1_60}/${s.w1_90}% >=2w=${s.w2_90}% >=3w=${s.w3_90}% medW=${s.medFirstWeldT}s | rips=${s.rips} miss=${s.hookMissPct}% blk=${s.shieldBlocks} bnk=${s.bankedHulls} >60u=${s.farPct}%`);
  }
  const gR = out.results[hand].guns.rows, sR = out.results[hand].spin.rows, rR = out.results[hand].rip.rows;
  const wIdx = gR.map((r, i) => r.maxW90 >= 1 ? i : -1).filter(i => i >= 0);
  const sub = (arr) => wIdx.map(i => arr[i]);
  const gSub = sub(gR), sSub = sub(sR), rSub = sub(rR);
  const cmp = {
    overall_rip_vs_guns_alive: newcombe(out.results[hand].rip.summary.alive90, 48, out.results[hand].guns.summary.alive90, 48),
    overall_rip_vs_spin_alive: newcombe(out.results[hand].rip.summary.alive90, 48, out.results[hand].spin.summary.alive90, 48),
    overall_rip_vs_guns_dmg: bootDiff(rR.map(x => x.dmg), gR.map(x => x.dmg)),
    overall_rip_vs_guns_kills: bootDiff(rR.map(x => x.kills), gR.map(x => x.kills)),
    weldedMapsN: wIdx.length,
    cond_guns_alivePct: pct(gSub.filter(x => x.alive90).length, wIdx.length),
    cond_spin_alivePct: pct(sSub.filter(x => x.alive90).length, wIdx.length),
    cond_rip_alivePct: pct(rSub.filter(x => x.alive90).length, wIdx.length),
    cond_rip_vs_guns_alive: newcombe(rSub.filter(x => x.alive90).length, wIdx.length, gSub.filter(x => x.alive90).length, wIdx.length),
    cond_rip_vs_spin_alive: newcombe(rSub.filter(x => x.alive90).length, wIdx.length, sSub.filter(x => x.alive90).length, wIdx.length),
    cond_rip_vs_guns_dmg: wIdx.length ? bootDiff(rSub.map(x => x.dmg), gSub.map(x => x.dmg)) : null,
    cond_rip_vs_guns_kills: wIdx.length ? bootDiff(rSub.map(x => x.kills), gSub.map(x => x.kills)) : null,
    cond_rip_meanRips: wIdx.length ? mean(rSub.map(x => x.rips)) : 0,
  };
  out.comparisons[hand] = cmp;
  console.log(`  [${hand}] overall rip-guns alive:`, cmp.overall_rip_vs_guns_alive, '| rip-spin:', cmp.overall_rip_vs_spin_alive, '| dmg:', cmp.overall_rip_vs_guns_dmg, '| kills:', cmp.overall_rip_vs_guns_kills);
  console.log(`  [${hand}] welded maps (${wIdx.length}/48) alive guns/spin/rip=${cmp.cond_guns_alivePct}/${cmp.cond_spin_alivePct}/${cmp.cond_rip_alivePct}% | rip-guns CI:`, cmp.cond_rip_vs_guns_alive, '| dmg:', cmp.cond_rip_vs_guns_dmg, '| kills:', cmp.cond_rip_vs_guns_kills);
}

// Keep summaries + comparisons compact in JSON
const compact = {
  seeds: out.seeds,
  summaries: Object.fromEntries(Object.entries(out.results).map(([h, m]) => [h, Object.fromEntries(Object.entries(m).map(([k, v]) => [k, v.summary]))])),
  comparisons: out.comparisons,
};
fs.writeFileSync(new URL('./blockR7A_onehull.json', import.meta.url), JSON.stringify(compact, null, 2));
console.log('Saved blockR7A_onehull.json');
