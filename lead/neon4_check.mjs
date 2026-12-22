// Repeat Neon's round 4 on unused maps with the missing controls. node neon4_check.mjs race <arm> <player> <N> <seed0> | endless <arm> <player> <N> <seed0>
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import fs from 'node:fs'; import { createWorld, step, foes, dist } from '../petri/core.mjs'; import { reinforce } from '../petri/more.mjs';
import trophyHull from '../neon/brains/trophy_hull.mjs'; import scrapWeld from '../neon/brains/scrap_weld.mjs'; import { getR4Player } from '../neon/r4_harness.mjs';
const [mode, arm, who, N, s0] = [process.argv[2], process.argv[3], process.argv[4], +process.argv[5], +process.argv[6]], rows = [];
const mk = { race: () => trophyHull('trophy_race'), race_weakgun: () => trophyHull('trophy_race', { trophyGun: 'LightRippers' }), weld: () => scrapWeld('weld'), combat: () => scrapWeld('combat_only'), weld_home: () => scrapWeld('weld_home') }[arm];
for (let seed = s0; seed < s0 + N; seed++) { const w = createWorld({ seed, density: .35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } }), b = mk(), p = getR4Player(who, b), more = mode === 'endless' ? reinforce(w, 'shoal') : null, T = more ? 180 : 90; let w1 = null, w3 = null;
  while (w.t < T && w.hero.alive && (more || foes(w).length)) { more?.(); p.act(w, w.hero); b.act(w, foes(w)); step(w); if (w.tick % 10 === 0) for (const s of foes(w)) { const n = s.welds?.length ?? 0; if (n && w1 === null) w1 = w.t; if (n >= 3 && w3 === null) w3 = w.t; } }
  rows.push([seed, !w.hero.alive ? 0 : foes(w).length && !more ? 2 : 1, +w.t.toFixed(1), +w.hero.taken.toFixed(0), w1, w3, b.stats?.().trophyWeldedInRace ? 1 : 0]); }
fs.writeFileSync(`neon4/${mode}_${arm}_${who}_${s0}.json`, JSON.stringify(rows)); const pc = f => Math.round(100 * rows.filter(f).length / N);
console.log(mode, arm.padEnd(13), who.padEnd(13), mode === 'race' ? `clears ${pc(r => r[1] === 1)}% dies ${pc(r => r[1] === 0)}% unfinished ${pc(r => r[1] === 2)}% they got your wreck ${pc(r => r[6])}%` : `three-hull ship by 90 s ${pc(r => r[5] !== null && r[5] <= 90)}% by 180 s ${pc(r => r[5] !== null)}%, player alive at 180 s ${pc(r => r[1] === 1)}%`);
