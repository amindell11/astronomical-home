// Verify fetchFix: true vs false has zero regression on clock5s and quiet_pass across Block R8-A2 (641101..641148, n=48).
import { createWorld, step, foes, headingOf, aimYaw, clamp } from '../../petri/core.mjs';
import shoal from '../brains/shoal.mjs';
import { getR5Player } from '../r5_harness.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 641101 + i);

function makeClock5(b) {
  return {
    act(w, h) {
      const P = b.stats().pile ?? { x: 40, y: 0 };
      const ang = Math.atan2(P.y, P.x);
      const tx = w.t < 5 ? P.x : P.x - Math.cos(ang) * 70;
      const ty = w.t < 5 ? P.y : P.y - Math.sin(ang) * 70;
      const dx = tx - h.x, dy = ty - h.y, L = Math.hypot(dx, dy) || 1;
      const sp = w.t < 5 ? 7.5 : 17;
      h.cmd.yaw = aimYaw(h, headingOf(dx, dy));
      h.cmd.thrust = clamp(((dx / L) * sp - h.vx) * (-Math.sin(h.yaw)) + ((dy / L) * sp - h.vy) * Math.cos(h.yaw), -1, 1);
      h.cmd.strafe = 0; h.cmd.fire = false;
    },
  };
}

function runGuard(kind, fetchFix) {
  let hit = 0, shot = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoal('shoal', { homeSafe: false, fetchFix });
    const p = kind === 'clock5s' ? makeClock5(b) : getR5Player('quiet_pass', b);
    const dur = kind === 'clock5s' ? 20 : 25;
    while (w.t < dur && w.hero.alive) { p.act(w, w.hero); b.act(w, foes(w)); step(w); }
    if (w.hero.taken > 0) hit++;
    if (b.stats().shotsFiredAtHero > 0) shot++;
  }
  return { hit, shot };
}

for (const kind of ['clock5s', 'quiet_pass']) {
  const r0 = runGuard(kind, false);
  const r1 = runGuard(kind, true);
  console.log(`${kind.padEnd(10)} | base hit=${r0.hit}/48 shot=${r0.shot}/48 | fetchFix hit=${r1.hit}/48 shot=${r1.shot}/48`);
}
