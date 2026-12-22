// E6. Same circling flight, four trigger rhythms. Does timing you pay, does it need the right moments, and can you sell them a false one?
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, fight } from '../../petri/core.mjs';
import tempo from '../brains/tempo.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean, sem } from './lib.mjs';
const [faction = 'shoal', seeds = 16, players = 'mash,steady,fitful,bluff', knows = 'none,cheat,rhythm,shifted', extra = '{}'] = process.argv.slice(2), N = +seeds, X = JSON.parse(extra);
const world = i => createWorld({ seed: 1000 + i, team: { faction, minions: 3, rivals: 1 } });
const PL = players.split(','), yokes = {}; for (const p of PL) if (knows.includes('shifted')) yokes[p] = Array.from({ length: N }, (_, i) => { const b = tempo(faction, { ...X, know: 'rhythm' }); fight({ world: world(i + 300), brain: b, bot: PLAYERS[p](i + 300), seconds: 60 }); return b.trace; });
console.log(faction, 'win% | damage taken per min ± sem | kills per min | mean distance to nearest while hero gun is out / ready');
for (const k of knows.split(',')) console.log(k.padEnd(8), PL.map(p => { const R = [], D = [[], []];
  for (let i = 0; i < N; i++) { const b = tempo(faction, { ...X, know: k, yoke: yokes[p]?.[i] }), w = world(i), act = b.act; b.act = (w, team) => { act(w, team); if (w.tick % 10 === 0 && w.t > 6 && team.length) D[w.hero.gun.locked ? 0 : 1].push(Math.min(...team.map(s => Math.hypot(s.x - w.hero.x, s.y - w.hero.y)))); }; R.push(fight({ world: w, brain: b, bot: PLAYERS[p](i), seconds: 90 })); }
  const t = R.map(r => r.taken / r.t * 60), q = R.map(r => r.kills / r.t * 60); return `${p} ${(100 * R.filter(r => r.won).length / N).toFixed(0).padStart(3)}% ${mean(t).toFixed(0).padStart(4)}±${sem(t).toFixed(0).padEnd(3)} k${mean(q).toFixed(1)} d${D[0].length ? mean(D[0]).toFixed(0) : '-'}/${mean(D[1]).toFixed(0)}`; }).join('   '));
