// Deliberate feint player vs ghost-charge belief arms. Usage: node wonder/measure_ghostcharge.mjs <guess|last|live> <N> <seed0> <players> [density]
// Player: seeks a point behind a rock from the foe centroid; on losing all rock sightlines (or timeout), feint arm stops then reverses, control keeps running; then both fight.
import fs from 'node:fs';
import { createWorld, step, foes, over, DT, dist, rocksNear, makePlanner, safety, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import ghostcharge from './brains/ghostcharge.mjs';
const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
function makePlayer(feint, delayTicks) {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, phase = 'seek', phaseT = 0, runDir = null;
  const queue = [], state = { triggered: false, get phase() { return phase; } };
  return { name: (feint ? 'feint' : 'nofeint') + (delayTicks ? 'delay' : ''), state, act(w, h) {
    const F = foes(w); if (!F.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const cx = F.reduce((a, f) => a + f.x, 0) / F.length, cy = F.reduce((a, f) => a + f.y, 0) / F.length;
    const allBlocked = F.every(f => !clearLine(w, h, f));
    if (phase === 'seek' && ((allBlocked && w.t > 1.5) || w.t > 10)) {
      phase = 'trick'; phaseT = w.t; state.triggered = allBlocked;
      const sp = Math.hypot(h.vx, h.vy); runDir = sp > 2 ? { x: h.vx / sp, y: h.vy / sp } : { x: (h.x - cx) / (Math.hypot(h.x - cx, h.y - cy) || 1), y: (h.y - cy) / (Math.hypot(h.x - cx, h.y - cy) || 1) };
    }
    if (phase === 'trick' && w.t - phaseT > 1.8) phase = 'combat';
    // Cover point: just beyond the rock nearest to the centroid->hero line, on the far side from the centroid.
    let D = null, bestD = Infinity;
    for (const r of rocksNear(w, h, 80)) { const dx = r.x - cx, dy = r.y - cy, m = Math.hypot(dx, dy) || 1, q = { x: r.x + dx / m * (r.r + 7), y: r.y + dy / m * (r.r + 7) }, dd = Math.hypot(q.x - h.x, q.y - h.y); if (dd < bestD) { bestD = dd; D = q; } }
    let want = { x: 0, y: 0 };
    if (phase === 'seek') { if (D && bestD > 3) want = { x: (D.x - h.x) / bestD * 23, y: (D.y - h.y) / bestD * 23 }; else { const dx = h.x - cx, dy = h.y - cy, m = Math.hypot(dx, dy) || 1; want = { x: dx / m * 23, y: dy / m * 23 }; } }
    else if (phase === 'trick') { const e = w.t - phaseT; want = !feint ? { x: runDir.x * 23, y: runDir.y * 23 } : e < 0.9 ? { x: 0, y: 0 } : { x: -runDir.x * 20, y: -runDir.y * 20 }; }
    const T = nearest(w, h), g = h.gun, L = lead(h, T, g.speed), aimHead = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) {
      const rocks = rocksNear(w, h, 40);
      if (phase === 'combat') out = plan.solve(w, h, (q, k, t) => { const ex = T.x + T.vx * t, ey = T.y + T.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1, vt = ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r; return 2 * ((r - 18) / 8) ** 2 + 2 * ((vt - 17) / 17) ** 2 + safety(q, k, h, rocks, []); }, q => headingOf(T.x - q.x, T.y - q.y));
      else { const faceA = Math.hypot(want.x, want.y) > 1 ? Math.atan2(want.y, want.x) : Math.atan2(cy - h.y, cx - h.x); out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocks, []), () => headingOf(Math.cos(faceA), Math.sin(faceA))); }
    }
    const head = phase === 'combat' ? aimHead : Math.hypot(want.x, want.y) > 1 ? headingOf(want.x, want.y) : aimHead;
    // Delay models stale intent (thrust/strafe/desired heading), not a stale servo pulse: yaw servo and fire interlock are computed when the intent is applied.
    const intent = { thrust: out.thrust, strafe: out.strafe, head, combat: phase === 'combat' };
    queue.push(intent);
    const use = delayTicks === 0 ? intent : queue.length > delayTicks ? queue.shift() : null;
    h.cmd = use ? { thrust: use.thrust, strafe: use.strafe, yaw: aimYaw(h, use.head), fire: use.combat && dist(h, T) < g.range * 0.9 && Math.abs(wrap(aimHead - h.yaw)) < 0.09 && clearLine(w, h, T) } : { thrust: 0, strafe: 0, yaw: 0, fire: false };
  } };
}
const [arm = 'guess', N = 16, seed0 = 11001, players = 'feint,nofeint,feintdelay,nofeintdelay', density = 0.6] = process.argv.slice(2);
const playerFor = name => makePlayer(name.includes('feint') && !name.startsWith('nofeint'), name.includes('delay') ? 10 : 0);
const median = a => { if (!a.length) return null; const s = [...a].sort((x, y) => x - y); return s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2; };
const result = {};
for (const pname of players.split(',')) {
  let win = 0, died = 0, timeo = 0, tSum = 0, taken = 0, dealt = 0, kills = 0, trig = 0, starts = 0, finishes = 0, empty = 0, backShipSec = 0, anyBackSec = 0; const offs = [];
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: +density, team: { faction: 'bastion', minions: 4, rivals: 1 } });
    const brain = ghostcharge(arm), bot = playerFor(pname); let ev = 0;
    while (w.t < 45 && !over(w)) {
      bot.act(w, w.hero); brain.act(w, foes(w));
      for (; ev < brain.state.events.length; ev++) { const e = brain.state.events[ev]; if (e.e === 'start') starts++; if (e.e === 'finish') { finishes++; offs.push(e.heroDist); if (e.heroDist > 12) empty++; } }
      let any = false;
      for (const s of foes(w)) { const d = Math.hypot(w.hero.x - s.x, w.hero.y - s.y); if (d <= w.hero.gun.range && clearLine(w, w.hero, s)) { const nx = -Math.sin(s.yaw), ny = Math.cos(s.yaw), dot = (nx * (w.hero.x - s.x) + ny * (w.hero.y - s.y)) / (d || 1); if (dot < -0.5) { backShipSec += DT; any = true; } } }
      if (any) anyBackSec += DT;
      step(w);
    }
    if (bot.state.triggered) trig++;
    if (w.hero.alive && over(w)) win++; else if (!w.hero.alive) died++; else timeo++;
    tSum += w.t; taken += w.hero.taken; dealt += w.hero.dealt; kills += w.ships.filter(s => s.side === 1 && !s.alive).length;
  }
  const pc = x => (100 * x / +N).toFixed(0).padStart(3) + '%';
  result[pname] = { win, died, timeout: timeo, chargesPerFight: +(finishes / +N).toFixed(2), emptyFrac: finishes ? +(empty / finishes).toFixed(3) : null, medianOff: offs.length ? +median(offs).toFixed(1) : null, backShipSecPerFight: +(backShipSec / +N).toFixed(2), anyBackSecPerFight: +(anyBackSec / +N).toFixed(2), taken: +(taken / +N).toFixed(0), dealt: +(dealt / +N).toFixed(0), kills: +(kills / +N).toFixed(2), triggered: trig + '/' + N, t: +(tSum / +N).toFixed(1) };
  console.log(`${arm.padEnd(6)} seed0 ${seed0} dens ${density} ${pname.padEnd(13)} youwin ${pc(win)} died ${pc(died)} timeout ${pc(timeo)} charges ${(finishes / +N).toFixed(2)}/fight empty ${finishes ? (100 * empty / finishes).toFixed(0) : '-'}% medOff ${offs.length ? median(offs).toFixed(1) : '-'}u backShip ${(backShipSec / +N).toFixed(2)}s anyBack ${(anyBackSec / +N).toFixed(2)}s taken ${(taken / +N).toFixed(0)} dealt ${(dealt / +N).toFixed(0)} trig ${trig}/${N}`);
}
fs.writeFileSync(new URL(`./ghostcharge_${arm}.json`, import.meta.url), JSON.stringify({ arm, seeds: `${seed0}-${+seed0 + +N - 1}`, density: +density, result }, null, 1));
