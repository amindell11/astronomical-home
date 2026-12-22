// node run.mjs --brain today:shoal --bot circle --seeds 20 [--minions 4 --rivals 1 --density 0.35 --trace out/x.json --seconds 90]
import { createWorld, fight } from './core.mjs';
import { BOTS } from './bots/index.mjs';
import { writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { resolve } from 'node:path';
const a = Object.fromEntries(process.argv.slice(2).join(' ').split('--').filter(Boolean).map(x => { const [k, ...v] = x.trim().split(/\s+/); return [k, v.join(' ') || true]; }));
const [bname, arg = 'shoal'] = String(a.brain ?? 'today:shoal').split(':');
const path = bname.endsWith('.mjs') ? resolve(bname) : new URL(`./brains/${bname}.mjs`, import.meta.url).pathname.replace(/^\/([A-Z]:)/i, '$1');
const make = (await import(pathToFileURL(path).href)).default;
const rows = [], bots = String(a.bot ?? 'circle').split(',');
for (const b of bots) for (let i = 0; i < +(a.seeds ?? 10); i++) {
  const seed = +(a.seed ?? 1) + i, world = createWorld({ seed, density: +(a.density ?? 0.35), heroGun: a.gun ?? 'Lasers', aimLoose: +(a.loose ?? 1.8), team: { faction: a.ships ?? arg, minions: +(a.minions ?? 3), rivals: +(a.rivals ?? 1) } });
  const r = fight({ world, brain: make(arg, a), bot: BOTS[b](), seconds: +(a.seconds ?? 90), trace: a.trace && i === 0 ? 5 : 0 });
  if (a.trace && i === 0) writeFileSync(bots.length > 1 ? String(a.trace).replace('.json', `.${b}.json`) : a.trace, JSON.stringify({ brain: bname + ':' + arg, bot: b, seed, density: world.density, rocks: [...world.cells.values()].flat(), ranks: world.ships.map(s => s.rank), ...r }));
  rows.push({ bot: b, seed, won: r.won, died: r.died, t: r.t, taken: r.taken, dealt: r.dealt, kills: r.kills });
}
for (const b of bots) { const R = rows.filter(r => r.bot === b), m = k => (R.reduce((s, r) => s + r[k], 0) / R.length).toFixed(1); console.log(`${b.padEnd(8)} win ${(100 * R.filter(r => r.won).length / R.length).toFixed(0).padStart(3)}%  died ${(100 * R.filter(r => r.died).length / R.length).toFixed(0).padStart(3)}%  t ${m('t')}s  taken ${m('taken')}  kills ${m('kills')}`); }
if (a.json) writeFileSync(a.json, JSON.stringify(rows));
