// Fast dev check on 620001..620016: clock_5s + 30u nose + kite49 stalemate + flank + rush + endless 180s
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, wrap } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';
import { getR5Player } from '../r5_harness.mjs';

const SEEDS16 = Array.from({ length: 16 }, (_, i) => 620001 + i);
const SEEDS8 = Array.from({ length: 8 }, (_, i) => 620001 + i);

function run1v4(seeds, pil, dur = 90) {
  let clr = 0, bank = 0, unf = 0, died = 0, hit = 0, dmg = 0, far = 0, tot = 0, sort = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {}), p = getR5Player(pil, b);
    while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      const F = foes(w);
      if (F.length && w.tick % 10 === 0) { tot++; if (Math.min(...F.map(s => dist(s, w.hero))) > 60) far++; }
    }
    const st = b.stats(); dmg += w.hero.taken; sort += st.sortedDerelicts;
    if (w.hero.taken > 0) hit++;
    if (!w.hero.alive) died++; else if (foes(w).length) unf++; else if (st.bankedShips > 0) bank++; else clr++;
  }
  const n = seeds.length;
  return { clr: +(100 * clr / n).toFixed(1), bank: +(100 * bank / n).toFixed(1), unf: +(100 * unf / n).toFixed(1), died: +(100 * died / n).toFixed(1), hit: +(100 * hit / n).toFixed(1), dmg: +(dmg / n).toFixed(1), far: +(100 * far / (tot || 1)).toFixed(1), sort: +(sort / n).toFixed(2) };
}

function runClockAndNose(seeds) {
  let clockHit = 0, clockShot = 0, slowHit = 0; const nose30 = [], decoy30 = [];
  for (let i = 0; i < seeds.length; i++) {
    for (const mode of ['clock', 'slow']) {
      const w = createWorld({ seed: seeds[i], density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
      const b = shoalR6('shoal', {}), h = w.hero;
      h.hull = 1e6; h.x = 400; h.y = 400; w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
      while (w.t < 10) {
        for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
        h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
      }
      for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
      const C = b.stats().pile, ang = (i * 2.39996) % (2 * Math.PI), dir = { x: Math.cos(ang), y: Math.sin(ang) };
      h.x = C.x + dir.x * 65; h.y = C.y + dir.y * 65; h.vx = 0; h.vy = 0; h.taken = 0;
      for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
      const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 }, shot = false, sampled = false;
      while (w.t < 50 && foes(w).length) {
        const leave = mode === 'clock' && w.t >= 15;
        const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
        const want = leave ? { x: dir.x * 20, y: dir.y * 20 } : m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
        if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(want.x || dir.x, want.y || dir.y));
        h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(dx, dy)), fire: false };
        b.act(w, foes(w)); if (!shot && foes(w).some(s => s.cmd.fire)) shot = true; step(w);
        if (mode === 'slow' && !sampled && (shot || dist(h, C) < 30)) {
          sampled = true; const F = foes(w), dAng = ang + 2 * Math.PI / 3, dec = { x: C.x + Math.cos(dAng) * 30, y: C.y + Math.sin(dAng) * 30 };
          if (F.length) {
            nose30.push(F.reduce((a, s) => a + Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI, 0) / F.length);
            decoy30.push(F.reduce((a, s) => a + Math.abs(wrap(headingOf(dec.x - s.x, dec.y - s.y) - s.yaw)) * 180 / Math.PI, 0) / F.length);
          }
        }
      }
      if (mode === 'clock') { if (h.taken > 0) clockHit++; if (shot) clockShot++; }
      if (mode === 'slow' && h.taken > 0) slowHit++;
    }
  }
  const med = a => { const s = a.slice().sort((x, y) => x - y); return s.length ? +s[s.length >> 1].toFixed(1) : null; };
  return { n: seeds.length, clockHit, clockShot, slowHit, medNose30Deg: med(nose30), medDecoy30Deg: med(decoy30) };
}

function runEndless(seeds, pil) {
  let b90 = 0, b180 = 0, bankSum = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal', { keep: 2, gap: 2, size: 2, ring: 55, rivalEach: 3 });
    const b = shoalR6('shoal', {}), p = getR5Player(pil, b);
    let f90 = false, f180 = false;
    while (w.t < 180 && w.hero.alive) {
      more(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (foes(w).some(s => (s.welds?.length ?? 0) >= 3)) { if (w.t <= 90) f90 = true; f180 = true; }
    }
    if (f90) b90++; if (f180) b180++;
    bankSum += b.stats().bankedHulls / Math.max(0.1, w.t / 60);
  }
  return { n: seeds.length, boss90: +(100 * b90 / seeds.length).toFixed(1), boss180: +(100 * b180 / seeds.length).toFixed(1), bankPerMin: +(bankSum / seeds.length).toFixed(2) };
}

console.log('clock+nose:', JSON.stringify(runClockAndNose(SEEDS16)));
console.log('kite49    :', JSON.stringify(run1v4(SEEDS16, 'kite49', 90)));
console.log('flank     :', JSON.stringify(run1v4(SEEDS16, 'flank_behind', 90)));
console.log('rush      :', JSON.stringify(run1v4(SEEDS8, 'rush', 90)));
console.log('quiet_pass:', JSON.stringify(run1v4(SEEDS16, 'quiet_pass', 35)));
console.log('shove_help:', JSON.stringify(run1v4(SEEDS16, 'shove_help', 35)));
console.log('end_kite38:', JSON.stringify(runEndless(SEEDS8, 'kite38')));
