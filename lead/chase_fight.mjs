// Do the three chases still differ in REAL fights: same Shoal hulls, guns on, player policies that fight back? Also: how much of a fight is a chase at all, and does chasing cost them anything? Seeds 9501+.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { readFileSync, writeFileSync } from 'node:fs'; import { createWorld, step, foes, over, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs'; import today from '../petri/brains/today.mjs'; import chase from './brains/chase.mjs'; import chase2 from '../wonder/brains/chase2.mjs';
const src = readFileSync(new URL('../neon/attack_photograph.mjs', import.meta.url), 'utf8'), body = src.slice(src.indexOf('function makeLongKite'), src.indexOf('const seeds ='));
const longKite = new Function('foes', 'dist', 'makePlanner', 'lead', 'headingOf', 'rocksNear', 'safety', 'aimYaw', 'wrap', 'clearLine', body + '; return makeLongKite;')(foes, dist, makePlanner, lead, headingOf, rocksNear, safety, aimYaw, wrap, clearLine);
// far: a ship only chases while it is out of its own gun range, so turning its back costs it no shots.
const far = process.argv[5] === 'far', when = far ? (w, s, p) => Math.hypot(s.x - p.x, s.y - p.y) > s.gun.range * 0.95 : () => true;
const plain = process.argv[5] === 'today';
const MAKE = plain ? { shoal: () => today('shoal'), bastion: () => today('bastion'), veil: () => today('veil') } : { none: () => today('shoal'), shoal: () => chase2('trailer2', { base: 'shoal', when }), bastion: () => chase2('overrun', { base: 'shoal', when }), veil: () => chase('pacer', { base: 'shoal', when }) };
const [kind, N = 14, S0 = 9501] = process.argv.slice(2), rows = [], bin = (v, lo, hi, n) => Math.max(0, Math.min(n - 1, Math.floor((v - lo) / (hi - lo) * n)));
for (const [b, mk] of [['circle', BOTS.circle], ['rush', BOTS.rush], ['kite', BOTS.kite], ['kite49', () => longKite(49)], ['cover', BOTS.cover], ['slash', BOTS.slash]]) { let win = 0, taken = 0, run = 0, all = 0, t = 0;
  for (let i = 0; i < +N; i++) { const w = createWorld({ seed: +S0 + i, team: { faction: 'shoal', minions: 4, rivals: 1 } }), brain = MAKE[kind](), bot = mk(), A = new Float64Array(49), O = new Float64Array(6), Y = new Float64Array(6), hist = []; let n = 0;
    while (w.t < 90 && !over(w)) { bot.act(w, w.hero); brain.act(w, foes(w)); const h = w.hero, T = foes(w);
      if (w.tick % 5 === 0) { hist.push([h.x, h.y]); const v = Math.hypot(h.vx, h.vy), mx = T.reduce((a, o) => a + o.x, 0) / T.length, my = T.reduce((a, o) => a + o.y, 0) / T.length, D = Math.hypot(h.x - mx, h.y - my) || 1; all++;
        if (v > 6 && ((h.x - mx) * h.vx + (h.y - my) * h.vy) / (v * D) > 0.35) { run++; const ux = h.vx / v, uy = h.vy / v, past = hist.slice(-80, -5);
          for (const o of T) { const x = o.x - h.x, y = o.y - h.y; A[bin(x * ux + y * uy, -56, 56, 7) * 7 + bin(Math.abs(x * uy - y * ux), 0, 40, 7)]++; n++; let m = 99; for (const q of past) m = Math.min(m, Math.hypot(o.x - q[0], o.y - q[1])); O[bin(m, 0, 18, 6)]++; Y[bin(Math.abs(wrap(headingOf(h.x - o.x, h.y - o.y) - o.yaw)), 0, Math.PI, 6)]++; } } }
      step(w); }
    win += w.hero.alive && over(w); taken += w.hero.taken; t += w.t; if (n > 20) rows.push({ kind, bot: b, seed: i, f: [...A, ...O, ...Y].map(x => x / n) }); }
  console.log(`${kind.padEnd(8)} ${b.padEnd(7)} player clears ${(100 * win / N).toFixed(0).padStart(3)}%  damage ${(taken / N).toFixed(0).padStart(3)}  ${(t / N).toFixed(0)}s  you are running ${(100 * run / all).toFixed(0)}% of the fight`); }
if (kind !== 'none') writeFileSync(`out/tell_${plain ? 'plainchase' : far ? 'farchase' : 'fightchase'}_${kind}.json`, JSON.stringify(rows));
