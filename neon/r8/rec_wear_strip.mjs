// Record a real-game-camera 6-frame sequence of the player wearing a dead Shoal on Vanguard's nose
// and Shoal hooking + ripping their dead mate right back off the player's nose (dev seed 640005).
import fs from 'node:fs';
import { createWorld, step, foes, dist, clearLine, rocksNear } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import { weldWorldPos } from '../r6/weld_phys.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';

const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

// Deterministic search on dev seeds 640001..640012 for first clean wear -> block -> shoal counter-rip sequence
for (const seed of [640001, 640002, 640003, 640004, 640005, 640006, 640007, 640008]) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const more = reinforce(w, 'shoal');
  const b = shoalR8('shoal', { homeSafe: false, allowRip: false, wearGun: true, shoalWantsHeroHull: true });
  const h = w.hero, cam = camera({ aspect: 16 / 9 });
  const basePilot = brush(late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 })), 5);
  let wearCd = -9, e0 = 0, tWear = null, tShoalHook = null, tShoalRip = null;
  const frames = [], rockSet = new Map();

  while (w.t <= 55 && h.alive) {
    more(); basePilot.act(w, h);
    const F = foes(w), st = b.stats();
    if (!(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl) && (w.t - wearCd) > 2.5) {
      const loose = st.hulls.filter(c => c.alive && c.armed && dist(h, c) < 32 && clearLine(w, h, c))
        .sort((a, q) => dist(h, a) - dist(h, q))[0];
      if (loose) { wearCd = w.t; b.wear({ x: loose.x, y: loose.y, pad: 4.5 }); }
    }
    b.act(w, F); step(w);
    const near = F.reduce((a, s) => !a || dist(s, h) < dist(a, h) ? s : a, null);
    cam.look(h, F, near, 0.02);

    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0];
      if (e.e === 'hero_wear_weld' && tWear === null) tWear = +e.t.toFixed(2);
      if (e.e === 'shoal_rip_hero_hull' && tWear !== null && tShoalRip === null) tShoalRip = +e.t.toFixed(2);
    }
    if (tWear !== null && tShoalHook === null && w.tethers.some(r => r.pullingHeroHull)) tShoalHook = +w.t.toFixed(2);

    if (w.tick % 5 === 0) {
      for (const rk of rocksNear(w, { x: cam.x, y: cam.y }, cam.wide + 15)) {
        rockSet.set(`${rk.x.toFixed(1)},${rk.y.toFixed(1)}`, [+rk.x.toFixed(1), +rk.y.toFixed(1), +rk.r.toFixed(1)]);
      }
      frames.push({
        t: +w.t.toFixed(2),
        cam: [+cam.x.toFixed(2), +cam.y.toFixed(2), +cam.wide.toFixed(2), +cam.half.toFixed(2)],
        hero: [
          +h.x.toFixed(2), +h.y.toFixed(2), +h.yaw.toFixed(3), +Math.max(0, h.cmd.thrust).toFixed(2),
          (h.welds ?? []).map(wld => { const wp = weldWorldPos(h, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; }),
        ],
        foes: F.map(s => [
          s.id, +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), +Math.max(0, s.cmd.thrust).toFixed(2), s.rank === 'rival' ? 1 : 0,
          (s.welds ?? []).map(wld => { const wp = weldWorldPos(s, wld); return [+wp.x.toFixed(2), +wp.y.toFixed(2), wld.flash > 0 ? 1 : 0]; }),
        ]),
        hulls: st.hulls.filter(c => c.alive).map(c => [c.id, +c.x.toFixed(2), +c.y.toFixed(2), +c.yaw.toFixed(3), c.armed ? 1 : 0]),
        ropes: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.isTrawl ? 1 : (r.pullingHeroHull ? 2 : 0)]),
        shots: w.shots.map(q => [+q.x.toFixed(1), +q.y.toFixed(1), +q.vx.toFixed(1), +q.vy.toFixed(1), q.by.side]),
      });
    }
    if (tShoalRip !== null && w.t >= tShoalRip + 3.0) break;
  }
  console.log(`seed ${seed}: tWear=${tWear} tShoalHook=${tShoalHook} tShoalRip=${tShoalRip} hBlk=${b.stats().heroShieldBlocks}`);
  if (tWear !== null && tShoalHook !== null && tShoalRip !== null) {
    fs.writeFileSync(new URL('./wear_strip_frames.json', import.meta.url), JSON.stringify({ seed, tWear, tShoalHook, tShoalRip, rocks: [...rockSet.values()], fr: frames }));
    console.log('Saved wear_strip_frames.json from seed', seed);
    break;
  }
}
