// Repeat Neon's round 3 on unused maps, with simpler players added. node neon3_check.mjs <arm> <player> <N> <seed0>
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine, nose } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';
import scrapWeld, { attachPhysicalWeld } from '../neon/brains/scrap_weld.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
const [arm, who, N, seed0] = [process.argv[2], process.argv[3], +process.argv[4], +process.argv[5]];
// One radius, one direction, always firing. Knows nothing about shields. `lag` delays its flying by that many ticks.
function orbit(R, V, lag = 0) {
  const plan = makePlanner({ samples: 40 }); let out = { thrust: 0, strafe: 0 }, T = null; const queue = [];
  return { act(w, h) {
    const F = foes(w); if (w.tick % 20 === 0 || !T?.alive) T = F.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
    if (!T) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
    const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
    if (w.tick % 5 === 0) { const rocks = rocksNear(w, h, 40);
      out = plan.solve(w, h, (q, k, t) => { const rx = q.x - T.x - T.vx * t, ry = q.y - T.y - T.vy * t, r = Math.hypot(rx, ry) || 1, vt = ((q.vx - T.vx) * -ry + (q.vy - T.vy) * rx) / r; return 2 * ((r - R) / 8) ** 2 + 2 * ((vt - V) / V) ** 2 + safety(q, k, h, rocks, []); }, q => headingOf(T.x - q.x, T.y - q.y)); }
    queue.push(out); const o = queue.length > lag ? queue.shift() : { thrust: 0, strafe: 0 };
    h.cmd.thrust = o.thrust; h.cmd.strafe = o.strafe; h.cmd.yaw = aimYaw(h, head);
    h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 84) && dist(h, T) < g.range * 0.92 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
  } };
}
const boss = arm.startsWith('boss'), kind = arm.slice(arm.indexOf(':') + 1);
const rows = [];
for (let seed = seed0; seed < seed0 + N; seed++) {
  const team = boss ? { faction: 'shoal', minions: 0, rivals: 1 } : arm.startsWith('today') ? { faction: kind, minions: 3, rivals: 1 } : { faction: 'shoal', minions: 3, rivals: 1 };
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team });
  const b = arm.startsWith('today') ? today(kind) : scrapWeld(kind);
  if (boss && kind !== 'combat_only') { const r = foes(w)[0]; for (let i = 0; i < 3; i++) attachPhysicalWeld(w, r, { id: 300 + i, cls: 'ValisMinion', gunName: 'LightRippers', vx: r.vx, vy: r.vy, yawRate: r.yawRate, inertia: 100, d: { mass: 215 } }, { enableShield: kind !== 'gun_only', enableGun: kind !== 'shield_only' }); }
  const p = who === 'orbit14' ? orbit(14, 24) : who === 'orbit14lag' ? orbit(14, 24, 12) : who === 'orbit26' ? orbit(26, 20) : getR3Player(who, b);
  let behind = 0, n = 0, maxW = 0;
  while (w.t < 90 && w.hero.alive && foes(w).length) { p.act(w, w.hero); b.act(w, foes(w)); step(w);
    if (w.tick % 6 === 0) for (const s of foes(w)) { maxW = Math.max(maxW, s.welds?.length ?? 0); if (s.welds?.length) { const q = nose(s), d = dist(s, w.hero) || 1; n++; if (((w.hero.x - s.x) * q.x + (w.hero.y - s.y) * q.y) / d < 0) behind++; } } }
  rows.push([seed, !w.hero.alive ? 0 : foes(w).length ? 2 : 1, +w.hero.taken.toFixed(1), +w.t.toFixed(1), b.stats?.().shieldBlocks ?? 0, n ? +(behind / n).toFixed(3) : null, maxW]);
}
fs.writeFileSync(`neon3/${arm.replace(':', '-')}_${who}_${seed0}.json`, JSON.stringify(rows));
const f = v => Math.round(100 * rows.filter(r => r[1] === v).length / N), m = i => (rows.reduce((a, r) => a + (r[i] ?? 0), 0) / N).toFixed(1);
console.log(arm.padEnd(18), who.padEnd(13), `clears ${f(1)}%  dies ${f(0)}%  unfinished ${f(2)}%  damage ${m(2)}  secs ${m(3)}  blocks ${m(4)}  welds3+ ${rows.filter(r => r[6] >= 3).length}`);
