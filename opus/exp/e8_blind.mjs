// E8. Does the game ever leave an enemy not knowing? Share of time blind, by ship and for the whole group, with eyes all round or only ahead.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { DT, createWorld, step, foes, clearLine, dist, headingOf, wrap } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean } from './lib.mjs';
const N = 6;
for (const density of [0.35, 0.7]) for (const f of ['shoal', 'veil']) for (const b of ['circle', 'cover', 'kite', 'slash']) {
  const V = { rocks: { ship: [], all: [], spells: [] }, cone: { ship: [], all: [], spells: [] } };
  for (let i = 0; i < N; i++) { const w = createWorld({ seed: 60 + i, density, team: { faction: f, minions: 3, rivals: 1 } }); for (const s of w.ships) { s.d = { ...s.d, hull: 1e9, shield: 0 }; s.hull = 1e9; }
    const bot = PLAYERS[b](i), br = today(f), run = { rocks: 0, cone: 0 };
    while (w.t < 60) { bot.act(w, w.hero); br.act(w, foes(w)); step(w); if (w.tick % 5 || w.t < 6) continue; const T = foes(w), los = T.map(s => dist(s, w.hero) < 70 && clearLine(w, s, w.hero)), eye = T.map((s, j) => los[j] && (dist(s, w.hero) < 10 || Math.abs(wrap(headingOf(w.hero.x - s.x, w.hero.y - s.y) - s.yaw)) < Math.PI / 3));
      for (const [k, a] of [['rocks', los], ['cone', eye]]) { a.forEach(v => V[k].ship.push(v ? 0 : 1)); const blind = a.every(v => !v); V[k].all.push(blind ? 1 : 0); if (blind) run[k] += 0.1; else { if (run[k] > 0) V[k].spells.push(run[k]); run[k] = 0; } } } }
  console.log(`density ${density} ${f.padEnd(6)} ${b.padEnd(7)}`, Object.entries(V).map(([k, v]) => `${k}: a ship is blind ${(100 * mean(v.ship)).toFixed(0)}% | whole group ${(100 * mean(v.all)).toFixed(1)}%, spells over 1 s per min ${(v.spells.filter(x => x > 1).length / N / 0.9).toFixed(1)}`).join('    ')); }
