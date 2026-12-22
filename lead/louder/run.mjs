// The lead's repeat of Opus's e24 on fresh maps: three Shoal on your tail, cut engines in the middle of the Veil's patch. node run.mjs <n> <base>
import fs from 'node:fs'; import { chase } from '../../opus/r3/e24_louder.mjs';
const [n, base] = process.argv.slice(2).map(Number), out = `l_${base}.jsonl`; fs.writeFileSync(out, '');
for (let i = 0; i < n; i++) for (const world of ['veil', 'deaf', 'none']) fs.appendFileSync(out, JSON.stringify(chase(base + i, world, 'cold')) + '\n');
