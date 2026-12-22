// Same as matrix_heldout.mjs, but squads keep landing (petri/more.mjs). Stops at 90 s, your death, or the first time they get their prize.
// Held-out copy of Wonder's matrix: per-seed rows, plus 'guardshoot', which stands where guard-the-thing stands and shoots whoever is doing the job.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
// Different-answer matrix: seven player policies against three complete faction wrappers.
// Usage: node wonder/measure_matrix.mjs <bastion|shoal|veil> <N> <seed0> [policies]
// Primary metric matches the prize-in-a-place check: player alive and the enemy did not get its objective by the cap.
import fs from 'node:fs';
import { createWorld, step, foes, over, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import complete from '../wonder/brains/complete.mjs';
import { subjectOf } from '../wonder/brains/vane2.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
import { reinforce } from '../petri/more.mjs';
function makeLongKite(targetR = 49) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return { name: `long_kite_${targetR}`, act(w, h) {
      if (w.tick % 20 === 0 || !target?.alive) target = nearest(w, h);
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40), all = foes(w);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let c = 1.6 * ((Math.hypot(q.x - ex, q.y - ey) - targetR) / 8) ** 2;
          for (const f of all) c += 2.2 * Math.max(0, 47 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 47;
          return c + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.96 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const nearestTo = (list, x, y) => list.reduce((b, f) => !b || Math.hypot(f.x - x, f.y - y) < Math.hypot(b.x - x, b.y - y) ? f : b, null);
function objectiveTarget(w, h, faction, brain) {
  const F = foes(w).filter(s => s !== w.cargo); if (!F.length) return null;
  if (faction === 'bastion' && w.cargo) return nearestTo(F, w.cargo.x, w.cargo.y);
  if (faction === 'shoal') {
    const tow = w.tethers.find(r => r.a?.side === 1 && r.b?.rank === 'salvage')?.a; if (tow?.alive) return tow;
    const cousins = (brain.stats?.().cousins ?? []).filter(c => c.alive && !c.extracted);
    if (cousins.length) { const c = nearestTo(cousins, h.x, h.y); return nearestTo(F, c.x, c.y); }
    return F.reduce((b, f) => !b || f.hull + f.shield < b.hull + b.shield ? f : b, null);
  }
  if (faction === 'veil') {
    const pair = (brain.state?.pair ?? []).filter(s => s.alive); if (pair.length) return nearestTo(pair, h.x, h.y);
    const S = brain.state?.subject; if (S) return nearestTo(F, S.x, S.y);
  }
  return nearestTo(F, h.x, h.y);
}
function guardPoint(w, h, faction, brain) {
  const F = foes(w); if (!F.length) return null;
  const cx = F.reduce((a, f) => a + f.x, 0) / F.length, cy = F.reduce((a, f) => a + f.y, 0) / F.length;
  if (faction === 'bastion') {
    if (!w.cargo || !w.home) return null;
    const dx = w.home.x - w.cargo.x, dy = w.home.y - w.cargo.y, m = Math.hypot(dx, dy) || 1;
    return { x: w.cargo.x + dx / m * (w.cargo.d.radius + 3), y: w.cargo.y + dy / m * (w.cargo.d.radius + 3) };
  }
  if (faction === 'shoal') {
    const cousins = (brain.stats?.().cousins ?? []).filter(c => c.alive && !c.extracted && !c.welded);
    if (!cousins.length) return null;
    const c = nearestTo(cousins, h.x, h.y), dx = cx - c.x, dy = cy - c.y, m = Math.hypot(dx, dy) || 1;
    return { x: c.x + dx / m * 5, y: c.y + dy / m * 5 };
  }
  const S = brain.state?.subject ?? subjectOf(w), dx = cx - S.x, dy = cy - S.y, m = Math.hypot(dx, dy) || 1;
  return { x: S.x + dx / m * 5, y: S.y + dy / m * 5 };
}
function makeObjectiveBot(kind, faction, getBrain) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 };
  return { name: kind, act(w, h) {
    const F = foes(w).filter(s => s !== w.cargo); if (!F.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const brain = getBrain(), shoot = kind !== 'guardthing' ? objectiveTarget(w, h, faction, brain) : nearestTo(F, h.x, h.y);
    const T = shoot ?? F[0], g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40);
      if (kind === 'attackcarrier') {
        out = plan.solve(w, h, (q, k, t) => 2 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - 11) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
      } else {
        const D = guardPoint(w, h, faction, brain);
        if (faction === 'bastion' && D && w.cargo && w.recovery && dist(h, D) < 6) {
          const dx = w.recovery.x - w.cargo.x, dy = w.recovery.y - w.cargo.y, m = Math.hypot(dx, dy) || 1, want = { x: dx / m * 18, y: dy / m * 18 };
          out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
        } else if (D) out = plan.solve(w, h, (q, k, t) => 3 * ((Math.hypot(q.x - D.x, q.y - D.y)) / 8) ** 2 + 0.3 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - 24) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
        else out = plan.solve(w, h, (q, k, t) => 2 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - 18) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
      }
    }
    h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
    h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const [faction = 'bastion', N = 20, seed0 = 20001, policies = 'rush,circle,slash,kite,kite49,attackcarrier,guardthing'] = process.argv.slice(2);
const TEAM = { bastion: { faction: 'bastion', rivals: 1, minions: 4 }, shoal: { faction: 'shoal', rivals: 1, minions: 3 }, veil: { faction: 'veil', rivals: 1, minions: 4 } }[faction];
const botFor = (name, brain) => name === 'flank' || name === 'bait' ? getR3Player(name === 'flank' ? 'flank_behind' : 'corpse_bait', brain) : name === 'kite49' ? makeLongKite(49) : name === 'attackcarrier' || name === 'guardthing' || name === 'guardshoot' ? makeObjectiveBot(name, faction, () => brain) : BOTS[name]();
const enemyGot = (w, brain) => faction === 'bastion' ? (w.verdict === 'Bastion took it home' ? 1 : 0) : faction === 'shoal' ? ((brain.stats?.().haulDeliveries ?? 0) > 0 ? 1 : 0) : (w.verdict ? 1 : 0);
const result = {};
for (const pname of policies.split(',')) {
  const rows = []; let success = 0, got = 0, died = 0, cleared = 0, timeo = 0, tSum = 0, taken = 0, kills = 0; const verdicts = {};
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: 0.35, aimLoose: 1.8, heals: true, team: TEAM });
    const brain = complete(faction), bot = botFor(pname, brain), n0 = foes(w).length; const more = reinforce(w, faction); let first = null;
    while (w.t < 90 && w.hero.alive && !w.verdict && first === null) { more(); bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (w.tick % 10 === 0 && enemyGot(w, brain)) first = w.t; }
    const g = enemyGot(w, brain); got += g;
    if (w.hero.alive && !g) success++; rows.push([+seed0 + i, +(w.hero.alive && !g), g, +!w.hero.alive, +(w.hero.alive && !foes(w).length), +w.t.toFixed(1)]);
    if (!w.hero.alive) died++;
    if (w.hero.alive && !foes(w).length) cleared++;
    if (w.t >= 90 && w.hero.alive && foes(w).length && !w.verdict) timeo++;
    if (w.verdict) verdicts[w.verdict] = (verdicts[w.verdict] ?? 0) + 1;
    tSum += w.t; taken += w.hero.taken; kills += n0 - foes(w).length;
  }
  const pc = x => (100 * x / +N).toFixed(0).padStart(3) + '%';
  result[pname] = { rows, success, enemyGot: got, died, cleared, timeout: timeo, taken: +(taken / +N).toFixed(0), kills: +(kills / +N).toFixed(2), t: +(tSum / +N).toFixed(1), verdicts };
  console.log(`${faction.padEnd(8)} seed0 ${seed0} ${pname.padEnd(13)} denied&lived ${pc(success)} enemyGot ${pc(got)} died ${pc(died)} cleared ${pc(cleared)} timeout ${pc(timeo)} ${(tSum / +N).toFixed(1)}s taken ${(taken / +N).toFixed(0)} kills ${(kills / +N).toFixed(2)} verdicts ${JSON.stringify(verdicts)}`);
}
fs.writeFileSync(new URL(`./matrix_more/${faction}_${policies}_${seed0}.json`, import.meta.url), JSON.stringify(result));
