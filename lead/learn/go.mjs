import { appendFileSync, writeFileSync } from 'node:fs';
import { run, WAYS, BASE, CREWS } from '../../opus/r5/passes.mjs';
import veil from '../../opus/brains/veil5.mjs';
WAYS.q1 = { turn: Math.PI / 2 }; WAYS.q3 = { turn: 3 * Math.PI / 2 };
const PLANS = { same: ['same', 'same', 'same', 'same'], door: ['same', 'same', 'same', 'door'], fresh: ['same', 'q1', 'door', 'q3'] };
const [base, n, tag = 'score', crews = 'plain,firm,wrong,twitchy'] = process.argv.slice(2), F = `${tag}_${base}.jsonl`; writeFileSync(F, '');
for (let i = 0; i < +n; i++) for (const c of crews.split(',')) for (const p in PLANS)
  for (const r of run(+base + i, PLANS[p], () => veil('veil', { ...BASE, ...CREWS[c] }))) appendFileSync(F, JSON.stringify({ who: c, plan: p, ...r }) + '\n');
console.log('done', base);
