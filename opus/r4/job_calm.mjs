// E42. The introduction wants a crew that waits for 16 m of doubt before it shoots instead of 4 (meet.mjs). What does that do to the job, and does last 'all' (every gun they've seen counts) still take the good shot apart? Lead's scene, game rules.
// RULES, before running 534001..534032 (32 maps, 95% intervals over maps, out alive with the job done):
//  (a) calm 16 hasn't gone soft if neither best10+ nor typical+ gets out more often against it than against 4, interval not wholly above 0.
//  (b) the quiet way is no worse: quiet5 against 16 minus against 4, interval not wholly below 0. I expect it to get better, since coasting is exactly what they'd leave alone.
//  (c) 'all' does what `last: true` did: best10+ gets out at least 15 points less often against 16 with 'all' than against 16, interval clear of 0.
//  (d) and it's worth handing over if, with 16 and 'all', neither shooting pilot beats quiet5, interval not wholly above 0.
import { appendFileSync, writeFileSync } from 'node:fs'; import veil from '../brains/veil4.mjs'; import { run } from './why.mjs';
const [N = 32, base = 534001, tag = 'held', arms = '4:false,16:false,16:all,16:true,4:all'] = process.argv.slice(2), F = `e42_${tag}_${base}_${arms.replace(/[:,]/g, '')}.jsonl`; if (process.env.PETRI_BUMP !== 'game' || process.env.PETRI_HEALS !== 'all') throw new Error('run this with PETRI_BUMP=game PETRI_HEALS=all'); writeFileSync(F, '');
for (let i = 0; i < +N; i++) for (const a of arms.split(',')) { const [calm, l] = a.split(':'), last = l === 'false' ? false : l === 'true' ? true : l; for (const p of ['best10+', 'typical+', 'quiet5']) appendFileSync(F, JSON.stringify({ calm: +calm, last: l, ...run(+base + i, 'veil', 'new', p, { brain: () => veil('veil', { last, calm: +calm, dodge: false }) }) }) + '\n'); }
