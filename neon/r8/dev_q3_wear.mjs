// Round 8 Dev Probe 3 (DEV SEEDS ONLY 640001..640016, n=16, NEVER SCORED):
// Question 3: Player wears a dead Shoal on Vanguard's nose (430 t, I=762.6, 71.6 deg prow shield, their rules)
// vs bare guns, bare rip, wear_shield (no bolted gun), wear_full (shield+LightRipper), wear_and_rip,
// plus shoal_blind control (Shoal ignore that you are wearing their dead mate).
import { createWorld, step, foes, dist, nose, clearLine, rng, headingOf, wrap } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { pct, mean } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 640001 + i);
const RAD = Math.PI / 180;
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runArm(seeds, { doWear = false, wearGun = true, doRip = false, shoalWants = true }) {
  let a90 = 0, totK = 0, totWear = 0, totHBlk = 0, totSHooks = 0, totSRips = 0, flankN = 0, wearTicks = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalR8('shoal', { allowRip: doRip, wearGun, shoalWantsHeroHull: shoalWants });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    const seenMap = new Map();
    let hwx = 0, hOn = 0, hookT = -9, wearCd = -9;

    while (w.t < 90 && h.alive) {
      more(); basePilot.act(w, h);
      const F = foes(w);
      const st = b.stats();

      // Wear mode: if not wearing a hull and not winching, hook nearest armed dead Shoal (or derelict) within 32 u
      if (doWear && !(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl) && (w.t - wearCd) > 2.5) {
        const loose = st.hulls.filter(c => c.alive && dist(h, c) < 32 && clearLine(w, h, c))
          .sort((a, q) => (q.armed - a.armed) || (dist(h, a) - dist(h, q)))[0];
        if (loose) {
          wearCd = w.t;
          b.wear({ x: loose.x, y: loose.y, pad: 4.5 });
        }
      }

      // Rip mode (when not winching a wear hull)
      if (doRip && !w.tethers.some(r => r.a === h && r.isWearWinch)) {
        const tgt = F.filter(s => (s.welds?.length ?? 0) >= 1).sort((a, q) => dist(h, a) - dist(h, q))[0] ?? null;
        let curAim = tgt ? { x: tgt.x, y: tgt.y, pad: 1.6 } : null;
        if (tgt) {
          let hist = seenMap.get(tgt.id); if (!hist) { hist = []; seenMap.set(tgt.id, hist); }
          hist.push({ t: w.t, x: tgt.x, y: tgt.y, vx: tgt.vx, vy: tgt.vy });
          while (hist.length > 1 && w.t - hist[1].t >= HANDS_B10.see) hist.shift();
          const sb = hist[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
          hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
          const sigDeg = HANDS_B10.start + (HANDS_B10.wander - HANDS_B10.start) * Math.min(1, hOn / HANDS_B10.tighten);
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
      if (w.tick % 5 === 0 && (h.welds?.length ?? 0) > 0 && F.length) {
        wearTicks++;
        const hn = nose(h);
        const flanked = F.some(s => {
          const dx = s.x - h.x, dy = s.y - h.y, L = Math.hypot(dx, dy) || 1;
          return L < 32 && (dx * hn.x + dy * hn.y) / L < 0.35; // outside hero's front shield cone!
        });
        if (flanked) flankN++;
      }
    }
    const st = b.stats();
    if (h.alive) a90++;
    totK += w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    totWear += st.heroWeldsDone; totHBlk += st.heroShieldBlocks;
    totSHooks += st.shoalHeroHooks; totSRips += st.shoalHeroRips;
  }
  const n = seeds.length;
  return {
    a90Pct: pct(a90, n), k: +(totK / n).toFixed(2),
    wears: +(totWear / n).toFixed(2), hBlk: +(totHBlk / n).toFixed(1),
    sHooks: +(totSHooks / n).toFixed(2), sRips: +(totSRips / n).toFixed(2),
    flankPct: wearTicks ? +(100 * flankN / wearTicks).toFixed(1) : 0,
  };
}

console.log('=== DEV PROBE Q3: Player Wears Dead Shoal (640001..640016, n=16, plain26_best10, 90 s endless) ===');
for (const [name, opt] of [
  ['bare_guns',        { doWear: false, doRip: false }],
  ['bare_rip',         { doWear: false, doRip: true }],
  ['wear_shield',      { doWear: true,  wearGun: false, doRip: false, shoalWants: true }],
  ['wear_full',        { doWear: true,  wearGun: true,  doRip: false, shoalWants: true }],
  ['wear_and_rip',     { doWear: true,  wearGun: true,  doRip: true,  shoalWants: true }],
  ['wear_full_blind',  { doWear: true,  wearGun: true,  doRip: false, shoalWants: false }],
]) {
  const r = runArm(SEEDS, opt);
  console.log(`${name.padEnd(16)} a90=${String(r.a90Pct).padStart(5)}% k=${r.k} | wears=${r.wears} hBlk=${r.hBlk} | shoalHooks=${r.sHooks} shoalRips=${r.sRips} flankPct=${r.flankPct}%`);
}
