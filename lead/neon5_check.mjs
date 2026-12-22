// Attack on Neon's whole Shoal. node neon5_check.mjs <arm> <N> <seed0> <seconds> <pilots,comma>
import fs from 'node:fs'; import { createWorld, step, foes, dist, dash } from '../petri/core.mjs'; import today from '../petri/brains/today.mjs';
import shoal from '../neon/brains/shoal.mjs'; import ablate from './neon5/shoal_ablate.mjs'; import weld from '../neon/brains/scrap_weld.mjs'; import { getR5Player, flyTo } from '../neon/r5_harness.mjs';
const [arm, N, s0, dur, ps] = [process.argv[2], +process.argv[3], +process.argv[4], +process.argv[5], process.argv[6].split(',')];
const mk = { shoal: () => shoal('shoal'), nohelp: () => ablate('shoal', { noHelp: true }), today: () => today('shoal'), trophy: () => shoal('shoal_trophy') }[arm];
// A person has no harpoon: ram the wreck away from the pile, then leave it and go. `punt_keep` keeps shoving it.
const punt = keep => b => { let done = false; return { act(w, h) { const st = b.stats?.(), P = st?.pile; if (!P) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; } const a = Math.atan2(P.y, P.x), ax = P.x - Math.cos(a) * 145, ay = P.y - Math.sin(a) * 145;
  const c = st.hulls.filter(x => x.alive && !x.armed && !w.tethers.some(r => r.b === x)).sort((p, q) => dist(h, p) - dist(h, q))[0]; if (done || !c || w.t > 24) return flyTo(w, h, ax, ay, 22); if (!keep && dist(c, P) > P.r + 24 && c.lastHeroPushT != null) { done = true; if (h.dash <= 0) dash(w, h, ax - h.x, ay - h.y); return flyTo(w, h, ax, ay, 22); }
  const dx = c.x - P.x, dy = c.y - P.y, d = Math.hypot(dx, dy) || 1, al = ((c.x - h.x) * dx + (c.y - h.y) * dy) / ((dist(h, c) || 1) * d); if (al > .85 && dist(h, c) < 11) flyTo(w, h, c.x + dx / d * 4, c.y + dy / d * 4, 18); else flyTo(w, h, c.x - dx / d * 4.5, c.y - dy / d * 4.5, 16); } }; };
const pil = { punt_leave: punt(false), punt_keep: punt(true) };
const f = `neon5/${arm}_${s0}_${dur}.jsonl`; for (const p of ps) for (let i = 0; i < N; i++) { const w = createWorld({ seed: s0 + i, density: .35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } }), b = mk(), h = (pil[p] ?? (x => getR5Player(p, x)))(b); let far = 0, n = 0, d65 = 0;
  while (w.t < dur && w.hero.alive && (foes(w).length || dur <= 45)) { h.act(w, w.hero); b.act(w, foes(w)); step(w); const F = foes(w); if (F.length && w.tick % 10 === 0) { n++; const m = Math.min(...F.map(s => dist(s, w.hero))); if (m > 60) far++; d65 = m; } }
  const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length, left = foes(w).length, st = b.stats?.() ?? {};
  fs.appendFileSync(f, JSON.stringify({ arm, p, seed: s0 + i, alive: w.hero.alive, taken: w.hero.taken, t: w.t, left, kills, gap: left ? d65 : null, far: n ? far / n : 0, banked: st.bankedShips ?? 0 }) + '\n'); }
