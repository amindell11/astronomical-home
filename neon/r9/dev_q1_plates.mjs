// Dev probe Q1 (dev seeds 644001..644016, NEVER scored):
// Solo Shoal boss (ValisRival) wearing 0, 1, 2, 3 physical plates,
// both hands (best10 & typical, opus/r4/hands.mjs, full gun damage),
// both tactics (guns only vs rip with human-miss Trawl),
// AND both plate variants: armed (shield + LightRippers, as scrapWeld('boss')) vs shield_only (no bolted gun).
import { createWorld, step, foes, dist, nose, clearLine, rng, SHIPS } from '../../petri/core.mjs';
import { attachPhysicalWeld } from '../r6/weld_phys.mjs';
import shoal from '../brains/shoal.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 644001 + i);
const RAD = Math.PI / 180;
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runArm(nPlates, handName, doRip, enableGun) {
  const hand = HANDS[handName];
  let won = 0, alive = 0, unf = 0, totT = 0, totDmg = 0, totHits = 0, totKills = 0, totRips = 0, totRopes = 0, totRew = 0, farN = 0, totN = 0;
  for (const seed of SEEDS) {
    const w = createWorld({
      seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
      team: { faction: 'shoal', minions: 0, rivals: 1 },
    });
    const b = shoal('shoal', {
      derelicts: 0, allowBank: false, allowRip: doRip, fetchFix: true,
      onInit(ww, team) {
        const boss = team.find(s => s.rank === 'rival') ?? team[0];
        for (let i = 0; i < nPlates; i++) {
          attachPhysicalWeld(ww, boss, {
            id: 800 + i, cls: 'ValisMinion', gunName: enableGun ? 'LightRippers' : null,
            inertia: SHIPS.ValisMinion.inertia,
            x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0,
            d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 },
          }, { enableShield: true, enableGun });
        }
      },
    });
    const h = w.hero;
    const basePilot = brush(late(ring26(w, { hands: hand, side: 'plain', pull: 0 })), 5);
    const hr = rng(seed * 7331 + 19);
    let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
    while (w.t < 90 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (!boss) boss = foes(w)[0];
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      if (doRip && boss?.alive) {
        seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
        while (seenBoss.length > 1 && w.t - seenBoss[1].t >= hand.see) seenBoss.shift();
        const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = hand.start + (hand.wander - hand.start) * Math.min(1, hOn / hand.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
        const curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
        if (myTow) {
          if (w.t - hookT >= 0.45) { const bn = nose(boss); b.press({ x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 }); }
        } else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && boss.welds?.length) {
          ammo--; hookT = w.t; b.press(curAim);
        }
      }
      b.act(w, foes(w));
      step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id !== 0) totHits++;
        if (e.e === 'kill' && e.by === 0) totKills++;
        if (e.e === 'rip_plate') totRips++;
        if (e.e === 'hook' && boss && e.by === boss.id) totRopes++;
        if (e.e === 'weld' && w.t > 0.1) totRew++;
      }
    }
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) won++; else if (h.alive) unf++;
    totT += w.t;
    totDmg += Math.max(0, h.d.hull - (h.alive ? h.hull : 0));
  }
  const n = SEEDS.length, mins = totT / 60;
  return {
    won: +(100 * won / n).toFixed(1), alive: +(100 * alive / n).toFixed(1), unf: +(100 * unf / n).toFixed(1),
    t: +(totT / n).toFixed(1), hullLost: +(totDmg / n).toFixed(1),
    hm: +(totHits / Math.max(1e-6, mins)).toFixed(2), km: +(totKills / Math.max(1e-6, mins)).toFixed(2),
    rips: +(totRips / n).toFixed(2), ropes: +(totRopes / n).toFixed(2), rew: +(totRew / n).toFixed(2),
    far: +(100 * farN / Math.max(1, totN)).toFixed(1),
  };
}

console.log('=== DEV Q1: Solo Boss with 0, 1, 2, 3 plates (644001..644016, n=16) ===');
for (const [label, enableGun] of [['ARMED PLATES (shield + LightRippers)', true], ['SHIELD-ONLY PLATES (no bolted gun)', false]]) {
  console.log('\n--- ' + label + ' ---');
  for (const hand of ['typical', 'best10']) {
    for (const doRip of [false, true]) {
      const mode = `${hand}_${doRip ? 'rip' : 'guns'}`;
      for (const np of [0, 1, 2, 3]) {
        if (np === 0 && doRip) continue;
        const r = runArm(np, hand, doRip, enableGun);
        console.log(`${mode.padEnd(13)} ${np}p | won=${String(r.won).padStart(5)}% alive=${String(r.alive).padStart(5)}% unf=${String(r.unf).padStart(4)}% | t=${String(r.t).padStart(4)}s hullLost=${String(r.hullLost).padStart(5)} | h/m=${String(r.hm).padStart(5)} k/m=${String(r.km).padStart(4)} | rips=${r.rips} ropes=${r.ropes} rew=${r.rew} >60u=${r.far}%`);
      }
    }
  }
}
