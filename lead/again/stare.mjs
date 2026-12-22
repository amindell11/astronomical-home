import { point } from '../../astra/r6/point.mjs';
const [, , base, count] = process.argv;
const arms = { usual: {}, priced: { lifetime: 'flight' }, backwards: { lifetime: 'flight', wrong: true }, away: { lifetime: 'flight', away: true } };
for (let s = +base; s < +base + +count; s++) for (const [v, c] of Object.entries(arms)) for (const hold of [2.5, 5]) console.log(JSON.stringify({ v, hold, ...point(s, { range: 24, hold, seconds: hold === 5 ? 20 : 14, ...c }) }));
