// Dev probe Q3 (dev seeds 644001..644016, NEVER scored):
// 1. Undisturbed yard: how fast do 4 Shoal (3 minions + 1 rival) sort 3 loose wrecks into the pile with hero absent/far?
// 2. Undo / retrieval distance sweep: place 1 loose wreck at D = 25, 45, 60, 80, 100, 120, 150, 200 u from the pile
//    (and 2 already sorted in pile), with hero absent (dead/gone or 300 u away).
//    Do Shoal go get it? How many arrive home by 45 s, 90 s, 180 s? What stops them?
import { createWorld, step, foes, dist, rocksNear } from '../../petri/core.mjs';
import shoal from '../brains/shoal.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 644001 + i);

function clearRocks(w, p, pad) {
  for (const k of rocksNear(w, p, pad + 3)) {
    const dx = p.x - k.x, dy = p.y - k.y, L = Math.hypot(dx, dy) || 1;
    if (L < k.r + pad) { p.x = k.x + (dx / L) * (k.r + pad + 1); p.y = k.y + (dy / L) * (k.r + pad + 1); }
  }
}

console.log('=== DEV Q3 Part 1: Undisturbed Shoal yard sorting 3 default loose wrecks (hero absent, 644001..644016) ===');
let s30 = 0, s60 = 0, s90 = 0, all3T = [], aliveEnd = 0;
for (const seed of SEEDS) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const b = shoal('shoal', { derelicts: 3, allowBank: false });
  w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999; // hero elsewhere in sector
  let t30 = 0, t60 = 0, tAll = null;
  while (w.t < 90) {
    b.act(w, foes(w));
    step(w);
    const sn = b.stats().sortedDerelicts;
    if (w.t >= 30 && t30 === 0) t30 = sn;
    if (w.t >= 60 && t60 === 0) t60 = sn;
    if (sn >= 3 && tAll === null) tAll = w.t;
  }
  s30 += t30; s60 += t60; s90 += b.stats().sortedDerelicts;
  if (tAll !== null) all3T.push(tAll);
  aliveEnd += foes(w).length;
}
console.log(`Sorted mean: at 30s=${(s30/16).toFixed(2)}/3, at 60s=${(s60/16).toFixed(2)}/3, at 90s=${(s90/16).toFixed(2)}/3 | all-3 reached=${all3T.length}/16 (medT=${all3T.length ? all3T.sort((a,b)=>a-b)[Math.floor(all3T.length/2)].toFixed(1) : '-'}s) | Shoal alive at 90s=${(aliveEnd/16).toFixed(2)}/4`);

console.log('\n=== DEV Q3 Part 2: Retrieval sweep — 1 dumped wreck at distance D from pile (2 already sorted, hero absent) ===');
for (const D of [25, 45, 60, 80, 100, 120, 150, 200]) {
  let g45 = 0, g90 = 0, g180 = 0, latched = 0, endDistSum = 0, minShipDistSum = 0, times = [];
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    let dumped = null, pileRef = null;
    const b = shoal('shoal', {
      derelicts: 3, allowBank: false,
      onInit(ww, team, hulls) {
        // Note: pile is inside shoal.mjs; we can place hulls on tick 1 after init via stats().pile
      },
    });
    w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999;
    b.act(w, foes(w));
    const st0 = b.stats();
    pileRef = st0.pile;
    const ang = Math.atan2(-pileRef.y, -pileRef.x) + ((seed % 7) - 3) * 0.25; // generally toward sector center / away from edge
    // Mark first 2 as sorted inside pile, place 3rd at distance D from pile
    for (let i = 0; i < 2; i++) {
      const h0 = st0.hulls[i];
      h0.x = pileRef.x + (i ? 3 : -3); h0.y = pileRef.y; h0.vx = 0; h0.vy = 0; h0.sorted = true;
    }
    dumped = st0.hulls[2];
    const pt = { x: pileRef.x + Math.cos(ang) * D, y: pileRef.y + Math.sin(ang) * D };
    clearRocks(w, pt, 3.0);
    dumped.x = pt.x; dumped.y = pt.y; dumped.vx = 0; dumped.vy = 0; dumped.sorted = false;
    w.tethers = [];
    // Place crew near pile so test is cleanly "player dumped it and left"
    for (let i = 0; i < foes(w).length; i++) {
      const s = foes(w)[i], a = i * 1.57;
      s.x = pileRef.x + Math.cos(a) * 8; s.y = pileRef.y + Math.sin(a) * 8; s.vx = 0; s.vy = 0;
      clearRocks(w, s, 2.5);
    }

    let gotT = null, everLatched = false, minD = Infinity;
    while (w.t < 180) {
      b.act(w, foes(w));
      step(w);
      if (w.tethers.some(r => r.b === dumped && r.a.side === 1)) everLatched = true;
      for (const s of foes(w)) minD = Math.min(minD, dist(s, dumped));
      if (dumped.sorted && gotT === null) { gotT = w.t; break; }
    }
    if (gotT !== null) {
      times.push(gotT);
      if (gotT <= 45) g45++;
      if (gotT <= 90) g90++;
      if (gotT <= 180) g180++;
    }
    if (everLatched) latched++;
    endDistSum += dist(dumped, pileRef);
    minShipDistSum += minD;
  }
  times.sort((a, b) => a - b);
  const medT = times.length ? times[Math.floor(times.length / 2)].toFixed(1) : '-';
  console.log(`D=${String(D).padStart(3)} u | home <=45s: ${String(g45).padStart(2)}/16 | <=90s: ${String(g90).padStart(2)}/16 | <=180s: ${String(g180).padStart(2)}/16 | latched=${String(latched).padStart(2)}/16 | medT=${String(medT).padStart(5)}s | minShipD=${(minShipDistSum/16).toFixed(1)}u | endD=${(endDistSum/16).toFixed(1)}u`);
}
