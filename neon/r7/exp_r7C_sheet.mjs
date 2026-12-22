// Round 7 Held-Out Block R7-C (fresh untouched seeds 633001..633006, n=6, friends=game, bump=game, heals=all, soft):
// Deterministic rule frozen in neon/r7/guesses.md BEFORE running:
//   - Odd seeds (633001, 633003, 633005): Boss A (wants hulls: exact current Shoal 3-hull boss)
//   - Even seeds (633002, 633004, 633006): Boss B (doesn't care about hulls: identical 3-hull boss with wantHulls: false)
//   - Identical typical human-miss harpoon-ripping pilot on all 6 maps; records frames at 5 Hz up to 46 s.
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng, SHIPS, rocksNear } from '../../petri/core.mjs';
import { attachPhysicalWeld, weldWorldPos } from '../r6/weld_phys.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const RAD = Math.PI / 180;
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function recordRow(seed, wantHulls) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
    team: { faction: 'shoal', minions: 0, rivals: 1 },
  });
  const b = shoalDev('shoal', {
    derelicts: 1, allowBank: false, allowRip: true, wantHulls,
    onInit(ww, team, hulls) {
      const boss = team.find(s => s.rank === 'rival') ?? team[0];
      for (let i = 0; i < 3; i++) {
        attachPhysicalWeld(ww, boss, {
          id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia,
          x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 },
        }, { enableShield: true, enableGun: true });
      }
      if (hulls.length) {
        const c = hulls[0], dx = boss.x - ww.hero.x, dy = boss.y - ww.hero.y, L = Math.hypot(dx, dy) || 1;
        c.x = ww.hero.x + dx / L * 16; c.y = ww.hero.y + dy / L * 16; c.vx = 0; c.vy = 0; c.sorted = false;
      }
    },
  });
  const h = w.hero, basePilot = brush(late(ring26(w, { hands: HANDS_TYP })), 5), hr = rng(seed * 7331 + 19);
  let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, boss = null;
  let lastHeroHitT = -9, lastBossHitT = -9, lastPlateBlockT = -9, rips = 0, rewelds = 0, bossRopes = 0;
  const frames = [];
  const rockSet = new Map();

  while (w.t <= 46 && h.alive && foes(w).length) {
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
      if (e.e === 'hit' && e.id === 0) lastHeroHitT = e.t;
      if (e.e === 'hit' && boss && e.id === boss.id) lastBossHitT = e.t;
      if (e.e === 'weld_block') lastPlateBlockT = e.t;
      if (e.e === 'rip_plate') rips++;
      if (e.e === 'weld' && w.t > 0.1) rewelds++;
      if (e.e === 'hook' && boss && e.by === boss.id) bossRopes++;
    }
    if (w.tick % 10 === 0) {
      for (const rk of rocksNear(w, h, 70)) rockSet.set(`${rk.x.toFixed(1)},${rk.y.toFixed(1)}`, [+rk.x.toFixed(1), +rk.y.toFixed(1), +rk.r.toFixed(1)]);
      const st = b.stats();
      frames.push({
        t: +w.t.toFixed(2),
        sh: +h.shield.toFixed(1), hl: +h.hull.toFixed(1),
        shM: h.d.shield, hlM: h.d.hull,
        bHp: boss?.alive ? +((boss.hull + boss.shield) / (boss.d.hull + boss.d.shield)).toFixed(3) : 0,
        hHit: +(w.t - lastHeroHitT).toFixed(2),
        bHit: +(w.t - lastBossHitT).toFixed(2),
        pBlk: +(w.t - lastPlateBlockT).toFixed(2),
        hero: [+h.x.toFixed(2), +h.y.toFixed(2), +h.yaw.toFixed(3), +Math.max(0, h.cmd.thrust).toFixed(2)],
        boss: boss?.alive ? [
          +boss.x.toFixed(2), +boss.y.toFixed(2), +boss.yaw.toFixed(3), +Math.max(0, boss.cmd.thrust).toFixed(2),
          (boss.welds ?? []).map(wld => { const wp = weldWorldPos(boss, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; }),
        ] : null,
        hulls: st.hulls.filter(c => c.alive).map(c => [+c.x.toFixed(2), +c.y.toFixed(2), +c.yaw.toFixed(3)]),
        ropes: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.isTrawl ? 1 : 0]),
        shots: w.shots.map(q => [+q.x.toFixed(1), +q.y.toFixed(1), +q.vx.toFixed(1), +q.vy.toFixed(1), q.by.side]),
      });
    }
  }
  return {
    seed,
    crew: wantHulls ? 'wants_hulls' : 'indifferent',
    endT: +w.t.toFixed(1),
    heroAlive: h.alive,
    bossAlive: !!boss?.alive,
    rips, rewelds, bossRopes,
    rocks: [...rockSet.values()],
    fr: frames,
  };
}

const rows = [];
for (const s of [633001, 633002, 633003, 633004, 633005, 633006]) {
  rows.push(recordRow(s, s % 2 === 1));
}
fs.writeFileSync(new URL('./boss_sheet_frames.json', import.meta.url), JSON.stringify(rows));
// Print aggregate summary only (do NOT print per-row shuffled key!)
const aR = rows.filter(r => r.crew === 'wants_hulls'), bR = rows.filter(r => r.crew === 'indifferent');
console.log('Recorded 6 blind sheet rows (633001..633006):');
console.log('  wants_hulls (n=3): rips=', aR.map(r => r.rips), 'bossRopes=', aR.map(r => r.bossRopes), 'rewelds=', aR.map(r => r.rewelds), 'endT=', aR.map(r => r.endT));
console.log('  indifferent (n=3): rips=', bR.map(r => r.rips), 'bossRopes=', bR.map(r => r.bossRopes), 'rewelds=', bR.map(r => r.rewelds), 'endT=', bR.map(r => r.endT));
