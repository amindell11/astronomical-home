// Round 8 Held-Out Block R8-A (fresh untouched seeds 641051..641056, n=6, friends=game, bump=game, heals=all, soft):
// (First try 641001..641006 retired honestly after 9.5 u latch only caught 1/3 boss ropes; upgraded to 18 u reel-in on dev.)
// Deterministic rule frozen in neon/r8/guesses.md BEFORE running:
//   - Odd seeds (641051, 641053, 641055): Boss A (wants_hulls, fetchFix: true with 18 u reel-in)
//   - Even seeds (641052, 641054, 641056): Boss B (indifferent control, wantHulls: false)
//   - Identical best10 harpoon-ripping pilot at real game camera (opus/r4/screen.mjs, 16:9),
//     neutral silver-white cable on BOTH player harpoon and boss tow ropes so color cannot sort rows.
//   - Key is written only by render_r8_sheet.py to neon/r8/boss_sheet_key.json; never printed.
import fs from 'node:fs';
import { createWorld, step, foes, dist, headingOf, wrap, clearLine, rng, SHIPS, rocksNear } from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos } from '../r6/weld_phys.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';

const RAD = Math.PI / 180;
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function recordRow(seed, wantHulls) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
    team: { faction: 'shoal', minions: 0, rivals: 1 }, range: 28,
  });
  const b = shoalR8('shoal', {
    derelicts: 0, allowBank: false, allowRip: true, wantHulls, fetchFix: true,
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
  const basePilot = brush(late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0, R: 25 })), 5);
  const hr = rng(seed * 7331 + 19);
  let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
  let lastHeroHitT = -9, lastBossHitT = -9, lastPlateBlockT = -9;
  let rips = 0, rewelds = 0, bossRopes = 0, towTicks = 0, awayTicks = 0, firstRipT = null;
  const frames = [], rockSet = new Map();

  while (w.t <= 22 && h.alive && foes(w).length) {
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
        if (w.t - hookT >= 0.85) {
          const dx = boss.x - h.x, dy = boss.y - h.y, L = Math.hypot(dx, dy) || 1;
          const sx = -dy / L, sy = dx / L;
          b.press({ x: boss.x + sx * 24 + dx / L * 6, y: boss.y + sy * 24 + dy / L * 6 });
        }
      } else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 4.5 && boss.welds?.length) {
        ammo--; hookT = w.t; b.press(curAim);
      }
    }
    b.act(w, foes(w));
    step(w);
    cam.look(h, foes(w), boss?.alive ? boss : null, 0.02);

    if (boss?.alive && w.tethers.some(r => r.a === boss && r.b.rank === 'salvage')) towTicks++;
    if (boss?.alive && firstRipT != null && Math.abs(wrap(headingOf(h.x - boss.x, h.y - boss.y) - boss.yaw)) * 180 / Math.PI > 60) awayTicks++;

    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0];
      if (e.e === 'hit' && e.id === 0) lastHeroHitT = e.t;
      if (e.e === 'hit' && boss && e.id === boss.id) lastBossHitT = e.t;
      if (e.e === 'weld_block') lastPlateBlockT = e.t;
      if (e.e === 'rip_plate') { rips++; if (firstRipT === null) firstRipT = +e.t.toFixed(2); }
      if (e.e === 'weld' && w.t > 0.1) rewelds++;
      if (e.e === 'hook' && boss && e.by === boss.id) bossRopes++;
    }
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
    towSec: +(towTicks * 0.02).toFixed(1), awaySec: +(awayTicks * 0.02).toFixed(1),
    rocks: [...rockSet.values()], fr: frames,
  };
}

const rows = [];
for (const s of [641051, 641052, 641053, 641054, 641055, 641056]) {
  rows.push(recordRow(s, s % 2 === 1));
}
fs.writeFileSync(new URL('./boss_sheet_frames.json', import.meta.url), JSON.stringify(rows));
const aR = rows.filter(r => r.crew === 'wants_hulls'), bR = rows.filter(r => r.crew === 'indifferent');
console.log('Recorded 6 held-out blind sheet rows (641051..641056):');
console.log('  wants_hulls (n=3): rips=', aR.map(r => r.rips), 'bossRopes=', aR.map(r => r.bossRopes), 'towSec=', aR.map(r => r.towSec), 'awaySec=', aR.map(r => r.awaySec), 'rewelds=', aR.map(r => r.rewelds));
console.log('  indifferent (n=3): rips=', bR.map(r => r.rips), 'bossRopes=', bR.map(r => r.bossRopes), 'towSec=', bR.map(r => r.towSec), 'awaySec=', bR.map(r => r.awaySec), 'rewelds=', bR.map(r => r.rewelds));
