// E4a. Does courage have authority? Same objective, fixed fear: value of my hull against his.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, fight } from '../../petri/core.mjs';
import lever from '../brains/lever.mjs';
import { PLAYERS } from './bots2.mjs';
import { mean, sem } from './lib.mjs';
const [faction = 'shoal', seeds = 10, bots = 'circle,rush,kite,cover,slash,mix'] = process.argv.slice(2), N = +seeds;
for (const fear of [0, 0.5, 2, 8, 30]) console.log(faction, 'fear', String(fear).padEnd(4), bots.split(',').map(b => { const R = Array.from({ length: N }, (_, i) => fight({ world: createWorld({ seed: 700 + i, team: { faction, minions: 3, rivals: 1 } }), brain: lever(faction, { belief: 'line', fear }), bot: PLAYERS[b](i), seconds: 60 })), t = R.map(r => r.taken / r.t * 60), k = R.map(r => r.kills / r.t * 60); return `${b} ${(100 * R.filter(r => r.died).length / N).toFixed(0).padStart(3)}% ${mean(t).toFixed(0).padStart(4)} k${mean(k).toFixed(1)}`; }).join('  '));
