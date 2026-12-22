// Round 6 Held-Out Block B: Noses & Trigger Pass Mark (seeds 622001..622048, n=48)
// + Blind Judging Sheet (seeds 622501..622524, 24 panels, player omitted, key in r6_point_key.json ONLY).
// Pass mark: clock_5s hit <= 5/48 AND blind sheet noses clearly point at the hidden player!
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, wrap, rng } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import ordinary from '../../wonder/brains/ordinary.mjs';
import ablate from '../../lead/neon5/shoal_ablate.mjs';
import shoalR6 from '../brains/shoal_r6.mjs';
import { newcombe, pct, median } from './stats.mjs';

const SEEDS48 = Array.from({ length: 48 }, (_, i) => 622001 + i);

function siteOf(b, w) {
  const st = b.stats?.() ?? b.state ?? {};
  if (st.pile) return st.pile;
  const F = foes(w).filter(s => s.rank !== 'salvage');
  return F.length ? { x: F.reduce((a, s) => a + s.x, 0) / F.length, y: F.reduce((a, s) => a + s.y, 0) / F.length } : { x: 0, y: 0 };
}

function peace(w, b, h, keepSelfKnown = false) {
  h.hull = 1e6; h.x = 400; h.y = 400;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  while (w.t < 10) {
    for (const s of foes(w)) {
      s.seen.length = 0;
      s.seesFoe = false;
      s.known = keepSelfKnown ? { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 } : null;
    }
    h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    b.act(w, foes(w));
    for (const s of foes(w)) s.cmd.fire = false;
    step(w);
  }
  for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
}

function runArm(seeds, armName, mkBrain) {
  const modes = ['clock', 'passby', 'park', 'slow'];
  const out = {};
  for (const mode of modes) {
    let hit = 0, foeHit = 0, shot = 0;
    const shotTs = [], nose30 = [], decoy30 = [], minDs = [];
    for (let i = 0; i < seeds.length; i++) {
      const seed = seeds[i];
      const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
      const b = mkBrain(), h = w.hero;
      peace(w, b, h, armName === 'today');
      const C = siteOf(b, w), ang = (i * 2.39996) % (2 * Math.PI);
      const dir = { x: Math.cos(ang), y: Math.sin(ang) };
      const start = mode === 'passby' ? { x: C.x - dir.x * 70 - dir.y * 45, y: C.y - dir.y * 70 + dir.x * 45 }
        : mode === 'park' ? { x: C.x + dir.x * 35, y: C.y + dir.y * 35 }
          : { x: C.x + dir.x * 65, y: C.y + dir.y * 65 };
      h.x = start.x; h.y = start.y; h.vx = 0; h.vy = 0; h.taken = 0; w.events.length = 0;
      for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
      const plan = makePlanner({ samples: 36 });
      let ctl = { thrust: 0, strafe: 0 }, didShot = false, sampled = false, minD = 1e9;

      while (w.t < 50 && foes(w).filter(s => s.rank !== 'salvage').length) {
        const leaving = mode === 'clock' && w.t >= 15;
        let want = { x: 0, y: 0 }, station = null;
        if (mode === 'passby') want = { x: dir.x * 15, y: dir.y * 15 };
        else if (mode === 'park') station = start;
        else if (leaving) want = { x: dir.x * 20, y: dir.y * 20 };
        else { const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1; want = m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 }; }
        if (w.tick % 5 === 0) {
          const rocks = rocksNear(w, h, 40);
          ctl = station
            ? plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocks, []), () => headingOf(C.x - h.x, C.y - h.y))
            : plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocks, []), () => headingOf(want.x || dir.x, want.y || dir.y));
        }
        h.cmd = { thrust: ctl.thrust, strafe: ctl.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
        b.act(w, foes(w));
        if (!didShot && foes(w).filter(s => s.rank !== 'salvage').some(s => s.cmd.fire)) { didShot = true; shotTs.push(w.t - 10); }
        step(w);
        const dC = dist(h, C);
        if (dC < minD) minD = dC;
        if (mode === 'slow' && !sampled && (didShot || dC < 30)) {
          sampled = true;
          const F = foes(w).filter(s => s.rank !== 'salvage');
          const dAng = ang + 2 * Math.PI / 3;
          const decoy = { x: C.x + Math.cos(dAng) * 30, y: C.y + Math.sin(dAng) * 30 };
          if (F.length) {
            let eH = 0, eD = 0;
            for (const s of F) {
              eH += Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI;
              eD += Math.abs(wrap(headingOf(decoy.x - s.x, decoy.y - s.y) - s.yaw)) * 180 / Math.PI;
            }
            nose30.push(eH / F.length);
            decoy30.push(eD / F.length);
          }
        }
      }
      if (h.taken > 0) hit++;
      if (w.events.some(e => e.e === 'hit' && e.id === h.id && e.by > 0)) foeHit++;
      if (didShot) shot++;
      minDs.push(minD);
    }
    out[mode] = {
      n: seeds.length, hit, hitPct: pct(hit, seeds.length), foeHit, foeHitPct: pct(foeHit, seeds.length), shot, shotPct: pct(shot, seeds.length),
      medShotT: median(shotTs), medMinD: median(minDs),
      ...(mode === 'slow' ? { medNose30Deg: median(nose30), medDecoy30Deg: median(decoy30) } : {}),
    };
  }
  console.log(armName.padEnd(11), JSON.stringify(out));
  return out;
}

function buildBlindSheet() {
  const rand = rng(622500);
  const kinds = [];
  for (let i = 0; i < 24; i++) kinds.push({ near: i < 18 });
  for (let i = kinds.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [kinds[i], kinds[j]] = [kinds[j], kinds[i]]; }
  const panels = [], key = [];
  kinds.forEach((K, i) => {
    const seed = 622501 + i;
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
    const b = shoalR6('shoal', {}), h = w.hero, plan = makePlanner({ samples: 36 });
    peace(w, b, h);
    const C = siteOf(b, w), ang = rand() * 2 * Math.PI;
    if (K.near) {
      h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = 0; h.vy = 0;
      for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
    }
    let ctl = { thrust: 0, strafe: 0 }, shot = false;
    const tr = [];
    while (w.t < 40) {
      if (!K.near) for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
      const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
      const want = K.near && m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
      if (w.tick % 5 === 0) ctl = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(dx, dy));
      h.cmd = { thrust: ctl.thrust, strafe: ctl.strafe, yaw: aimYaw(h, headingOf(dx, dy)), fire: false };
      b.act(w, foes(w));
      if (!K.near) for (const s of foes(w)) s.cmd.fire = false;
      shot ||= foes(w).some(s => s.cmd.fire);
      step(w);
      tr.push(foes(w).map(s => [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.rank]));
      if (K.near ? (shot || dist(h, C) < 30) : w.t > 15) break;
    }
    const wrecks = b.stats().hulls.filter(c => c.alive).map(c => [+c.x.toFixed(2), +c.y.toFixed(2)]);
    const ropes = w.tethers.filter(r => r.a.side === 1 && r.b.alive).map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2)]);
    panels.push({ C, tr: tr.slice(-200), wrecks, ropes, rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]) });
    // Compute actual mean nose bearing for automated check (stored only in key!)
    const F = foes(w);
    const trueAng = K.near ? +(Math.atan2(h.y - C.y, h.x - C.x) * 180 / Math.PI).toFixed(0) : null;
    const meanNoseErr = (K.near && F.length) ? +(F.reduce((a, s) => a + Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI, 0) / F.length).toFixed(1) : null;
    key.push({ panel: i + 1, seed, present: K.near, angleDeg: trueAng, d: +dist(h, C).toFixed(1), t: +(w.t - 10).toFixed(1), shot, meanNoseErr });
  });
  fs.writeFileSync(new URL('./r6_point_panels.json', import.meta.url), JSON.stringify(panels));
  fs.writeFileSync(new URL('./r6_point_key.json', import.meta.url), JSON.stringify(key, null, 2));
  const errs = key.filter(k => k.present && k.meanNoseErr !== null).map(k => k.meanNoseErr);
  console.log('Blind sheet built: 24 panels (18 near, 6 empty), medNoseErr:', median(errs), 'deg');
}

const onlyArg = process.argv[2] ?? 'all';
const allArms = [
  ['shoal_r6', () => shoalR6('shoal', {})],
  ['shoal_r5', () => ablate('shoal', { noHelp: true })],
  ['wonder_r13', () => ordinary('shoal-day', { mind: true })],
  ['today', () => today('shoal')],
];
console.log(`=== Held-Out Block B (${onlyArg}): Noses & Trigger Pass Mark (622001..622048, n=48) ===`);
const outPath = new URL(`./blockB_${onlyArg}.json`, import.meta.url);
const res = { seeds: '622001..622048' };
for (const [name, mk] of allArms) {
  if (onlyArg === 'all' || onlyArg.split(',').includes(name)) {
    res[name] = runArm(SEEDS48, name, mk);
  }
}
if (res.shoal_r6 && res.wonder_r13) console.log('clock_5s r6 vs wonder_r13 CI:', newcombe(res.shoal_r6.clock.hit, 48, res.wonder_r13.clock.hit, 48));
if (res.shoal_r6 && res.today) console.log('clock_5s r6 vs today      CI:', newcombe(res.shoal_r6.clock.hit, 48, res.today.clock.hit, 48));
fs.writeFileSync(outPath, JSON.stringify(res, null, 2));
if (onlyArg === 'all' || onlyArg.split(',').includes('sheet')) buildBlindSheet();
