// Approach measure: how long between "I can tell they mind" and the first hit, for four quiet players.
// Usage: node wonder/measure_approach.mjs <faction> <today|r11|mind> <N> <seed0> [players] [out.json]
// Peace first (10 s, player absent), then the player appears. The player never fires and cannot die.
// "They mind" is scored from visible geometry per faction. First shot = first foe fire command.
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, clamp, clearLine } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import ordinaryR11 from '../wonder/brains/ordinary_r11.mjs';
import ordinary from '../wonder/brains/ordinary.mjs';

const segD = (q, A, B) => {
  const dx = B.x - A.x, dy = B.y - A.y, L = dx * dx + dy * dy || 1e-9;
  const u = clamp(((q.x - A.x) * dx + (q.y - A.y) * dy) / L, 0, 1);
  return { d: Math.hypot(q.x - A.x - dx * u, q.y - A.y - dy * u), u };
};
function siteOf(brain, w) {
  const S = brain.state;
  if (S?.pile) return S.pile;
  if (S?.A) return { x: (S.A.x + S.B.x) / 2, y: (S.A.y + S.B.y) / 2 };
  if (S?.S) return S.S;
  const F = foes(w);
  return { x: F.reduce((a, s) => a + s.x, 0) / F.length, y: F.reduce((a, s) => a + s.y, 0) / F.length };
}
export function theyMind(w, brain, faction, at) {
  const h = at ?? w.hero, F = foes(w).filter(s => s.rank !== 'salvage'), S = brain.state;
  if (!F.length) return false;
  if (faction === 'shoal' && S?.pile) {
    return F.filter(s => { const r = segD(s, h, S.pile); return r.d < 6 && r.u > 0.15 && r.u < 0.85; }).length >= 2;
  }
  if (faction === 'bastion' && S?.A) {
    const C = { x: (S.A.x + S.B.x) / 2, y: (S.A.y + S.B.y) / 2 };
    const hx = h.x - C.x, hy = h.y - C.y, hm = Math.hypot(hx, hy) || 1;
    const W = { x: C.x + hx / hm * Math.min(12, 0.3 * hm), y: C.y + hy / hm * Math.min(12, 0.3 * hm) };
    const px = -hy / hm, py = hx / hm;
    const A = { x: W.x - px * 21, y: W.y - py * 21 }, B = { x: W.x + px * 21, y: W.y + py * 21 };
    return F.filter(s => segD(s, A, B).d < 5).length >= 3;
  }
  if (faction === 'veil' && S?.S?.rock) {
    const Roc = S.S.rock;
    return F.filter(s => dist(s, Roc) < Roc.r + 9 && !clearLine(w, s, h)).length >= 2;
  }
  const C = siteOf(brain, w);
  return F.filter(s => { const r = segD(s, h, C); return r.d < 6 && r.u > 0.15 && r.u < 0.85; }).length >= 2;
}
function quietBot(kind, C, ang, brain, faction) {
  const plan = makePlanner({ samples: 36 });
  let out = { thrust: 0, strafe: 0 }, leaving = false; const t00 = 10;
  const dir = { x: Math.cos(ang), y: Math.sin(ang) };
  const start = kind === 'passby' ? { x: C.x - dir.x * 70 - dir.y * 45, y: C.y - dir.y * 70 + dir.x * 45 }
    : kind === 'park' ? { x: C.x + dir.x * 35, y: C.y + dir.y * 35 }
      : { x: C.x + dir.x * 65, y: C.y + dir.y * 65 };
  return {
    name: kind, start,
    act(w, h) {
      if (kind === 'leaver' && !leaving && theyMind(w, brain, faction)) leaving = true;
      if (kind === 'clock' && !leaving && w.t - t00 >= 5) leaving = true;
      let want = { x: 0, y: 0 }, station = null;
      if (kind === 'passby') want = { x: dir.x * 15, y: dir.y * 15 };
      else if (kind === 'park') station = start;
      else if (leaving) want = { x: dir.x * 20, y: dir.y * 20 };
      else {
        const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
        want = m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
      }
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = station
          ? plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocks, []), () => headingOf(C.x - h.x, C.y - h.y))
          : plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocks, []), () => headingOf(want.x || dir.x, want.y || dir.y));
      }
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
    },
  };
}

const [faction = 'shoal', arm = 'mind', N = 8, seed0 = 36701, playersArg, outFile] = process.argv.slice(2);
const players = (playersArg ?? 'passby,park,slow,leaver').split(',');
const mkBrain = () => arm === 'today' ? today(faction) : arm === 'r11' ? ordinaryR11(faction + '-day') : ordinary(faction + '-day', { mind: true });
const result = {};
for (const pname of players) {
  const rows = [];
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: 0.35, aimLoose: 1.8, team: { faction, minions: 3, rivals: 1 }, range: 20 });
    const brain = mkBrain(), h = w.hero;
    h.hull = 1e6; h.x = 400; h.y = 400;
    w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const C = siteOf(brain, w), ang = (i * 2.39996) % (2 * Math.PI);
    const bot = quietBot(pname, C, ang, brain, faction);
    h.x = bot.start.x; h.y = bot.start.y; h.vx = 0; h.vy = 0; h.taken = 0;
    for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
    const t0 = w.t;
    let tFake = null, fakeStreak = 0, tNear = null, realTicks = 0, fakeTicks = 0, ticks = 0, dMind = null;
    let tSeen = null, tMind = null, tShot = null, tHit = null, dHit = null, minD = 1e9, mindStreak = 0;
    const mindPre = theyMind(w, brain, faction);
    while (w.t < t0 + 40 && foes(w).length) {
      bot.act(w, h); brain.act(w, foes(w));
      if (tShot === null && foes(w).some(s => s.cmd.fire)) tShot = w.t - t0;
      step(w);
      const t = w.t - t0;
      if (tSeen === null && foes(w).some(s => s.seesFoe)) tSeen = t;
      mindStreak = theyMind(w, brain, faction) ? mindStreak + 1 : 0;
      if (tMind === null && mindStreak >= 25) tMind = t - 0.5;
      if (tHit === null && h.taken > 0) { tHit = t; dHit = Math.min(...foes(w).map(s => dist(s, h))); }
      minD = Math.min(minD, dist(h, C));
      const S0 = siteOf(brain, w), rx = h.x - S0.x, ry = h.y - S0.y, turn = (i % 2 ? 1 : -1) * 2 * Math.PI / 3;
      const fake = { x: S0.x + rx * Math.cos(turn) - ry * Math.sin(turn), y: S0.y + rx * Math.sin(turn) + ry * Math.cos(turn) };
      const f = theyMind(w, brain, faction, fake);
      if (tHit === null) { ticks++; if (f) fakeTicks++; if (mindStreak > 0) realTicks++; }
      fakeStreak = f ? fakeStreak + 1 : 0;
      if (tFake === null && fakeStreak >= 25) tFake = t - 0.5;
      if (dMind === null && tMind !== null) dMind = dist(h, S0);
      if (tNear === null && w.shots.some(b => b.by.side !== h.side && Math.hypot(b.x - h.x, b.y - h.y) < 6)) tNear = t;
    }
    rows.push({ seed: +seed0 + i, mindPre, tSeen, tMind, tShot, tHit, window: tMind !== null ? +(((tHit ?? 40) - tMind)).toFixed(2) : null, tFake, tNear, realShare: +(realTicks / Math.max(1, ticks)).toFixed(3), fakeShare: +(fakeTicks / Math.max(1, ticks)).toFixed(3), dMind: dMind ? +dMind.toFixed(1) : null, dmg: +h.taken.toFixed(0), dHit: dHit ? +dHit.toFixed(1) : null, minSiteDist: +minD.toFixed(1) });
  }
  result[pname] = rows;
  const med = a => { const v = a.filter(x => x !== null).sort((x, y) => x - y); return v.length ? v[v.length >> 1] : null; };
  console.log(`${faction} ${arm} seeds ${seed0}+ ${pname.padEnd(7)} mind ${rows.filter(r => r.tMind !== null).length}/${rows.length} medMind ${med(rows.map(r => r.tMind))}s shot ${med(rows.map(r => r.tShot))}s hit ${rows.filter(r => r.tHit !== null).length}/${rows.length} medHit ${med(rows.map(r => r.tHit))}s medWindow ${med(rows.map(r => r.window))}s medDmg ${med(rows.map(r => r.dmg))}`);
}
if (outFile) fs.writeFileSync(new URL('./approach13/' + outFile, import.meta.url), JSON.stringify({ faction, arm, seeds: `${seed0}-${+seed0 + +N - 1}`, result }, null, 1));
