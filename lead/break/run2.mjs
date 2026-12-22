// The same question on the FROZEN table (middle stop 10 u, Shoal without helpers' goodwill). run.mjs used Wonder's copy, made from an older, easier table. node run2.mjs <n> <base>
import fs from 'node:fs'; import { fly, PILOTS } from '../table.mjs'; import { PILOTS as W } from '../../wonder/table14.mjs';
PILOTS.frozen14 = W.frozen14; PILOTS.widenose = W.widenose;
const [n, base] = process.argv.slice(2).map(Number), out = `table/break2_${base}.jsonl`; fs.writeFileSync(out, '');
for (let i = 0; i < n; i++) for (const [f, P] of [['bastion', ['frozen14', 'widenose', 'noseaway', 'throw', 'burn']], ['shoal', ['frozen14', 'widenose', 'noseaway', 'throw', 'burn']], ['veil', ['frozen14', 'missile']]]) for (const p of P) fs.appendFileSync(out, JSON.stringify(fly(base + i, f, 'new', p)) + '\n');
