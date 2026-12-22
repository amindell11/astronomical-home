// Round 8 tick-for-tick parity check between neon/brains/shoal.mjs (+ scrapWeld('boss')) and neon/r8/shoal_r8_dev.mjs.
// Verifies:
//   1. Ordinary shoal('shoal') defaults to homeSafe: false (restored Round 6 balance).
//   2. Zero side effects from Q nose-wear support when player never presses Q (maxErr = 0.000000).
//   3. scrapWeld('boss') matches scored fetchFix boss tick-for-tick (maxErr = 0.000000).
//   4. KeyQ wear mode works cleanly inside shoal.mjs (215 -> 430 t, I = 762.6, blocks shots, Shoal counter-rip).
import { createWorld, step, foes, dist, clearLine, SHIPS } from '../../petri/core.mjs';
import shoal from '../brains/shoal.mjs';
import scrapWeld from '../brains/scrap_weld.mjs';
import { attachPhysicalWeld } from '../r6/weld_phys.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };

function maxStateDiff(w1, w2) {
  let err = Math.abs(w1.hero.x - w2.hero.x) + Math.abs(w1.hero.y - w2.hero.y) + Math.abs(w1.hero.hull - w2.hero.hull) + Math.abs(w1.hero.shield - w2.hero.shield);
  for (let i = 0; i < Math.min(w1.ships.length, w2.ships.length); i++) {
    const a = w1.ships[i], b = w2.ships[i];
    err = Math.max(err, Math.abs(a.x - b.x), Math.abs(a.y - b.y), Math.abs(a.vx - b.vx), Math.abs(a.vy - b.vy), Math.abs(a.hull - b.hull), Math.abs(a.d.mass - b.d.mass));
  }
  return err;
}

// 1 & 2: shoal('shoal') default (homeSafe: false) vs shoal('shoal', { homeSafe: false, shoalWantsHeroHull: false })
{
  const w1 = createWorld({ seed: 641101, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const w2 = createWorld({ seed: 641101, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b1 = shoal('shoal');
  const b2 = shoal('shoal', { homeSafe: false, shoalWantsHeroHull: false });
  const p1 = late(ring26(w1, { hands: HANDS_B10, side: 'plain', pull: 0 }));
  const p2 = late(ring26(w2, { hands: HANDS_B10, side: 'plain', pull: 0 }));
  let err = 0;
  for (let k = 0; k < 600 && w1.hero.alive && foes(w1).length; k++) {
    p1.act(w1, w1.hero); b1.act(w1, foes(w1)); step(w1);
    p2.act(w2, w2.hero); b2.act(w2, foes(w2)); step(w2);
    err = Math.max(err, maxStateDiff(w1, w2));
  }
  console.log(`Check 1 (shoal default parity, Q unused): maxErr=${err.toFixed(6)}`);
  if (err > 1e-9) process.exit(1);
}

// 3: scrapWeld('boss') vs scored shoalR8 fetchFix boss (exact tick-for-tick with E-key rip!)
{
  const mk = (seed, useProd) => {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 0, rivals: 1 }, range: 28 });
    const b = useProd ? scrapWeld('boss', { derelicts: 0 }) : shoalR8('shoal', {
      derelicts: 0, allowBank: false, allowRip: true, fetchFix: true,
      onInit(ww, team) {
        const boss = team.find(s => s.rank === 'rival') ?? team[0];
        for (let i = 0; i < 3; i++) attachPhysicalWeld(ww, boss, { id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 } }, { enableShield: true, enableGun: true });
      },
    });
    return { w, b, p: late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 })) };
  };
  const a = mk(641105, true), c = mk(641105, false);
  let err = 0;
  for (let k = 0; k < 600 && a.w.hero.alive && foes(a.w).length; k++) {
    for (const u of [a, c]) {
      u.p.act(u.w, u.w.hero);
      const boss = foes(u.w)[0];
      if (k === 15 && boss) u.b.press({ x: boss.x, y: boss.y, pad: 4.5 });
      if (k === 55 && boss) u.b.press({ x: boss.x + 20, y: boss.y + 15 });
      u.b.act(u.w, foes(u.w)); step(u.w);
    }
    err = Math.max(err, maxStateDiff(a.w, c.w));
  }
  console.log(`Check 2 (scrapWeld('boss') vs scored fetchFix): maxErr=${err.toFixed(6)}`);
  if (err > 1e-9) process.exit(1);
}

// 4: KeyQ wear mode smoke inside production shoal.mjs
{
  const w = createWorld({ seed: 640001, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = shoal('shoal');
  const h = w.hero, p = late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 }));
  let wearCd = -9, peakMass = h.d.mass, peakI = h.d.inertia;
  for (let k = 0; k < 2500 && h.alive && foes(w).length; k++) {
    p.act(w, h);
    const F = foes(w), st = b.stats();
    if (!(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl) && (w.t - wearCd) > 2.5) {
      const loose = st.hulls.filter(c => c.alive && c.armed && dist(h, c) < 32 && clearLine(w, h, c)).sort((x, y) => dist(h, x) - dist(h, y))[0];
      if (loose) { wearCd = w.t; b.wear({ x: loose.x, y: loose.y, pad: 4.5 }); }
    }
    b.act(w, F); step(w);
    peakMass = Math.max(peakMass, h.d.mass); peakI = Math.max(peakI, h.d.inertia);
  }
  const st = b.stats();
  console.log(`Check 3 (shoal.mjs KeyQ wear smoke): wears=${st.heroWeldsDone} peakMass=${peakMass.toFixed(1)} peakI=${peakI.toFixed(1)} hBlk=${st.heroShieldBlocks} sHooks=${st.shoalHeroHooks} sRips=${st.shoalHeroRips}`);
  if (st.heroWeldsDone < 1 || peakMass < 429) process.exit(1);
}

// 5: Quiet-pass non-armed derelicts parity (fetchFix off vs on when no armed hulls exist)
{
  const mk = (ff) => {
    const w = createWorld({ seed: 641111, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoal('shoal', { homeSafe: false, fetchFix: ff });
    return { w, b };
  };
  const a = mk(true), c = mk(false);
  let err = 0;
  for (let k = 0; k < 600 && a.w.hero.alive; k++) {
    for (const u of [a, c]) {
      u.w.hero.cmd = { thrust: 0.4, strafe: 0.4, yaw: 0, fire: false };
      u.b.act(u.w, foes(u.w)); step(u.w);
    }
    err = Math.max(err, maxStateDiff(a.w, c.w));
  }
  console.log(`Check 4 (quiet-pass non-armed parity, fetchFix true vs false): maxErr=${err.toFixed(6)}`);
  if (err > 1e-9) process.exit(1);
}

// 6: play.html production shoal.mjs KeyQ wear vs scored shoal_r8_dev.mjs (exact tick-for-tick parity with fetchFix: false)
{
  const mk = (useProd) => {
    const w = createWorld({ seed: 640001, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = useProd ? shoal('shoal', { homeSafe: false, allowRip: false, fetchFix: false, wearGun: true, shoalWantsHeroHull: true })
      : shoalR8('shoal', { homeSafe: false, allowRip: false, fetchFix: false, wearGun: true, shoalWantsHeroHull: true });
    return { w, b, p: late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 })), wearCd: -9 };
  };
  const a = mk(true), c = mk(false);
  let err = 0;
  for (let k = 0; k < 2000 && a.w.hero.alive && foes(a.w).length; k++) {
    for (const u of [a, c]) {
      u.p.act(u.w, u.w.hero);
      const F = foes(u.w), st = u.b.stats();
      if (!(u.w.hero.welds?.length) && !u.w.tethers.some(r => r.a === u.w.hero && r.isTrawl) && (u.w.t - u.wearCd) > 2.5) {
        const loose = st.hulls.filter(x => x.alive && x.armed && dist(u.w.hero, x) < 32 && clearLine(u.w, u.w.hero, x)).sort((x, y) => dist(u.w.hero, x) - dist(u.w.hero, y))[0];
        if (loose) { u.wearCd = u.w.t; u.b.wear({ x: loose.x, y: loose.y, pad: 4.5 }); }
      }
      u.b.act(u.w, F); step(u.w);
    }
    err = Math.max(err, maxStateDiff(a.w, c.w));
  }
  console.log(`Check 5 (production shoal.mjs KeyQ wear vs scored shoal_r8_dev): maxErr=${err.toFixed(6)} wears=${a.b.stats().heroWeldsDone} sRips=${a.b.stats().shoalHeroRips}`);
  if (err > 1e-9 || a.b.stats().heroWeldsDone < 1) process.exit(1);
}
console.log('ALL PARITY CHECKS PASSED');
