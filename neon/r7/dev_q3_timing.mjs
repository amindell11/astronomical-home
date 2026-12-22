// Round 7 Dev Probe 2 (DEV SEEDS ONLY 630001..630006, n=6, NEVER SCORED):
// Inspects event timings on Boss A (wants hulls) vs Boss B (wantHulls: false) under typical human-miss rip
// so we pick the cleanest 10-frame timestamp grid BEFORE touching held-out 633001..633006.
import { createWorld, step, foes, dist, nose, clearLine, rng, SHIPS } from '../../petri/core.mjs';
import { attachPhysicalWeld } from '../r6/weld_phys.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const RAD = Math.PI / 180;
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function probeBoss(seed, wantHulls) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 0, rivals: 1 } });
  const b = shoalDev('shoal', {
    derelicts: 1, allowBank: false, allowRip: true, wantHulls,
    onInit(ww, team, hulls) {
      const boss = team.find(s => s.rank === 'rival') ?? team[0];
      for (let i = 0; i < 3; i++) attachPhysicalWeld(ww, boss, { id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 } }, { enableShield: true, enableGun: true });
      if (hulls.length) { const c = hulls[0], dx = boss.x - ww.hero.x, dy = boss.y - ww.hero.y, L = Math.hypot(dx, dy) || 1; c.x = ww.hero.x + dx / L * 16; c.y = ww.hero.y + dy / L * 16; c.vx = 0; c.vy = 0; c.sorted = false; }
    },
  });
  const h = w.hero, basePilot = brush(late(ring26(w, { hands: HANDS_TYP })), 5), hr = rng(seed * 7331 + 19);
  let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
  const ripTs = [], ropeTs = [], weldTs = [];
  const rippedIds = new Set();
  while (w.t < 60 && h.alive && foes(w).length) {
    basePilot.act(w, h);
    if (!boss) boss = foes(w)[0];
    if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
    let curAim = boss ? { x: boss.x, y: boss.y, pad: 1.6 } : { x: 0, y: 0, pad: 1.6 };
    if (boss?.alive) {
      seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
      while (seenBoss.length > 1 && w.t - seenBoss[1].t >= HANDS_TYP.see) seenBoss.shift();
      const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
      hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
      const sigDeg = HANDS_TYP.start + (HANDS_TYP.wander - HANDS_TYP.start) * Math.min(1, hOn / HANDS_TYP.tighten);
      const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
      const dP = Math.hypot(px - h.x, py - h.y) || 20;
      curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
    }
    const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
    if (boss?.alive) {
      if (myTow) { if (w.t - hookT >= 0.45) { const bn = nose(boss); b.press({ x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 }); } }
      else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && boss.welds?.length) { ammo--; hookT = w.t; b.press(curAim); }
    }
    b.act(w, foes(w)); step(w);
    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0];
      if (e.e === 'rip_plate') { ripTs.push(+e.t.toFixed(1)); const lh = b.stats().hulls.at(-1); if (lh) rippedIds.add(lh.id); }
      if (e.e === 'weld' && w.t > 0.1) weldTs.push(+e.t.toFixed(1));
    }
    if (boss?.alive && w.tethers.some(r => r.a === boss && rippedIds.has(r.b.id)) && (!ropeTs.length || w.t - ropeTs.at(-1) > 2)) ropeTs.push(+w.t.toFixed(1));
  }
  console.log(`seed=${seed} want=${wantHulls ? 'YES' : 'NO '} end=${w.t.toFixed(1)}s heroAlive=${h.alive} bossAlive=${!!boss?.alive} rips=${JSON.stringify(ripTs)} ropes=${JSON.stringify(ropeTs)} rewelds=${JSON.stringify(weldTs)}`);
}

for (const s of [630001, 630002, 630003, 630004, 630005, 630006]) {
  probeBoss(s, s % 2 === 1);
}
