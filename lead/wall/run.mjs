import { job } from '../../astra/r6/job.mjs';
const [, , base, count] = process.argv;
const G = { old: { lifetime: false }, new: { lifetime: 'flight' }, wrong: { lifetime: 'flight', reversePrice: true } };
for (let s = +base; s < +base + +count; s++) for (const hands of ['typical', 'best10']) for (const [r, p] of [['straight', { pilot: 'straight' }], ['around', { pilot: 'around', edge: 15 }]]) for (const [g, c] of Object.entries(G)) { const x = job(s, { hands, ...p, ...c }); console.log(JSON.stringify({ g, r, hands, ...x })); }
