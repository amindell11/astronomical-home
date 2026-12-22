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


// Frames for a picture: one slow approach, minding squad against today's, same seed.
const seed = +(process.argv[2] ?? 27001), out = [];
for (const faction of ['shoal', 'bastion', 'veil']) for (const arm of ['today', 'mind']) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, team: { faction, minions: 3, rivals: 1 }, range: 20 });
  const brain = arm === 'today' ? today(faction) : ordinary(faction + '-day', { mind: true }), h = w.hero;
  h.hull = 1e6; h.x = 400; h.y = 400; w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  while (w.t < 10) {
    for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
    h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
  }
  for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
  const C = siteOf(brain, w), ang = 0.9, bot = quietBot('slow', C, ang, brain, faction);
  h.x = bot.start.x; h.y = bot.start.y; h.vx = 0; h.vy = 0; h.taken = 0;
  for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
  const frames = []; let shot = null, streak = 0, mind = null;
  while (w.t < 32) {
    bot.act(w, h); brain.act(w, foes(w));
    if (shot === null && foes(w).some(s => s.cmd.fire)) shot = w.t - 10;
    step(w);
    streak = theyMind(w, brain, faction) ? streak + 1 : 0; if (mind === null && streak >= 25) mind = w.t - 10.5;
    if (w.tick % 5 === 0) frames.push({ t: +(w.t - 10).toFixed(2), d: +dist(h, C).toFixed(1), hit: h.taken, hero: [h.x, h.y, h.yaw], foes: foes(w).map(s => [s.x, s.y, s.yaw, s.rank]), shots: w.shots.map(b => [b.x, b.y, b.vx, b.vy]) });
  }
  const props = w.ships.filter(s => s.rank === 'salvage' || s.rank === 'wreck').map(s => [s.x, s.y]);
  out.push({ faction, arm, seed, site: C, shot, mind, frames, props, rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 90).map(r => [r.x, r.y, r.r]) });
  console.log(faction, arm, 'mind', mind, 'shot', shot, 'rocks', out.at(-1).rocks.length, 'props', props.length);
}
fs.writeFileSync(new URL('./approach/frames.json', import.meta.url), JSON.stringify(out));
