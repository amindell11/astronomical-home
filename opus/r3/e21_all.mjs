// E21 and E22 in one set, on the same maps. node e21_all.mjs <seeds> <base> <tag>. Held out: 521001..521064. Brain and pilots frozen before the run (dev seeds 520001..520426).
// A squad of three at work, two more every 16 s up to five alive. Ordinary hull, gun at 35%, keys 300 ms late, 150 s. PRIMARY: got the job done and got out alive.
// KILL RULES, written before the run, 95% intervals over maps:
//  1. Cut your engines: (cold - twitch) under veil above 0, AND bigger than under today.
//  2. Read their noses: (cold - misread) under veil above 0.
//  3. Waste a missile: lure when they notice it minus the same pilot when they can't, above 0.
//  4. Different answer: the best pilot under today is not the best under veil, and beats/loses to it by more than chance in both.
//  5. Where squads land: lure under 'worst' minus under 'you' above 0, or the arrival rule does nothing here. (It did nothing in dev: 78 and 78.)
import { appendFileSync, writeFileSync } from 'node:fs'; import { run } from './e21_job.mjs';
export const ARMS = [['veil', 'loud'], ['veil', 'armed'], ['veil', 'cold'], ['veil', 'twitch'], ['veil', 'misread'], ['veil', 'lure'], ['veil', 'lure', { deaf: ['flare'] }], ['veil', 'loudlure'], ['veil', 'lure', { onYou: true }], ['today', 'loud'], ['today', 'armed'], ['today', 'cold'], ['today', 'twitch'], ['today', 'lure']];
const [seeds = 6, base = 520401, tag = 'dev'] = process.argv.slice(2), f = `e21_${tag}_${base}.jsonl`; writeFileSync(f, '');
for (let i = 0; i < +seeds; i++) for (const [world, pilot, o] of ARMS) appendFileSync(f, JSON.stringify(run(+base + i, world, pilot, o)) + '\n');
