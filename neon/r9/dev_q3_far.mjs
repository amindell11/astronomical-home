// Dev probe Q3b (dev seeds 644001..644016, NEVER scored):
// 1. Check unmodified shoal.mjs at extreme distances D = 250, 400, 600 u (is literally NOWHERE far enough?).
// 2. Check rock-pocket / behind-rock dump at D = 60 u (can rocks trap/deter unmodified shoal?).
// 3. Check pure-H(q) pile-guard (removing the !activeHulls.length switch on eIdle) vs real game SIGHT = 70 u.
import { createWorld, step, foes, dist, rocksNear } from '../../petri/core.mjs';
import shoal from '../brains/shoal.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 644001 + i);

function clearRocks(w, p, pad) {
  for (const k of rocksNear(w, p, pad + 3)) {
    const dx = p.x - k.x, dy = p.y - k.y, L = Math.hypot(dx, dy) || 1;
    if (L < k.r + pad) { p.x = k.x + (dx / L) * (k.r + pad + 1); p.y = k.y + (dy / L) * (k.r + pad + 1); }
  }
}

console.log('=== DEV Q3b: Unmodified shoal.mjs extreme distances (644001..644016, n=16, 180 s) ===');
for (const D of [250, 400, 600]) {
  let g90 = 0, g180 = 0, latched = 0, endDistSum = 0, times = [];
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoal('shoal', { derelicts: 3, allowBank: false });
    w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999;
    b.act(w, foes(w));
    const st0 = b.stats(), pile = st0.pile;
    for (let i = 0; i < 2; i++) { st0.hulls[i].x = pile.x + (i ? 3 : -3); st0.hulls[i].y = pile.y; st0.hulls[i].vx = 0; st0.hulls[i].vy = 0; st0.hulls[i].sorted = true; }
    const dumped = st0.hulls[2];
    const ang = Math.atan2(-pile.y, -pile.x) + ((seed % 7) - 3) * 0.25;
    const pt = { x: pile.x + Math.cos(ang) * D, y: pile.y + Math.sin(ang) * D };
    clearRocks(w, pt, 3.0);
    dumped.x = pt.x; dumped.y = pt.y; dumped.vx = 0; dumped.vy = 0; dumped.sorted = false;
    w.tethers = [];
    for (let i = 0; i < foes(w).length; i++) {
      const s = foes(w)[i], a = i * 1.57;
      s.x = pile.x + Math.cos(a) * 8; s.y = pile.y + Math.sin(a) * 8; s.vx = 0; s.vy = 0;
      clearRocks(w, s, 2.5);
    }
    let gotT = null, everL = false;
    while (w.t < 180) {
      b.act(w, foes(w)); step(w);
      if (w.tethers.some(r => r.b === dumped && r.a.side === 1)) everL = true;
      if (dumped.sorted && gotT === null) { gotT = w.t; break; }
    }
    if (gotT !== null) { times.push(gotT); if (gotT <= 90) g90++; g180++; }
    if (everL) latched++;
    endDistSum += dist(dumped, pile);
  }
  times.sort((a, b) => a - b);
  console.log(`D=${String(D).padStart(3)} u | <=90s: ${String(g90).padStart(2)}/16 | <=180s: ${String(g180).padStart(2)}/16 | latched=${String(latched).padStart(2)}/16 | medT=${times.length ? times[Math.floor(times.length/2)].toFixed(1) : '-'}s | endD=${(endDistSum/16).toFixed(1)}u`);
}
