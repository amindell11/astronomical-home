// E3. Same objective, same ships, only the belief differs. Does knowing "my flight moves you" pay, and does it need YOUR reflexes?
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { createWorld, fight } from '../../petri/core.mjs';
import { BOTS } from '../../petri/bots/index.mjs';
import today from '../../petri/brains/today.mjs';
import lever from '../brains/lever.mjs';
import { mean, sem } from './lib.mjs';
const [faction = 'shoal', seeds = 12, kinds = 'today,line,hold,book,lever,stranger', bots = 'circle,rush,kite,cover,slash', extra = '{}'] = process.argv.slice(2), X = JSON.parse(extra), N = +seeds;
const world = i => createWorld({ seed: 500 + i, team: { faction, minions: 3, rivals: 1 } });
const books = {}; const bl = bots.split(',');
if (kinds.includes('stranger')) for (const b of bl) { const br = lever(faction, X); fight({ world: world(900), brain: br, bot: BOTS[b](), seconds: 60 }); books[b] = br.book; }
for (const k of kinds.split(',')) { const all = []; const cells = bl.map((b, bi) => {
  const R = Array.from({ length: N }, (_, i) => fight({ world: world(i), brain: k === 'today' ? today(faction) : lever(faction, { ...X, belief: k, ...(k === 'stranger' ? { book: books[bl[(bi + 1 + i % (bl.length - 1)) % bl.length]] } : {}) }), bot: BOTS[b](), seconds: 90 }));
  const won = R.filter(r => r.won).length / N * 100, tpm = R.map(r => r.taken / r.t * 60); all.push(...tpm); return `${b} ${won.toFixed(0).padStart(3)}% ${mean(tpm).toFixed(0).padStart(4)}±${sem(tpm).toFixed(0)}`; });
  console.log(faction, k.padEnd(9), cells.join('   '), '  | all', mean(all).toFixed(0)); }
