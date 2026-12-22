// E34. Does "a look only counts if I live to finish it" change anything for people-like hands? Lead's scene, the 26 u pilot, the game's own gun, the same maps as E30's '+' arms (531001..531032).
// RULE, before running: it's an answer if best10+ gets out at least 20 points less often than against the Veil as it is, interval clear of 0, and less often than against 'wrong' (the same crew reading your nose back to front).
import { appendFileSync, writeFileSync } from 'node:fs'; import veil from '../brains/veil4.mjs'; import { run } from './why.mjs';
const [N = 32, base = 531001] = process.argv.slice(2), F = `e34_held_${base}.jsonl`; writeFileSync(F, '');
for (let i = 0; i < +N; i++) for (const last of [true, 'wrong']) for (const p of ['best10+', 'typical+']) appendFileSync(F, JSON.stringify({ last: String(last), ...run(+base + i, 'veil', 'new', p, { brain: () => veil('veil', { last, dodge: false }) }) }) + '\n');
