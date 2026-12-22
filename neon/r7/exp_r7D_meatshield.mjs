// Round 7 Held-Out Block R7-D (fresh seeds 634001..634048, n=48, friends=game, bump=game, heals=all, wrecks=soft):
// Bonus probe (zero brain edits): "If they can wear hulls, why can't you?"
// Tests hanging a hooked dead ship on your Trawl rope BETWEEN you and an angry Shoal pack vs:
//   - bare       : exact same back-off flight path, no hooked hull
//   - behind     : hooked hull held BEHIND the player (same drag/mass/tether, NOT interposed)
//   - meatshield : hooked hull held IN FRONT of the player between player and Shoal pack!
import fs from 'node:fs';
import { createWorld, step, foes, dist, headingOf, aimYaw, rocksNear, makePlanner, safety } from '../../petri/core.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { trawlHook, applyTrawlDrag } from '../r6/trawl_util.mjs';
import { newcombe, pct, mean } from '../r6/stats.mjs';

function runMeatShield(seeds, mode) {
  let alive = 0, totDmg = 0, totGunDmg = 0, totShots = 0, totBlocks = 0, totHitsOnHero = 0;
  const dmgs = [];
  for (const seed of seeds) {
    const w = createWorld({
      seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
      team: { faction: 'shoal', minions: 3, rivals: 1 },
    });
    const b = shoalR6('shoal', { derelicts: 1, allowBank: false });
    const h = w.hero;
    b.act(w, foes(w));
    const F0 = foes(w);
    const mx = F0.reduce((a, s) => a + s.x, 0) / F0.length, my = F0.reduce((a, s) => a + s.y, 0) / F0.length;
    const dx = mx - h.x, dy = my - h.y, L = Math.hypot(dx, dy) || 1;
    const ux = dx / L, uy = dy / L; // toward Shoal pack
    // Place all 4 Shoal close enough (26 u) and provoke them cleanly by one shot or close start
    const c = b.stats().hulls[0];
    if (c) {
      if (mode === 'meatshield') { c.x = h.x + ux * 7.5; c.y = h.y + uy * 7.5; }
      else if (mode === 'behind') { c.x = h.x - ux * 7.5; c.y = h.y - uy * 7.5; }
      else { c.x = h.x + 200; c.y = h.y + 200; }
      c.vx = 0; c.vy = 0; c.sorted = false;
      if (mode !== 'bare') trawlHook(w, h, c);
    }
    // Start Shoal angry (simulate player already fired a shot at tick 0)
    const plan = makePlanner({ samples: 24 });
    let out = { thrust: 0, strafe: 0 }, e0 = 0, gunDmg = 0, heroHits = 0;
    const blocks0 = b.stats().corpseBlocks;
    let rehookCd = 0;

    while (w.t < 20 && h.alive) {
      const F = foes(w);
      const cx = F.length ? F.reduce((a, s) => a + s.x, 0) / F.length : mx;
      const cy = F.length ? F.reduce((a, s) => a + s.y, 0) / F.length : my;
      const fx = cx - h.x, fy = cy - h.y, fL = Math.hypot(fx, fy) || 1;
      const tx = fx / fL, ty = fy / fL; // unit vector toward Shoal pack
      // Player backs away steadily at ~10 u/s while keeping nose toward pack (so meatshield drags directly in front!)
      let gx = h.x - tx * 20, gy = h.y - ty * 20;
      if (mode === 'meatshield' && c?.alive) {
        // Steer slightly laterally to align player behind the towed hull relative to pack centroid
        const rx = -ty, ry = tx;
        const offLat = (c.x - h.x) * rx + (c.y - h.y) * ry;
        gx += rx * offLat * 2.5; gy += ry * offLat * 2.5;
      }
      if (w.tick % 5 === 0) {
        const R = rocksNear(w, h, 35);
        out = plan.solve(w, h, (q, k) => {
          const wantVx = (gx - q.x) * 0.5, wantVy = (gy - q.y) * 0.5;
          const sp = Math.hypot(wantVx, wantVy) || 1, sc = Math.min(1, 11 / sp);
          return ((q.vx - wantVx * sc) ** 2 + (q.vy - wantVy * sc) ** 2) / 50 + safety(q, k, h, R, []);
        }, () => headingOf(tx, ty));
      }
      // Fire 1 single provocation pulse at t < 0.25 s so Shoal attack on all 3 arms identically, then hold fire
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(tx, ty)), fire: w.t < 0.25 };
      if (mode !== 'bare' && c?.alive && !w.tethers.some(r => r.a === h && r.isTrawl) && rehookCd <= 0 && dist(h, c) < 28) {
        trawlHook(w, h, c); rehookCd = 0.6;
      }
      rehookCd = Math.max(0, rehookCd - 0.02);

      b.act(w, F);
      applyTrawlDrag(w);
      step(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.id === 0 && e.by > 0) { gunDmg += e.dmg; heroHits++; }
      }
    }
    const st = b.stats();
    if (h.alive) alive++;
    totDmg += h.taken; totGunDmg += gunDmg; totShots += st.shotsFiredAtHero;
    totBlocks += (st.corpseBlocks - blocks0); totHitsOnHero += heroHits;
    dmgs.push(gunDmg);
  }
  const n = seeds.length;
  return {
    n, alive, alivePct: pct(alive, n), dmg: +(totDmg / n).toFixed(1), gunDmg: +(totGunDmg / n).toFixed(1),
    shotsAtHero: +(totShots / n).toFixed(1), corpseBlocks: +(totBlocks / n).toFixed(1),
    heroHits: +(totHitsOnHero / n).toFixed(1), dmgs,
  };
}

const SEEDS = Array.from({ length: 48 }, (_, i) => 634001 + i);
console.log('=== Held-Out Block R7-D: Player Meat-Shield Probe (634001..634048, n=48, zero brain edits) ===');
const out = {};
for (const m of ['bare', 'behind', 'meatshield']) {
  const r = runMeatShield(SEEDS, m);
  out[m] = { ...r, dmgs: undefined };
  console.log(`${m.padEnd(11)} alive=${String(r.alivePct).padStart(5)}% (${r.alive}/48) totDmg=${r.dmg} gunDmg=${r.gunDmg} shotsAtHero=${r.shotsAtHero} corpseBlocks=${r.corpseBlocks} heroHits=${r.heroHits}`);
}
console.log('meatshield vs bare   alive CI:', newcombe(out.meatshield.alive, 48, out.bare.alive, 48));
console.log('meatshield vs behind alive CI:', newcombe(out.meatshield.alive, 48, out.behind.alive, 48));
fs.writeFileSync(new URL('./blockR7D_meatshield.json', import.meta.url), JSON.stringify({ seeds: '634001..634048', results: out }, null, 2));
console.log('Saved blockR7D_meatshield.json');
