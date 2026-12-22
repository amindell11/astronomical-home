// E9f. Follow-up to something I noticed in E9b and did not predict: with eyes that only look ahead, pilots who manoeuvre did better against Bastion and the circler did not.
// FIXED BEFORE THE RUN, fresh seeds 7000+: manoeuvre pay = log(damage per kill, circle) - log(damage per kill, ghost and sham pooled). Claim: it rises from live/round to own/ahead for Bastion. 95% paired bootstrap includes 0 -> it was noise, drop it.
// own/round is the control that separates the eyes from the lost 3 s of truth. Expected order if turning speed is the cause: Bastion > Shoal, Veil.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, fight } from '../../petri/core.mjs';
import doubt from '../brains/doubt.mjs';
import { ghost, sham } from './e9b_doubt.mjs';
import { PLAYERS } from './bots2.mjs';
const [faction = 'bastion', seeds = 96, density = 0.5, base = 7000] = process.argv.slice(2), N = +seeds, P = { circle: PLAYERS.circle, slash: PLAYERS.slash, ghost, sham }, RULES = [['live', 'round'], ['own', 'round'], ['own', 'ahead']], R = {};
for (const [share, eyes] of RULES) for (const p in P) R[`${share}/${eyes}/${p}`] = Array.from({ length: N }, (_, i) => fight({ world: createWorld({ seed: +base + i, density: +density, team: { faction, minions: 3, rivals: 1 } }), brain: doubt(faction, { share, eyes }), bot: P[p](i), seconds: 90 }));
const all = [...Array(N).keys()], dpk = (r, ps, ix) => { let t = 0, k = 0; for (const p of ps) for (const i of ix) { t += R[`${r}/${p}`][i].taken; k += R[`${r}/${p}`][i].kills; } return Math.log((t + 1) / (k + 0.5)); };
let sd = 777; const rnd = () => (sd = (sd * 1103515245 + 12345) % 2147483648) / 2147483648, ci = f => { const v = Array.from({ length: 4000 }, () => f(all.map(() => Math.floor(rnd() * N)))).sort((a, b) => a - b); return `${f(all).toFixed(2)} [${v[100].toFixed(2)}, ${v[3899].toFixed(2)}]`; };
console.log(`${faction} density ${density} seeds ${base}..${+base + N - 1}: damage taken per kill, win%`);
for (const [s, e] of RULES) console.log(`${s}/${e}`.padEnd(11), Object.keys(P).map(p => `${p} ${Math.exp(dpk(`${s}/${e}`, [p], all)).toFixed(0).padStart(4)} ${(100 * R[`${s}/${e}/${p}`].filter(r => r.won).length / N).toFixed(0).padStart(3)}%`).join('  | '));
const pay = (r, ix) => dpk(r, ['circle'], ix) - dpk(r, ['ghost', 'sham'], ix);
for (const [s, e] of RULES) console.log(`${s}/${e}`.padEnd(11), 'manoeuvre pay', ci(ix => pay(`${s}/${e}`, ix)), ' change from live/round', ci(ix => pay(`${s}/${e}`, ix) - pay('live/round', ix)), ' slash alone, change', ci(ix => (dpk(`${s}/${e}`, ['circle'], ix) - dpk(`${s}/${e}`, ['slash'], ix)) - (dpk('live/round', ['circle'], ix) - dpk('live/round', ['slash'], ix))));
