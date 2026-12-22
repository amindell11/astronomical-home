// E9b. KILL RULE, fixed before the run: a ghost (goes for whoever is not looking at you, stays out of the others' view) must pay less damage per kill than its sham, and that saving must grow against 'own'/'gaze' compared with today's rules. 95% paired bootstrap interval includes 0 -> being foolable is worth nothing in a fight.
// sham = the same pilot reading the WRONG ship's nose: same hiding, same switching, same guns.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { DT, createWorld, step, over, foes, makePlanner, safety, rocksNear, dist, lead, headingOf, aimYaw, wrap, clearLine, clamp, perceive } from '../../petri/core.mjs';
import doubt, { inView } from '../brains/doubt.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean } from './lib.mjs';
const sneak = shift => () => { const plan = makePlanner({ samples: 40 }), away = new Map(); let out = { thrust: 0, strafe: 0 }, T = null; return { act(w, h) { const all = foes(w); if (!all.length) return;
  if (w.tick % 5 === 0) for (const f of all) away.set(f.id, clearLine(w, f, h) && inView(w, f, h) ? 0 : (away.get(f.id) ?? 0) + 0.1);
  const read = i => away.get(all[(i + shift) % all.length].id) ?? 0;
  if (w.tick % 25 === 0 || !T?.alive) { let b = 1e9; all.forEach((f, i) => { const v = dist(f, h) - 14 * Math.min(2, read(i)) - (f === T ? 5 : 0); if (v < b) { b = v; T = f; } }); }
  const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
  if (w.tick % 5 === 0) { const rocks = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k, t) => { let c = 1.2 * ((Math.hypot(q.x - T.x - T.vx * t, q.y - T.y - T.vy * t) - 13) / 8) ** 2;
      for (const f of all) { const fx = f.x + f.vx * t, fy = f.y + f.vy * t, dx = fx - q.x, dy = fy - q.y, LL = dx * dx + dy * dy || 1; if (LL > 100 && Math.abs(wrap(headingOf(-dx, -dy) - f.yaw)) > Math.PI / 3) continue; let hid = false; for (const r of rocks) { const u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1); if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) { hid = true; break; } } if (!hid) c += f === T ? 0.6 : 1.2; }
      return c + safety(q, k, h, rocks, []); }, q => headingOf(T.x - q.x, T.y - q.y)); }
  h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head); h.cmd.fire = !g.locked && (g.kind !== 'heat' || g.heatNow < 85) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T); } }; };
export const ghost = sneak(0), sham = sneak(1);
if (process.argv[1].endsWith('e9b_doubt.mjs')) { const [faction = 'veil', seeds = 48, density = 0.5, base = 3000] = process.argv.slice(2), N = +seeds, P = { circle: PLAYERS.circle, kite: PLAYERS.kite, ghost, sham };
const RULES = [['pool', 'round'], ['pool', 'ahead'], ['own', 'round'], ['own', 'ahead'], ['gaze', 'ahead']], R = {};
for (const [share, eyes] of RULES) for (const p in P) R[`${share}/${eyes}/${p}`] = Array.from({ length: N }, (_, i) => { const w = createWorld({ seed: +base + i, density: +density, team: { faction, minions: 3, rivals: 1 } }), b = doubt(faction, { share, eyes }), bot = P[p](i); let back = 0, seenDealt = 0, open = 0, spells = 0, e0 = 0; const run = new Map();
  while (w.t < 90 && !over(w)) { bot.act(w, w.hero); b.act(w, foes(w)); const age = new Map(foes(w).map(s => [s.id, perceive(w, s).age])); step(w);
    for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e === 'hit' && e.by === 0) { seenDealt += e.dmg; if ((age.get(e.id) ?? 0) > 1) back += e.dmg; } }
    if (w.tick % 5 === 0) for (const s of foes(w)) { const o = dist(s, w.hero) < 28 && clearLine(w, s, w.hero) && Math.abs(wrap(headingOf(w.hero.x - s.x, w.hero.y - s.y) - s.yaw)) > Math.PI / 2 && perceive(w, s).age > 1, r = o ? (run.get(s.id) ?? 0) + 0.1 : 0; if (o) open += 0.1; if (o && r >= 0.5 && r < 0.6) spells++; run.set(s.id, r); } }
  return { taken: w.hero.taken, kills: w.ships.filter(s => s.side === 1 && !s.alive).length, won: w.hero.alive && over(w), t: w.t, back, dealt: seenDealt, open, spells, knows: mean(b.log.knows) }; });
const sum = (a, k) => a.reduce((s, r) => s + r[k], 0), tpk = (k, ix) => { let t = 0, n = 0; for (const i of ix) { t += R[k][i].taken; n += R[k][i].kills; } return Math.log((t + 1) / (n + 0.5)); };
console.log(`${faction} density ${density} seeds ${base}..${+base + N - 1}. dmg taken per kill | win% | min to finish | openings/min (>=0.5 s: clear shot at a back that has not seen you for 1 s) | share of your damage into ships that did not know | share of ships that saw you in the last 1 s`);
for (const [s, e] of RULES) console.log(`${s}/${e}`.padEnd(11), Object.keys(P).map(p => { const a = R[`${s}/${e}/${p}`]; return `${p} ${(sum(a, 'taken') / sum(a, 'kills')).toFixed(0).padStart(4)} ${(100 * a.filter(r => r.won).length / N).toFixed(0).padStart(3)}% ${(sum(a, 't') / N / 60).toFixed(2)}m ${(sum(a, 'spells') / sum(a, 't') * 60).toFixed(1).padStart(4)}/min ${(100 * sum(a, 'back') / sum(a, 'dealt')).toFixed(0).padStart(2)}% know ${(100 * mean(a.map(r => r.knows))).toFixed(0)}%`; }).join('  | '));
let sd = 12345; const rnd = () => (sd = (sd * 1103515245 + 12345) % 2147483648) / 2147483648, all = [...Array(N).keys()], prem = (r, ix) => tpk(`${r}/sham`, ix) - tpk(`${r}/ghost`, ix), ci = f => { const v = Array.from({ length: 2000 }, () => f(all.map(() => Math.floor(rnd() * N)))).sort((a, b) => a - b); return `${f(all).toFixed(2)} [${v[50].toFixed(2)}, ${v[1949].toFixed(2)}]`; };
for (const [s, e] of RULES) { const r = `${s}/${e}`; console.log(r.padEnd(11), 'ghost saves vs sham (log)', ci(ix => prem(r, ix)), ' more than under today', ci(ix => prem(r, ix) - prem('pool/round', ix)), ' ghost vs circle', ci(ix => tpk(`${r}/circle`, ix) - tpk(`${r}/ghost`, ix))); } }
