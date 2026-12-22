// Does moving on after the last kill still pay once squads also land where you were heading? node arrive_full.mjs <faction> <N> <seed0>
// PASS MARK, written before the run (Bastion, `back`, damage per kill): (stay - move) under `full` minus the same under `today` must be above 0 with its 95% interval.
// If it isn't, the version with the heading fix pays nobody for moving and I withdraw my recommendation of it.
import { appendFileSync, writeFileSync } from 'node:fs'; import { chain } from '../opus/exp/run_chain.mjs'; import { liar } from '../opus/exp/liars.mjs';
const [f, N, s0] = [process.argv[2], +process.argv[3], +process.argv[4]], out = `arrive/${f}_${s0}.jsonl`; writeFileSync(out, '');
const RULES = { today: { rule: 'today' }, seen: { rule: 'seen' }, full: { rule: 'seen', ahead: true } }, WAYS = { stay: {}, back: { when: 'last', way: 'back' }, on: { when: 'last', way: 'on' } };
for (let i = 0; i < N; i++) for (const r in RULES) for (const p in WAYS) { const x = chain({ seed: s0 + i, faction: f, pilot: liar(WAYS[p]), n: 4, ...RULES[r] });
  appendFileSync(out, JSON.stringify({ f, rule: r, way: p, seed: s0 + i, taken: x.taken, hull: x.hull, kills: x.kills, t: x.t, quiet: x.quiet, errs: x.errs.map(Math.round), done: x.finished }) + '\n'); }
