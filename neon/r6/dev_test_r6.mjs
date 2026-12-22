// Dev-only check on seeds 620001..620024 (NEVER reported as final scores!)
// Tests: (1) kite49 stalemate fix + flank_behind + rush, (2) Wonder 5s clock-leaver & 30u nose error,
// (3) quick deletion probes (noTheft, noScreen, noIdlePile, noDropTimer, noDualPlan), (4) 180s endless boss check.
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, wrap, dash } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';
import { getR5Player, flyTo } from '../r5_harness.mjs';
import { trawlHook, trawlThrow, applyTrawlDrag } from './trawl_util.mjs';

const SEEDS24 = Array.from({ length: 24 }, (_, i) => 620001 + i);
const SEEDS12 = Array.from({ length: 12 }, (_, i) => 620001 + i);

function run1v4(seeds, opts, pilotName, dur = 90) {
  let clr = 0, bank = 0, unf = 0, died = 0, farTicks = 0, totTicks = 0, dmgSum = 0, hitCnt = 0, tSum = 0, sortSum = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', opts);
    const p = getR5Player(pilotName, b);
    while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      const F = foes(w);
      if (F.length && w.tick % 10 === 0) {
        totTicks++;
        if (Math.min(...F.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
    }
    const st = b.stats();
    tSum += w.t; dmgSum += w.hero.taken; sortSum += st.sortedDerelicts;
    if (w.hero.taken > 0) hitCnt++;
    if (!w.hero.alive) died++;
    else if (foes(w).length) unf++;
    else if (st.bankedShips > 0) bank++;
    else clr++;
  }
  const n = seeds.length;
  return {
    clr: +(100 * clr / n).toFixed(1),
    bank: +(100 * bank / n).toFixed(1),
    unf: +(100 * unf / n).toFixed(1),
    died: +(100 * died / n).toFixed(1),
    hit: +(100 * hitCnt / n).toFixed(1),
    dmg: +(dmgSum / n).toFixed(1),
    far: +(100 * farTicks / (totTicks || 1)).toFixed(1),
    t: +(tSum / n).toFixed(1),
    sort: +(sortSum / n).toFixed(2),
  };
}

// Wonder's exact 10s peace + 65u slow approach + 5s clock turnback & 30u nose angle test
function runApproach(seeds, opts) {
  let clockHit = 0, clockShot = 0, slowHit = 0, passHit = 0, parkHit = 0;
  const noseErrs = [], decoyErrs = [], slowShotTs = [];
  for (let i = 0; i < seeds.length; i++) {
    const seed = seeds[i];
    for (const mode of ['clock', 'slow', 'passby', 'park']) {
      const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
      const b = shoalR6('shoal', opts), h = w.hero;
      h.hull = 1e6; h.x = 400; h.y = 400;
      w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
      while (w.t < 10) {
        for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
        h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
        b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
      }
      for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
      const C = b.stats().pile, ang = (i * 2.39996) % (2 * Math.PI);
      const dir = { x: Math.cos(ang), y: Math.sin(ang) };
      const start = mode === 'passby' ? { x: C.x - dir.x * 70 - dir.y * 45, y: C.y - dir.y * 70 + dir.x * 45 }
        : mode === 'park' ? { x: C.x + dir.x * 35, y: C.y + dir.y * 35 }
          : { x: C.x + dir.x * 65, y: C.y + dir.y * 65 };
      h.x = start.x; h.y = start.y; h.vx = 0; h.vy = 0; h.taken = 0;
      for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
      const plan = makePlanner({ samples: 36 });
      let out = { thrust: 0, strafe: 0 }, shot = false, sampled30 = false, tShot = null;
      while (w.t < 50 && foes(w).length) {
        const leaving = mode === 'clock' && w.t >= 15;
        let want = { x: 0, y: 0 }, station = null;
        if (mode === 'passby') want = { x: dir.x * 15, y: dir.y * 15 };
        else if (mode === 'park') station = start;
        else if (leaving) want = { x: dir.x * 20, y: dir.y * 20 };
        else { const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1; want = m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 }; }
        if (w.tick % 5 === 0) {
          const rocks = rocksNear(w, h, 40);
          out = station
            ? plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocks, []), () => headingOf(C.x - h.x, C.y - h.y))
            : plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocks, []), () => headingOf(want.x || dir.x, want.y || dir.y));
        }
        h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
        b.act(w, foes(w));
        if (!shot && foes(w).some(s => s.cmd.fire)) { shot = true; tShot = w.t - 10; }
        step(w);
        if (mode === 'slow' && !sampled30 && (shot || dist(h, C) < 30)) {
          sampled30 = true;
          const F = foes(w);
          const decoyAng = ang + 2 * Math.PI / 3;
          const decoy = { x: C.x + Math.cos(decoyAng) * 30, y: C.y + Math.sin(decoyAng) * 30 };
          let eSum = 0, dSum = 0;
          for (const s of F) {
            eSum += Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI;
            dSum += Math.abs(wrap(headingOf(decoy.x - s.x, decoy.y - s.y) - s.yaw)) * 180 / Math.PI;
          }
          if (F.length) { noseErrs.push(eSum / F.length); decoyErrs.push(dSum / F.length); }
        }
      }
      if (mode === 'clock') { if (h.taken > 0) clockHit++; if (shot) clockShot++; }
      if (mode === 'slow') { if (h.taken > 0) slowHit++; if (tShot !== null) slowShotTs.push(tShot); }
      if (mode === 'passby' && h.taken > 0) passHit++;
      if (mode === 'park' && h.taken > 0) parkHit++;
    }
  }
  const med = a => { const s = a.slice().sort((x, y) => x - y); return s.length ? +s[s.length >> 1].toFixed(1) : null; };
  return {
    n: seeds.length, clockHit, clockShot, passHit, parkHit, slowHit,
    medSlowShotT: med(slowShotTs),
    medNose30Deg: med(noseErrs),
    medDecoy30Deg: med(decoyErrs),
  };
}

// Endless 180s boss preservation check
function runEndless(seeds, opts, pilotName) {
  let boss90 = 0, boss180 = 0, alive180 = 0, bankSum = 0, farTicks = 0, totTicks = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal', { keep: 2, gap: 2, size: 2, ring: 55, rivalEach: 3 });
    const b = shoalR6('shoal', opts);
    const p = getR5Player(pilotName, b);
    let b90 = false, b180 = false;
    while (w.t < 180 && w.hero.alive) {
      more();
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      const F = foes(w);
      if (F.some(s => (s.welds?.length ?? 0) >= 3)) { if (w.t <= 90) b90 = true; b180 = true; }
      if (F.length && w.tick % 10 === 0) { totTicks++; if (Math.min(...F.map(s => dist(s, w.hero))) > 60) farTicks++; }
    }
    if (b90) boss90++;
    if (b180) boss180++;
    if (w.hero.alive) alive180++;
    bankSum += b.stats().bankedHulls / (w.t / 60);
  }
  const n = seeds.length;
  return { boss90: +(100 * boss90 / n).toFixed(1), boss180: +(100 * boss180 / n).toFixed(1), alive180: +(100 * alive180 / n).toFixed(1), bankPerMin: +(bankSum / n).toFixed(2), far: +(100 * farTicks / (totTicks || 1)).toFixed(1) };
}

console.log('--- DEV 1: 1v4 Combat & Stalemate (n=24, 620001..620024) ---');
console.log('shoal_r6 kite49      :', run1v4(SEEDS24, {}, 'kite49', 90));
console.log('shoal_r6 flank_behind:', run1v4(SEEDS24, {}, 'flank_behind', 90));
console.log('shoal_r6 rush        :', run1v4(SEEDS12, {}, 'rush', 90));
console.log('shoal_r6 quiet_pass  :', run1v4(SEEDS12, {}, 'quiet_pass', 35));
console.log('shoal_r6 shove_help  :', run1v4(SEEDS12, {}, 'shove_help', 35));
console.log('shoal_r6 quiet_intrud:', run1v4(SEEDS12, {}, 'quiet_intrude', 35));
console.log('shoal_r6 steal_wreck :', run1v4(SEEDS12, {}, 'steal_wreck', 35));
console.log('shoal_r6 drop_and_run:', run1v4(SEEDS12, {}, 'drop_loot_and_run', 35));

console.log('\n--- DEV 2: Approach / 5s Clock-Leaver / 30u Nose (n=24) ---');
console.log('shoal_r6 approach    :', runApproach(SEEDS24, {}));

console.log('\n--- DEV 3: Endless 180s Boss Preservation (n=12) ---');
console.log('shoal_r6 endless kite49:', runEndless(SEEDS12, {}, 'kite49'));
console.log('shoal_r6 endless kite38:', runEndless(SEEDS12, {}, 'kite38'));

console.log('\n--- DEV 4: Quick Deletion Probes (n=12, 620001..620012) ---');
for (const [label, opts] of [
  ['noTheft', { noTheft: true }],
  ['noScreen', { noScreen: true }],
  ['noIdlePile', { noIdlePile: true }],
  ['noDropTimer', { noDropTimer: true }],
  ['noDualPlan', { noDualPlan: true }],
]) {
  const k49 = run1v4(SEEDS12, opts, 'kite49', 90);
  const stl = run1v4(SEEDS12, opts, 'steal_wreck', 35);
  const drp = run1v4(SEEDS12, opts, 'drop_loot_and_run', 35);
  console.log(label.padEnd(12), 'kite49:', JSON.stringify(k49), '| steal:', `hit=${stl.hit}% dmg=${stl.dmg} alive=${100 - stl.died}%`, '| drop:', `hit=${drp.hit}% dmg=${drp.dmg} alive=${100 - drp.died}%`);
}
