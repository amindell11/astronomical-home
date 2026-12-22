// Attack on Astra's "let go and they finish your crossing". node crossing_break.mjs <N> <seed0> <out> <variants json>
import fs from 'node:fs'; import { passage } from '../astra/r4/passage.mjs';
const [N, s0, out, raw] = [+process.argv[2], +process.argv[3], process.argv[4], process.argv[5]], common = JSON.parse(fs.readFileSync(new URL('../astra/r4/crossing30.json', import.meta.url))).common;
const f = `crossing/${out}.jsonl`; fs.writeFileSync(f, '');
for (const [v, o] of Object.entries(JSON.parse(raw))) for (let i = 0; i < N; i++) { const r = passage(s0 + i, { ...common, ...o }); fs.appendFileSync(f, JSON.stringify({ v, ...r }) + '\n'); }
