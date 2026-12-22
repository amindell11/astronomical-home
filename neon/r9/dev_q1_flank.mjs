// Dev probe Q1b (dev seeds 644001..644016, NEVER scored):
// Same solo boss (0, 1, 2, 3 plates, armed vs shield-only), but guns-only player who DOES circle behind welds (side: null in hands.mjs).
import { createWorld, step, foes, dist, SHIPS } from '../../petri/core.mjs';
import { attachPhysicalWeld } from '../r6/weld_phys.mjs';
import shoal from '../brains/shoal.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 644001 + i);
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runFlank(nPlates, handName, enableGun) {
  const hand = HANDS[handName];
  let won = 0, alive = 0, unf = 0, totT = 0, totDmg = 0, totHits = 0, totKills = 0, farN = 0, totN = 0;
  for (const seed of SEEDS) {
    const w = createWorld({
      seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft',
      team: { faction: 'shoal', minions: 0, rivals: 1 },
    });
    const b = shoal('shoal', {
      derelicts: 0, allowBank: false, allowRip: false, fetchFix: true,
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
    const h = w.hero, p = brush(late(ring26(w, { hands: hand, side: null })), 5);
    let e0 = 0;
    while (w.t < 90 && h.alive && foes(w).length) {
      p.act(w, h); b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id !== 0) totHits++;
        if (e.e === 'kill' && e.by === 0) totKills++;
      }
    }
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) won++; else if (h.alive) unf++;
    totT += w.t; totDmg += Math.max(0, h.d.hull - (h.alive ? h.hull : 0));
  }
  const n = SEEDS.length, mins = totT / 60;
  return { won: +(100 * won / n).toFixed(1), alive: +(100 * alive / n).toFixed(1), unf: +(100 * unf / n).toFixed(1), t: +(totT / n).toFixed(1), hullLost: +(totDmg / n).toFixed(1), hm: +(totHits / Math.max(1e-6, mins)).toFixed(2), km: +(totKills / Math.max(1e-6, mins)).toFixed(2), far: +(100 * farN / Math.max(1, totN)).toFixed(1) };
}

console.log('=== DEV Q1b: Solo Boss vs flank_behind (guns-only, circling behind welds, 644001..644016, n=16) ===');
for (const [label, eg] of [['ARMED PLATES', true], ['SHIELD-ONLY PLATES', false]]) {
  console.log('\n--- ' + label + ' ---');
  for (const hand of ['typical', 'best10']) {
    for (const np of [0, 1, 2, 3]) {
      const r = runFlank(np, hand, eg);
      console.log(`${(hand + '_flank').padEnd(13)} ${np}p | won=${String(r.won).padStart(5)}% alive=${String(r.alive).padStart(5)}% unf=${String(r.unf).padStart(4)}% | t=${String(r.t).padStart(4)}s hullLost=${String(r.hullLost).padStart(5)} | h/m=${String(r.hm).padStart(5)} k/m=${String(r.km).padStart(4)} | >60u=${r.far}%`);
    }
  }
}
