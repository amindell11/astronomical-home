// Round 11 part 1 measure: does a carried loss change what the best tactic IS, or only the difficulty?
// Usage: node wonder/measure_carryover.mjs <pod|worn> <arm> <N> <seed0> <bots> <out.json>
// Pod primary metric: Pod recovered (a real rescue, not a clock win). Worn primary: squad cleared, hero alive.
// Extra bots use visible geometry only: pod position (a drawn body), foe nearest the pod, a plated ship's
// nose and its visible plate. No faction argument, no brain state beyond drawn bodies.
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine, nose } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import carryover from './brains/carryover.mjs';

function makeLongKite(targetR = 49) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return { name: 'kite49', act(w, h) {
    if (w.tick % 20 === 0 || !target?.alive) target = foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
    if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40), all = foes(w);
      out = plan.solve(w, h, (q, k, t) => {
        let c = 1.6 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - targetR) / 8) ** 2;
        for (const f of all) c += 2.2 * Math.max(0, 47 - Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t)) / 47;
        return c + safety(q, k, h, rocks, []);
      }, q => headingOf(T.x - q.x, T.y - q.y));
    }
    h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
    h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.96 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const nearestTo = (list, x, y) => list.reduce((b, f) => !b || Math.hypot(f.x - x, f.y - y) < Math.hypot(b.x - x, b.y - y) ? f : b, null);
function shooter(w, h, T, out) {
  const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
  h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
  h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
}
function makeShove(getBrain) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 };
  return { name: 'shove', act(w, h) {
    const S = getBrain().state, P = S.pod, R = S.recovery;
    if (!P || !R) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const F = foes(w), T = nearestTo(F, h.x, h.y);
    const dx = R.x - P.x, dy = R.y - P.y, m = Math.hypot(dx, dy) || 1, ux = dx / m, uy = dy / m;
    const station = { x: P.x - ux * 1.0, y: P.y - uy * 1.0 };
    const near = dist(h, P) < 6;
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40);
      out = near
        ? plan.solve(w, h, (q, k) => ((q.vx - ux * 9) ** 2 + (q.vy - uy * 9) ** 2) / 60 + safety(q, k, h, rocks, []), q => headingOf(ux, uy))
        : plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocks, []), q => T ? headingOf(T.x - q.x, T.y - q.y) : headingOf(ux, uy));
    }
    if (near) h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(ux, uy)), fire: false };
    else if (T) shooter(w, h, T, out); else h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(ux, uy)), fire: false };
  } };
}
function makeEscortKiller(getBrain) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 };
  return { name: 'escortkiller', act(w, h) {
    const P = getBrain().state.pod, F = foes(w);
    if (!F.length || !P) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const T = nearestTo(F, P.x, P.y);
    if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k, t) => 2 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - 11) / 8) ** 2 + safety(q, k, h, rocksNear(w, h, 40), []), q => headingOf(T.x - q.x, T.y - q.y));
    shooter(w, h, T, out);
  } };
}
function makeBehind() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 };
  return { name: 'behind', act(w, h) {
    const F = foes(w);
    if (!F.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const T = F.find(s => s.welds?.length) ?? nearestTo(F, h.x, h.y);
    if (w.tick % 5 === 0) {
      out = plan.solve(w, h, (q, k, t) => {
        const n = nose({ yaw: T.yaw }), bx = T.x + T.vx * t - n.x * 18, by = T.y + T.vy * t - n.y * 18;
        return 2.5 * (Math.hypot(q.x - bx, q.y - by) / 8) ** 2 + safety(q, k, h, rocksNear(w, h, 40), []);
      }, q => headingOf(T.x - q.x, T.y - q.y));
    }
    shooter(w, h, T, out);
  } };
}

const [kind = 'pod', arm = 'pod-mid', N = 20, seed0 = 35201, botsArg, outFile] = process.argv.slice(2);
const bots = (botsArg ?? (kind === 'pod' ? 'rush,circle,slash,kite,kite49,shove,escortkiller' : 'rush,circle,slash,kite,kite49,cover,behind')).split(',');
const TEAM = kind === 'pod' ? { faction: 'bastion', rivals: 1, minions: 4 } : { faction: 'shoal', rivals: 1, minions: 3 };
const result = {};
for (const bname of bots) {
  let primary = 0, denied = 0, died = 0, timeout = 0, kills = 0, taken = 0, tSum = 0, blocks = 0; const verdicts = {};
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: 0.35, aimLoose: 1.8, heals: true, team: TEAM });
    const brain = carryover(arm);
    const bot = bname === 'kite49' ? makeLongKite(49) : bname === 'shove' ? makeShove(() => brain) : bname === 'escortkiller' ? makeEscortKiller(() => brain) : bname === 'behind' ? makeBehind() : BOTS[bname]();
    const n0 = foes(w).length;
    if (kind === 'pod') { while (w.t < 60 && w.hero.alive && !w.verdict && (foes(w).length || w.t < 60)) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); if (!foes(w).length && bname !== 'shove') break; } }
    else while (w.t < 60 && w.hero.alive && foes(w).length && !w.verdict) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); }
    if (kind === 'pod' ? w.verdict === 'Pod recovered' : (w.hero.alive && !foes(w).length)) primary++;
    if (kind === 'pod' && w.hero.alive && w.verdict !== 'They took the pod home') denied++;
    if (!w.hero.alive) died++;
    if (w.t >= 60 && w.hero.alive && !w.verdict) timeout++;
    if (w.verdict) verdicts[w.verdict] = (verdicts[w.verdict] ?? 0) + 1;
    kills += w.ships.filter(s => s.side === 1 && !s.alive).length; taken += w.hero.taken; tSum += w.t;
    blocks += w.events.filter(e => e.e === 'weld_block').length;
  }
  const pc = x => Math.round(100 * x / +N) + '%';
  result[bname] = { primary, denied, died, timeout, kills: +(kills / +N).toFixed(2), taken: Math.round(taken / +N), t: +(tSum / +N).toFixed(1), blocks: +(blocks / +N).toFixed(1), verdicts };
  console.log(`${kind} ${arm} seeds ${seed0}+ ${bname.padEnd(13)} primary ${pc(primary)} denied ${pc(denied)} died ${pc(died)} timeout ${pc(timeout)} kills ${(kills / +N).toFixed(2)} taken ${Math.round(taken / +N)} ${(tSum / +N).toFixed(1)}s blocks ${(blocks / +N).toFixed(1)} ${JSON.stringify(verdicts)}`);
}
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ kind, arm, seeds: `${seed0}-${+seed0 + +N - 1}`, team: TEAM, result }, null, 1));
