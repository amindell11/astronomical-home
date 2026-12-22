// Round 8 Dev Probe 1b (DEV SEEDS ONLY 640001..640006, NEVER SCORED):
// Tests fixing the tick-0 instant re-hook bug (ripCd=1.8 s on the carrier when a plate is ripped off)
// + full-length boss tow line (len: dist(s, freeHull), reel: 1.0, min: 5.5) at real game camera (opus/r4/screen.mjs).
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, headingOf, wrap, clearLine, rng, SHIPS, rocksNear } from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos } from '../r6/weld_phys.mjs';
import shoal from '../brains/shoal.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';

const RAD = Math.PI / 180;
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

// Lightweight dev wrapper to test ripCd + longer visible tow line without touching shoal.mjs yet
import shoalR7Dev from '../r7/shoal_r7_dev.mjs';

function recordRow(seed, wantHulls, { hands = HANDS_B10, ripHold = 0.70, maxT = 22 } = {}) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
    team: { faction: 'shoal', minions: 0, rivals: 1 }, range: 28,
  });
  const b = shoalR7Dev('shoal', {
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
  const basePilot = brush(late(ring26(w, { hands, side: 'plain', pull: 0, R: 25 })), 5);
  const hr = rng(seed * 7331 + 19);
  let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
  let lastHeroHitT = -9, lastBossHitT = -9, lastPlateBlockT = -9;
  let rips = 0, rewelds = 0, bossRopes = 0, ripCooldownUntil = -1;
  const frames = [], rockSet = new Map();

  while (w.t <= maxT && h.alive && foes(w).length) {
    basePilot.act(w, h);
    if (!boss) boss = foes(w)[0];
    if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
    let curAim = boss ? { x: boss.x, y: boss.y, pad: 1.6 } : { x: 0, y: 0, pad: 1.6 };
    if (boss?.alive) {
      seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
      while (seenBoss.length > 1 && w.t - seenBoss[1].t >= hands.see) seenBoss.shift();
      const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
      hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
      const sigDeg = hands.start + (hands.wander - hands.start) * Math.min(1, hOn / hands.tighten);
      const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD;
      const dP = Math.hypot(px - h.x, py - h.y) || 20;
      curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
    }
    const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
    if (boss?.alive) {
      if (myTow) {
        if (w.t - hookT >= ripHold) {
          const dx = boss.x - h.x, dy = boss.y - h.y, L = Math.hypot(dx, dy) || 1;
          const sx = -dy / L, sy = dx / L;
          b.press({ x: boss.x + sx * 24 + dx / L * 6, y: boss.y + sy * 24 + dy / L * 6 });
        }
      } else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 4.5 && boss.welds?.length) {
        ammo--; hookT = w.t; b.press(curAim);
      }
    }

    // Simulate ripGrace: prevent boss from insta-re-hooking a plate on the same tick it was ripped off!
    const hadTethers = new Set(w.tethers);
    b.act(w, foes(w));
    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0];
      if (e.e === 'hit' && e.id === 0) lastHeroHitT = e.t;
      if (e.e === 'hit' && boss && e.id === boss.id) lastBossHitT = e.t;
      if (e.e === 'weld_block') lastPlateBlockT = e.t;
      if (e.e === 'rip_plate') { rips++; ripCooldownUntil = w.t + 1.5; }
      if (e.e === 'weld' && w.t > 0.1) rewelds++;
    }
    // Enforce ripGrace and full-length initial tow cable on newly created boss tethers
    for (let i = w.tethers.length - 1; i >= 0; i--) {
      const r = w.tethers[i];
      if (!hadTethers.has(r) && boss && r.a === boss && r.b.rank === 'salvage') {
        if (w.t < ripCooldownUntil) {
          w.tethers.splice(i, 1);
        } else {
          r.len = Math.max(6.5, dist(r.a, r.b));
          r.reel = 1.0;
          r.min = 5.5;
          bossRopes++;
        }
      }
    }

    step(w);
    cam.look(h, foes(w), boss?.alive ? boss : null, 0.02);

    if (w.tick % 5 === 0) {
      for (const rk of rocksNear(w, { x: cam.x, y: cam.y }, cam.wide + 15)) {
        rockSet.set(`${rk.x.toFixed(1)},${rk.y.toFixed(1)}`, [+rk.x.toFixed(1), +rk.y.toFixed(1), +rk.r.toFixed(1)]);
      }
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        cam: [+cam.x.toFixed(2), +cam.y.toFixed(2), +cam.wide.toFixed(2), +cam.half.toFixed(2)],
        sh: +h.shield.toFixed(1), hl: +h.hull.toFixed(1), shM: h.d.shield, hlM: h.d.hull,
        bHp: boss?.alive ? +((boss.hull + boss.shield) / (boss.d.hull + boss.d.shield)).toFixed(3) : 0,
        hHit: +(w.t - lastHeroHitT).toFixed(2),
        bHit: +(w.t - lastBossHitT).toFixed(2),
        pBlk: +(w.t - lastPlateBlockT).toFixed(2),
        hero: [+h.x.toFixed(2), +h.y.toFixed(2), +h.yaw.toFixed(3), +Math.max(0, h.cmd.thrust).toFixed(2)],
        boss: boss?.alive ? [
          +boss.x.toFixed(2), +boss.y.toFixed(2), +boss.yaw.toFixed(3), +Math.max(0, boss.cmd.thrust).toFixed(2),
          (boss.welds ?? []).map(wld => { const wp = weldWorldPos(boss, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; }),
        ] : null,
        hulls: st.hulls.filter(c => c.alive).map(c => [c.id, +c.x.toFixed(2), +c.y.toFixed(2), +c.yaw.toFixed(3)]),
        ropes: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.isTrawl ? 1 : 0]),
        shots: w.shots.map(q => [+q.x.toFixed(1), +q.y.toFixed(1), +q.vx.toFixed(1), +q.vy.toFixed(1), q.by.side]),
      });
    }
  }
  return {
    seed, crew: wantHulls ? 'wants_hulls' : 'indifferent', endT: +w.t.toFixed(1),
    heroAlive: h.alive, bossAlive: !!boss?.alive, rips, rewelds, bossRopes,
    rocks: [...rockSet.values()], fr: frames,
  };
}

const rows = [];
for (const s of [640001, 640002, 640003, 640004, 640005, 640006]) {
  const r = recordRow(s, s % 2 === 1);
  rows.push(r);
  console.log(s, r.crew.padEnd(11), `endT=${r.endT}s rips=${r.rips} bossRopes=${r.bossRopes} rewelds=${r.rewelds} hAlive=${r.heroAlive} bAlive=${r.bossAlive}`);
}
fs.writeFileSync(new URL('./dev_sheet_frames.json', import.meta.url), JSON.stringify(rows));
