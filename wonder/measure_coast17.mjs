// Must-not-break: coasting/missile pilots through the table job vs parent veil and habit copy.
// PETRI env for new rules is set by the caller (bump game / heals all / wrecks soft).
import { run } from '../opus/r4/why.mjs';
import { PILOTS } from '../lead/table.mjs';
import veilOrig from '../opus/brains/veil.mjs';
import veilHabit from './veil_habit.mjs';
const [N = 16, seed0 = 690901] = process.argv.slice(2).map(Number);
for (const [name, mk] of [['parent', () => veilOrig('veil', {})], ['habit', () => veilHabit('veil', { habitTau: 1.2 })]]) {
  for (const p of ['coast', 'missile']) {
    let ok = 0, dead = 0, taken = 0;
    for (let i = 0; i < N; i++) { const r = run(seed0 + i, 'veil', 'new', 'p:' + p, { brain: () => mk(), pilot: S => PILOTS[p](S) }); ok += r.ok; dead += r.dead; taken += r.taken; }
    console.log(name.padEnd(7), p.padEnd(8), `ok ${ok}/${N}`, 'dead', dead, 'meanTaken', Math.round(taken / N));
  }
}
