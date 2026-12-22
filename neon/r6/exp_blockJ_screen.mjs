// Real-camera visibility check on Block J boss tug-of-war (629001..629048, n=24, game+soft):
// Uses opus/r4/screen.mjs (exact game ObserverCam) to measure what share of time:
//  (a) the boss is on screen, (b) a ripped hull is on screen, (c) a boss recovery rope / re-weld happens on screen.
import { createWorld, step, foes, dist, nose, clearLine, rng } from '../../petri/core.mjs';
import scrapWeld from '../brains/scrap_weld.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';
import { pct, mean } from './stats.mjs';

const RAD = Math.PI / 180;
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function checkScreen(seeds, handName, escorts) {
  const handCfg = handName === 'typical' ? HANDS_TYP : HANDS_B10;
  let totTicks = 0, bossSeen = 0, ropeTicks = 0, ropeSeen = 0, reweldTotal = 0, reweldSeen = 0, chaseSeenFights = 0, chaseTotalFights = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: escorts, rivals: 1 } });
    const b = scrapWeld('boss', { derelicts: 1, live: false });
    const h = w.hero, basePilot = brush(late(ring26(w, { hands: handCfg })), 5), hr = rng(seed * 7331 + 19);
    const cam = camera();
    let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammoShadow = 3, reloadShadow = 0, e0 = 0, boss = null;
    let sawChase = false, anyChase = false;
    const rippedIds = new Set();

    while (w.t < 75 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (!boss) boss = foes(w).find(s => s.rank === 'rival') ?? foes(w)[0];
      if (ammoShadow < 3 && (reloadShadow += 0.02) >= 6) { ammoShadow++; reloadShadow = 0; }
      let curAim = boss ? { x: boss.x, y: boss.y, pad: 1.6 } : { x: 0, y: 0, pad: 1.6 };
      if (boss?.alive) {
        seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
        while (seenBoss.length > 1 && w.t - seenBoss[1].t >= handCfg.see) seenBoss.shift();
        const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02;
        hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = handCfg.start + (handCfg.wander - handCfg.start) * Math.min(1, hOn / handCfg.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
        const dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
      }
      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (boss?.alive) {
        if (myTow) { if (w.t - hookT >= 0.45) { const bn = nose(boss); b.press({ x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 }); } }
        else if (ammoShadow > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && boss.welds?.length) { ammoShadow--; hookT = w.t; b.press(curAim); }
      }
      b.act(w, foes(w));
      step(w);
      cam.look(h, foes(w), curAim);
      if (boss?.alive) {
        totTicks++;
        if (cam.sees(boss)) bossSeen++;
        const recTow = w.tethers.find(r => r.a === boss && rippedIds.has(r.b.id));
        if (recTow) {
          anyChase = true; ropeTicks++;
          if (cam.sees(boss) && cam.sees(recTow.b)) { ropeSeen++; sawChase = true; }
        }
      }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'rip_plate') { const lastH = b.stats().hulls.at(-1); if (lastH) rippedIds.add(lastH.id); }
        if (e.e === 'weld' && boss && e.id === boss.id && w.t > 0.1) { reweldTotal++; if (cam.sees(boss)) reweldSeen++; }
      }
    }
    if (anyChase) chaseTotalFights++;
    if (sawChase) chaseSeenFights++;
  }
  return {
    n: seeds.length,
    bossOnScreenPct: +(100 * bossSeen / Math.max(1, totTicks)).toFixed(1),
    fetchRopeOnScreenPct: +(100 * ropeSeen / Math.max(1, ropeTicks)).toFixed(1),
    chaseSeenFights: `${chaseSeenFights}/${chaseTotalFights}`,
    reweldsOnScreen: `${reweldSeen}/${reweldTotal}`,
  };
}

const SEEDS = Array.from({ length: 24 }, (_, i) => 629001 + i);
console.log('boss0_typ_rip:', JSON.stringify(checkScreen(SEEDS, 'typical', 0)));
console.log('boss2_b10_rip:', JSON.stringify(checkScreen(SEEDS, 'best10', 2)));
