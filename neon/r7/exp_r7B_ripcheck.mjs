// Round 7 Held-Out Block R7-B Rip-Response Check (632001..632048, n=48, friends=game, bump=game, heals=all, soft):
// Tests whether ripping welded hulls rescues plain26_best10 against home_and_greed (and raises 90/180 s multi-hull encounters)
// on the exact same 48 held-out seeds as Block R7-B gun-only.
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { pct, mean, median } from '../r6/stats.mjs';

const RAD = Math.PI / 180;
const SEEDS = Array.from({ length: 48 }, (_, i) => 632001 + i);
const BEST10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runEndlessRip(seeds, cfg) {
  let w1_90 = 0, w2_90 = 0, w3_90 = 0, w2_180 = 0, w3_180 = 0, a90 = 0, a180 = 0, totRips = 0, totBank = 0;
  const t3s = [], killsArr = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalDev('shoal', { ...cfg, allowRip: true }), h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: BEST10, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, rips = 0;
    let m90 = 0, m180 = 0, ok90 = false, t3 = null;
    while (w.t < 180 && h.alive) {
      more(); basePilot.act(w, h);
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      const F = foes(w);
      for (const s of F) {
        const nw = s.welds?.length ?? 0;
        if (nw >= 3 && t3 === null) t3 = w.t;
        if (w.t <= 90 && nw > m90) m90 = nw;
        if (nw > m180) m180 = nw;
      }
      const tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
      let curAim = tgt ? { x: tgt.x, y: tgt.y, pad: 1.6 } : null;
      if (tgt) {
        let hist = seenMap.get(tgt.id); if (!hist) { hist = []; seenMap.set(tgt.id, hist); }
        hist.push({ t: w.t, x: tgt.x, y: tgt.y, vx: tgt.vx, vy: tgt.vy });
        while (hist.length > 1 && w.t - hist[1].t >= BEST10.see) hist.shift();
        const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = BEST10.start + (BEST10.wander - BEST10.start) * Math.min(1, hOn / BEST10.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
      } else hOn = Math.max(0, hOn - 0.04);
      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (myTow) {
        if (w.t - hookT >= 0.45) { const tb = myTow.b, bn = nose(tb); b.press({ x: tb.x + bn.y * 40, y: tb.y - bn.x * 40 }); }
      } else if (tgt && ammo > 0 && dist(h, tgt) < 30 && clearLine(w, h, tgt) && (w.t - hookT) > 1.5) {
        ammo--; hookT = w.t; b.press(curAim);
      }
      b.act(w, F); step(w);
      if (!ok90 && w.t >= 90) ok90 = true;
      for (; e0 < w.events.length; e0++) if (w.events[e0].e === 'rip_plate') rips++;
    }
    if (m90 >= 1) w1_90++; if (m90 >= 2) w2_90++; if (m90 >= 3) w3_90++;
    if (m180 >= 2) w2_180++; if (m180 >= 3) w3_180++;
    if (t3 != null) t3s.push(t3);
    if (ok90 || (h.alive && w.t >= 90)) a90++;
    if (h.alive) a180++;
    totRips += rips; totBank += b.stats().bankedHulls;
    killsArr.push(w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length);
  }
  const n = seeds.length;
  return {
    n, a90, a90Pct: pct(a90, n), a180, a180Pct: pct(a180, n),
    w1_90Pct: pct(w1_90, n), w2_90Pct: pct(w2_90, n), w3_90Pct: pct(w3_90, n),
    w2_180Pct: pct(w2_180, n), w3_180Pct: pct(w3_180, n), medT3: median(t3s),
    rips: +(totRips / n).toFixed(2), bankedHulls: +(totBank / n).toFixed(2), kills: mean(killsArr),
  };
}

console.log('=== Held-Out Block R7-B Rip-Response (632001..632048, n=48, plain26_best10 rip, 180 s) ===');
const out = {};
for (const [name, cfg] of [['baseline', { stayMode: 'baseline' }], ['home_and_greed', { stayMode: 'home_and_greed', rHome: 48 }]]) {
  const r = runEndlessRip(SEEDS, cfg);
  out[name] = r;
  console.log(`${name.padEnd(15)} a90=${r.a90Pct}% (${r.a90}/48) a180=${r.a180Pct}% (${r.a180}/48) | 1/2/3@90=${r.w1_90Pct}/${r.w2_90Pct}/${r.w3_90Pct}% 2/3@180=${r.w2_180Pct}/${r.w3_180Pct}% t3=${r.medT3}s rips=${r.rips} k=${r.kills} bnk=${r.bankedHulls}`);
}
fs.writeFileSync(new URL('./blockR7B_ripcheck.json', import.meta.url), JSON.stringify(out, null, 2));
console.log('Saved blockR7B_ripcheck.json');
