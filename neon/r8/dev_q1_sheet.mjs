// Round 8 Dev Probe 1 (DEV SEEDS ONLY 640001..640006, NEVER SCORED):
// Inspects how current scrapWeld('boss', { derelicts: 0 }) behaves at real game camera (opus/r4/screen.mjs)
// when a pilot hooks and rips plates off, comparing wants_hulls vs indifferent.
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, headingOf, wrap, clearLine, rng, SHIPS, rocksNear } from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos } from '../r6/weld_phys.mjs';
import shoalDev from '../r7/shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';

const RAD = Math.PI / 180;
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runRow(seed, wantHulls) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
    team: { faction: 'shoal', minions: 0, rivals: 1 }, range: 32,
  });
  const b = shoalDev('shoal', {
    derelicts: 0, allowBank: false, allowRip: true, wantHulls,
    onInit(ww, team) {
      const boss = team.find(s => s.rank === 'rival') ?? team[0];
      for (let i = 0; i < 3; i++) {
        attachPhysicalWeld(ww, boss, {
          id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia,
          x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 },
        }, { enableShield: true, enableGun: true });
      }
    },
  });
  const h = w.hero, cam = camera({ aspect: 16 / 9 });
  const basePilot = brush(late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0, R: 24 })), 5);
  const hr = rng(seed * 7331 + 19);
  let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
  let rips = 0, rewelds = 0, bossRopes = 0, firstRipT = null, firstBossRopeT = null, firstReweldT = null;
  let bossTowTicks = 0, bossTowFireTicks = 0, bossAwayNoseTicks = 0, looseOnScreenTicks = 0, looseTotalTicks = 0;

  while (w.t <= 24 && h.alive && foes(w).length) {
    basePilot.act(w, h);
    if (!boss) boss = foes(w)[0];
    if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
    let curAim = boss ? { x: boss.x, y: boss.y, pad: 1.6 } : { x: 0, y: 0, pad: 1.6 };
    if (boss?.alive) {
      seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
      while (seenBoss.length > 1 && w.t - seenBoss[1].t >= HANDS_B10.see) seenBoss.shift();
      const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
      hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
      const sigDeg = HANDS_B10.start + (HANDS_B10.wander - HANDS_B10.start) * Math.min(1, hOn / HANDS_B10.tighten);
      const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
      const dP = Math.hypot(px - h.x, py - h.y) || 20;
      curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
    }
    const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
    if (boss?.alive) {
      if (myTow) {
        if (w.t - hookT >= 0.45) {
          // Throw plate laterally/forward so it stays near screen and boss must turn away to fetch it
          const dx = boss.x - h.x, dy = boss.y - h.y, L = Math.hypot(dx, dy) || 1;
          const sx = -dy / L, sy = dx / L;
          b.press({ x: boss.x + sx * 22 + dx / L * 8, y: boss.y + sy * 22 + dy / L * 8 });
        }
      } else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 2.5 && boss.welds?.length) {
        ammo--; hookT = w.t; b.press(curAim);
      }
    }
    b.act(w, foes(w));
    step(w);
    cam.look(h, foes(w), boss?.alive ? boss : null, 0.02);

    const bTow = boss?.alive ? w.tethers.find(r => r.a === boss && r.b.rank === 'salvage') : null;
    if (bTow) {
      bossTowTicks++;
      if (boss.cmd.fire) bossTowFireTicks++;
    }
    if (boss?.alive && firstRipT != null) {
      const offHero = Math.abs(wrap(headingOf(h.x - boss.x, h.y - boss.y) - boss.yaw)) * 180 / Math.PI;
      if (offHero > 60) bossAwayNoseTicks++;
    }
    const liveH = b.stats().hulls.filter(c => c.alive);
    if (liveH.length) {
      looseTotalTicks++;
      if (liveH.some(c => cam.sees(c, 1))) looseOnScreenTicks++;
    }
    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0];
      if (e.e === 'rip_plate') { rips++; if (firstRipT === null) firstRipT = +e.t.toFixed(2); }
      if (e.e === 'weld' && w.t > 0.1) { rewelds++; if (firstReweldT === null) firstReweldT = +e.t.toFixed(2); }
      if (e.e === 'hook' && boss && e.by === boss.id) { bossRopes++; if (firstBossRopeT === null) firstBossRopeT = +e.t.toFixed(2); }
    }
  }
  return {
    seed, crew: wantHulls ? 'wants_hulls' : 'indifferent', endT: +w.t.toFixed(1),
    hAlive: h.alive, bAlive: !!boss?.alive, rips, firstRipT, bossRopes, firstBossRopeT,
    rewelds, firstReweldT, towSec: +(bossTowTicks * 0.02).toFixed(2), towFire: bossTowFireTicks,
    awaySec: +(bossAwayNoseTicks * 0.02).toFixed(2),
    looseScrPct: looseTotalTicks ? +(100 * looseOnScreenTicks / looseTotalTicks).toFixed(0) : 0,
    camHalf: +cam.half.toFixed(1), camWide: +cam.wide.toFixed(1),
  };
}

console.log('=== DEV PROBE Q1 (640001..640006, real camera, derelicts=0) ===');
for (const s of [640001, 640002, 640003, 640004, 640005, 640006]) {
  console.log(JSON.stringify(runRow(s, s % 2 === 1)));
}
