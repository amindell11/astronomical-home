// The lead scores Wonder's frozen pilot on maps Wonder never touched. node run.mjs <n> <base>
import fs from 'node:fs'; import { fly } from '../../wonder/table14.mjs';
const [n, base] = process.argv.slice(2).map(Number), out = `table/break_${base}.jsonl`; fs.writeFileSync(out, '');
for (let i = 0; i < n; i++) for (const f of ['bastion', 'shoal', 'veil']) for (const p of ['frozen14', 'widenose', 'noseaway', 'throw', 'missile', 'behind']) fs.appendFileSync(out, JSON.stringify(fly(base + i, f, 'new', p)) + '\n');
