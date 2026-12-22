// Measure for the stationary-subject Veil build. Usage: node wonder/measure_vane.mjs <vane|vane-noshade|oldphoto> <need> <N> <seed0> <bots> [density]
// Includes a copied long-kite policy (backs to 49 u) and a shade policy that stations the hull 5 u from the subject toward the foe centroid.
import { createWorld, step, foes, over, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import photograph from '../lead/brains/photograph.mjs';
import vane, { subjectOf } from './brains/vane.mjs';
import vane2 from './brains/vane2.mjs';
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
function makeShade(offset = 5) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return { name: offset === 5 ? 'shade' : 'cover', act(w, h) {
    if (w.tick % 25 === 0 || !target?.alive) target = nearest(w, h);
    if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const S = subjectOf(w), F = foes(w), cx = F.reduce((a, f) => a + f.x, 0) / F.length, cy = F.reduce((a, f) => a + f.y, 0) / F.length;
    const dx = cx - S.x, dy = cy - S.y, m = Math.hypot(dx, dy) || 1, D = { x: S.x + dx / m * offset, y: S.y + dy / m * offset };
    const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40);
      out = plan.solve(w, h, (q, k, t) => 3 * ((Math.hypot(q.x - D.x, q.y - D.y)) / 8) ** 2 + 0.4 * ((Math.hypot(q.x - (T.x + T.vx * t), q.y - (T.y + T.vy * t)) - 24) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
    }
    h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
    h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 80) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const [which = 'vane', need = 4.5, N = 24, seed0 = 9001, bots = 'long_kite,shade,circle,eclipse,rush,kite', density = 0.35] = process.argv.slice(2);
const botFor = b => b === 'long_kite' ? makeLongKite(49) : b === 'shade' ? makeShade(5) : b === 'cover' ? makeShade(1.5) : BOTS[b]();
for (const b of bots.split(',')) {
  let win = 0, photo = 0, died = 0, timeo = 0, t = 0, taken = 0, gotEnd = 0, deathFrames = 0, deathGot = 0;
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: +density, team: { faction: 'veil', minions: 4, rivals: 1 } });
    const brain = which === 'oldphoto' ? photograph('photo', { need: +need }) : which.startsWith('vane2') ? vane2(which, { need: +need }) : vane(which, { need: +need }), bot = botFor(b);
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); }
    if (w.verdict) photo++; else if (!w.hero.alive) died++; else if (over(w)) win++; else timeo++;
    t += w.t; taken += w.hero.taken; gotEnd += brain.state?.got ?? 0; deathFrames += brain.state?.deathFrames ?? 0; deathGot += brain.state?.deathGot ?? 0;
  }
  const pc = x => (100 * x / +N).toFixed(0).padStart(3) + '%';
  console.log(`${which.padEnd(12)} need ${need} seed0 ${seed0} dens ${density} ${b.padEnd(9)} youwin ${pc(win)} photographed ${pc(photo)} killed ${pc(died)} timeout ${pc(timeo)} ${(t / +N).toFixed(1)}s taken ${(taken / +N).toFixed(0)} meanGot ${(gotEnd / +N).toFixed(2)} deathFrames ${(deathFrames / +N).toFixed(2)} deathGot ${(deathGot / +N).toFixed(2)}`);
}
