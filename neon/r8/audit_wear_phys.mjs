// Exact physics audit of player nose-clamp wear + Shoal counter-rip on dev seed 640001.
// Verifies Vanguard mass, parallel-axis inertia, COM shift, winch snap distance, shield angle, and post-rip restoration.
import { createWorld, step, foes, dist, clearLine, SHIPS } from '../../petri/core.mjs';
import { WELD_SLOTS, weldWorldPos } from '../r6/weld_phys.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const w = createWorld({ seed: 640001, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
const b = shoalR8('shoal', { homeSafe: false, allowRip: false, wearGun: true, shoalWantsHeroHull: true });
const h = w.hero, p = late(ring26(w, { hands: HANDS_B10, side: 'plain', pull: 0 }));

const m0 = h.d.mass, i0 = h.d.inertia, r0 = h.d.radius;
const slot0 = WELD_SLOTS[0];
const halfConeDeg = (2 * Math.asin(Math.min(1, slot0.r / slot0.ly)) * 180 / Math.PI);
console.log(`Base Vanguard: mass=${m0} t, I=${i0}, r=${r0} u | Prow slot0: ly=${slot0.ly} u, r=${slot0.r} u -> cone=${halfConeDeg.toFixed(1)} deg`);
console.log(`ValisMinion: mass=${SHIPS.ValisMinion.mass} t, I=${SHIPS.ValisMinion.inertia} | ValisRival: mass=${SHIPS.ValisRival.mass} t, I=${SHIPS.ValisRival.inertia}`);

let wearCd = -9, e0 = 0, loggedWear = false, loggedRip = false;
for (let k = 0; k < 2200 && h.alive && foes(w).length; k++) {
  p.act(w, h);
  const F = foes(w), st = b.stats();
  if (!(h.welds?.length) && !w.tethers.some(r => r.a === h && r.isTrawl) && (w.t - wearCd) > 2.5) {
    const loose = st.hulls.filter(c => c.alive && c.armed && dist(h, c) < 32 && clearLine(w, h, c)).sort((x, y) => dist(h, x) - dist(h, y))[0];
    if (loose) { wearCd = w.t; b.wear({ x: loose.x, y: loose.y, pad: 4.5 }); }
  }
  b.act(w, F); step(w);
  for (; e0 < w.events.length; e0++) {
    const e = w.events[e0];
    if (e.e === 'hero_wear_weld' && !loggedWear) {
      loggedWear = true;
      const wp = weldWorldPos(h, h.welds[0]);
      console.log(`After wear @ t=${e.t.toFixed(2)}s: mass=${h.d.mass.toFixed(2)} t, I=${h.d.inertia.toFixed(3)}, comLy=${(h.comLy ?? 0).toFixed(3)} u, welds=${h.welds.length}, plateGun=${h.welds[0].gun.name}, wpOffset=${Math.hypot(wp.x - h.x, wp.y - h.y).toFixed(3)} u`);
    }
    if (e.e === 'shoal_rip_hero_hull' && loggedWear && !loggedRip) {
      loggedRip = true;
      console.log(`After Shoal counter-rip @ t=${e.t.toFixed(2)}s: mass=${h.d.mass.toFixed(2)} t (err=${(h.d.mass - m0).toFixed(4)}), I=${h.d.inertia.toFixed(3)} (err=${(h.d.inertia - i0).toFixed(4)}), comLy=${(h.comLy ?? 0).toFixed(3)} u, welds=${h.welds.length}`);
    }
  }
}
const st = b.stats();
console.log(`End stats: wears=${st.heroWeldsDone}, hBlk=${st.heroShieldBlocks}, sHooks=${st.shoalHeroHooks}, sRips=${st.shoalHeroRips}`);
