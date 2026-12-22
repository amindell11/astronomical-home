// E22. Give them something better to look at. lure: the cold pilot, plus the game's own missile fired at nobody, off to the side, whenever a nose is on it. cold: the same pilot without. loudlure and loud: the pair that burns whenever it likes.
// Worlds: veil, and the same crew that can't notice a missile ('deaf').
// KILL RULE, written before the run: out alive with the lure when they notice it, minus the same pilot and lure when they can't. 95% interval above 0, or a decoy isn't a way past.
import { appendFileSync, writeFileSync } from 'node:fs'; import { run } from './e21_job.mjs';
const [seeds = 12, base = 520201, tag = 'dev'] = process.argv.slice(2), f = `e22_${tag}_${base}.jsonl`; writeFileSync(f, '');
for (let i = 0; i < +seeds; i++) { for (const deaf of [[], ['flare']]) for (const pilot of ['lure', 'loudlure']) appendFileSync(f, JSON.stringify(run(+base + i, 'veil', pilot, { deaf })) + '\n'); for (const pilot of ['cold', 'loud']) appendFileSync(f, JSON.stringify(run(+base + i, 'veil', pilot)) + '\n'); }
