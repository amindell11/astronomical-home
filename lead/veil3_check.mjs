// Repeat and attack Opus's Veil. node veil3_check.mjs <N> <seed0>
import fs from 'node:fs'; import { run } from '../opus/r3/e21_job.mjs';
const [N, s0] = [+process.argv[2], +process.argv[3]], f = `veil3/${s0}.jsonl`; fs.writeFileSync(f, '');
const ARMS = [['veil', 'loud'], ['veil', 'cold'], ['veil', 'lure'], ['veil', 'lure', { deaf: ['flare'] }], ['veil', 'armed'], ['veil', 'slip3'], ['veil', 'lure', { per: 3, tag: '-four' }], ['today', 'loud'], ['today', 'armed'], ['today', 'lure']];
for (let i = 0; i < N; i++) for (const [w, p, o] of ARMS) fs.appendFileSync(f, JSON.stringify(run(s0 + i, w, p, o)) + '\n');
