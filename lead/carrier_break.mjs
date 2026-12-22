// Trying to break Astra's carrier. node carrier_break.mjs <label> <N> <seed0> '<options>'
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import fs from 'node:fs'; import { test } from '../astra/r3/test.mjs';
const [label, N, s0, raw] = [process.argv[2], +process.argv[3], +process.argv[4], process.argv[5] ?? '{}'], o = JSON.parse(raw);
const base = { band: 1.2, diag: true, approach: 19, dash: 'body', leave: .3, m: 215, bearingError: 5, spread: 1.3, jitter: 6, after: 60 }, rows = [];
for (let i = 0; i < N; i++) for (const sign of o.sign === 0 ? [0] : [1, -1]) { let r; try { r = test(s0 + i, { ...base, ...o, sign }); } catch (e) { continue; }
  rows.push({ seed: s0 + i, sign, y: r.y, early: r.earlyY, flip: r.flip, died: r.died, t: r.t, shove: r.shoveCoast, bumps: r.heroBumps, turn: r.a, kills: r.kills }); }
fs.writeFileSync(`carrier/${label}.json`, JSON.stringify(rows)); const R = 11.4, n = rows.length, m = f => rows.reduce((a, r) => a + f(r), 0) / n, pc = f => Math.round(100 * m(r => +f(r)));
const quarter = r => Math.round(r.turn / (Math.PI / 2));
console.log(label.padEnd(26), o.sign === 0 ? `carrier ended turned ${pc(r => quarter(r) !== 0)}% of ${n}, quarter changes per fight ${m(r => r.flip).toFixed(2)}` : `plate ends ${m(r => r.y * r.sign).toFixed(1)} of ${R} your way, one quarter your way ${pc(r => quarter(r) === r.sign)}%, unmoved ${pc(r => quarter(r) === 0)}%, touched it ${pc(r => r.bumps > 0)}%`, `died ${pc(r => r.died)}% at ${m(r => r.t).toFixed(0)} s, kills ${m(r => r.kills).toFixed(1)}`);
