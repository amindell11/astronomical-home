// E9. Same ships, same cost, same aim. Only who can tell whom changes. Does it matter, and can a player use it?
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, fight, makePlanner, safety, rocksNear, foes, dist, lead, headingOf, aimYaw, wrap, clearLine, clamp } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import { word } from '../brains/word.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean, sem } from './lib.mjs';
/** Hunts whichever ship has gone longest without seeing it, and keeps rock between itself and the others. It never reads their minds, only who has a line to it. */
export const ghost = () => { const plan = makePlanner({ samples: 40 }), lost = new Map(); let out = { thrust: 0, strafe: 0 }, T = null; return { act(w, h) { const all = foes(w); if (!all.length) return; for (const f of all) if (w.tick % 5 === 0) lost.set(f.id, clearLine(w, f, h) ? 0 : (lost.get(f.id) ?? 0) + 0.1);
  if (w.tick % 25 === 0 || !T?.alive) T = all.reduce((b, f) => { const v = dist(f, h) - 12 * Math.min(2, lost.get(f.id) ?? 0); return !b || v < b.v ? { f, v } : b; }, null).f;
  const g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
  if (w.tick % 5 === 0) { const rocks = rocksNear(w, h, 40); out = plan.solve(w, h, (q, k, t) => { let c = 1.2 * ((Math.hypot(q.x - T.x - T.vx * t, q.y - T.y - T.vy * t) - 13) / 8) ** 2; for (const f of all) if (f !== T) { let hid = false; const dx = f.x + f.vx * t - q.x, dy = f.y + f.vy * t - q.y, LL = dx * dx + dy * dy || 1; for (const r of rocks) { const u = clamp(((r.x - q.x) * dx + (r.y - q.y) * dy) / LL, 0, 1); if (Math.hypot(q.x + dx * u - r.x, q.y + dy * u - r.y) < r.r) { hid = true; break; } } if (!hid) c += 1.2; } return c + safety(q, k, h, rocks, []); }, q => headingOf(T.x - q.x, T.y - q.y)); }
  h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head); h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 85) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T); } }; };
const ALL = { ...PLAYERS, ghost };
if (process.argv[1].endsWith('e9_word.mjs')) { const [faction = 'veil', seeds = 16, density = 0.5, players = 'circle,cover,kite,ghost', hows = 'pool,none,earshot,captain'] = process.argv.slice(2), N = +seeds;
console.log(faction, 'density', density, ' win% | taken/min ± sem | share of ships wrong by > 6 u | share of time two ships disagree by > 8 u');
for (const how of hows.split(',')) console.log(how.padEnd(8), players.split(',').map(p => { const E = [], S = [], R = Array.from({ length: N }, (_, i) => { const b = word(today(faction), how), r = fight({ world: createWorld({ seed: 1500 + i, density: +density, team: { faction, minions: 3, rivals: 1 } }), brain: b, bot: ALL[p](i), seconds: 90 }); E.push(...b.err); S.push(...b.split); return r; }), t = R.map(r => r.taken / r.t * 60);
  return `${p} ${(100 * R.filter(r => r.won).length / N).toFixed(0).padStart(3)}% ${mean(t).toFixed(0).padStart(4)}±${sem(t).toFixed(0).padEnd(3)} wrong ${(100 * mean(E)).toFixed(0)}% split ${(100 * mean(S)).toFixed(0)}%`; }).join('   ')); }
