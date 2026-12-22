// Tight-hitbox sensitivity check on Block J (629001..629048, n=48, game+soft):
// Tests strict near-hull harpoon corridor (pad=0.2 vs Block J's 1.6) so even best10 misses ~25-40% of casts.
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import scrapWeld, { weldWorldPos } from '../brains/scrap_weld.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean } from './stats.mjs';

const RAD = Math.PI / 180;
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runStrict(seeds, handName, escorts, pad) {
  const rows = [];
  const handCfg = handName === 'typical' ? HANDS_TYP : HANDS_B10;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: escorts, rivals: 1 } });
    const b = scrapWeld('boss', { derelicts: 1, live: false });
    const h = w.hero, basePilot = brush(late(ring26(w, { hands: handCfg })), 5), hr = rng(seed * 7331 + 19);
    let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammoShadow = 3, reloadShadow = 0;
    let hooksFired = 0, hookMisses = 0, rips = 0, rewelds = 0, chasedRipped = false, e0 = 0, hits = 0, boss = null;
    const rippedIds = new Set();

    while (w.t < 75 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (!boss) boss = foes(w).find(s => s.rank === 'rival') ?? foes(w)[0];
      if (ammoShadow < 3 && (reloadShadow += 0.02) >= 6) { ammoShadow++; reloadShadow = 0; }
      let curAim = boss ? { x: boss.x, y: boss.y, pad } : { x: 0, y: 0, pad };
      if (boss?.alive) {
        seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
        while (seenBoss.length > 1 && w.t - seenBoss[1].t >= handCfg.see) seenBoss.shift();
        const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02;
        hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = handCfg.start + (handCfg.wander - handCfg.start) * Math.min(1, hOn / handCfg.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
        const dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad };
      }
      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (boss?.alive) {
        if (myTow) {
          if (w.t - hookT >= 0.45) {
            const bn = nose(boss);
            b.press({ x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 });
          }
        } else if (ammoShadow > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && boss.welds?.length) {
          hooksFired++; ammoShadow--; hookT = w.t;
          b.press(curAim);
        }
      }
      b.act(w, foes(w));
      step(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
        if (e.e === 'trawl_miss') hookMisses++;
        if (e.e === 'rip_plate') { rips++; const lastH = b.stats().hulls.at(-1); if (lastH) rippedIds.add(lastH.id); }
        if (e.e === 'weld' && boss && e.id === boss.id && w.t > 0.1) rewelds++;
      }
      if (boss?.alive && !chasedRipped && rippedIds.size > 0 && w.tethers.some(r => r.a === boss && rippedIds.has(r.b.id))) chasedRipped = true;
    }
    const st = b.stats(), k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    rows.push({ won: h.alive && !foes(w).length && st.bankedShips === 0, alive: h.alive, dmg: h.taken, t: w.t, hooksFired, hookMisses, rips, rewelds, chasedRipped, hits, k });
  }
  const n = rows.length, totMin = Math.max(0.05, rows.reduce((a, r) => a + r.t, 0) / 60);
  const totH = rows.reduce((a, r) => a + r.hooksFired, 0), totM = rows.reduce((a, r) => a + r.hookMisses, 0);
  return {
    n, won: rows.filter(r => r.won).length, wonPct: pct(rows.filter(r => r.won).length, n),
    alivePct: pct(rows.filter(r => r.alive).length, n), dmg: mean(rows.map(r => r.dmg)), t: mean(rows.map(r => r.t)),
    hooksFired: mean(rows.map(r => r.hooksFired)), hookMissPct: totH ? +(100 * totM / totH).toFixed(1) : 0,
    rips: mean(rows.map(r => r.rips)), rewelds: mean(rows.map(r => r.rewelds)),
    reweldAnyPct: pct(rows.filter(r => r.rewelds > 0).length, n), chasedRippedPct: pct(rows.filter(r => r.chasedRipped).length, n),
    hm: +(rows.reduce((a, r) => a + r.hits, 0) / totMin).toFixed(1), km: +(rows.reduce((a, r) => a + r.k, 0) / totMin).toFixed(2),
  };
}

const SEEDS = Array.from({ length: 48 }, (_, i) => 629001 + i);
const out = {};
for (const [label, hand, esc, pad] of [
  ['boss0_b10_strict', 'best10', 0, 0.2],
  ['boss0_typ_strict', 'typical', 0, 0.2],
  ['boss2_b10_strict', 'best10', 2, 0.2],
]) {
  const r = runStrict(SEEDS, hand, esc, pad);
  out[label] = r;
  console.log(`${label.padEnd(18)} won=${String(r.wonPct).padStart(5)}% (${r.won}/48) alive=${r.alivePct}% dmg=${r.dmg} t=${r.t}s hooks=${r.hooksFired} miss=${r.hookMissPct}% rips=${r.rips} rewelds=${r.rewelds} (${r.reweldAnyPct}%) chase=${r.chasedRippedPct}% h/m=${r.hm} k/m=${r.km}`);
}
fs.writeFileSync(new URL('./blockJ_strict.json', import.meta.url), JSON.stringify(out, null, 2));
