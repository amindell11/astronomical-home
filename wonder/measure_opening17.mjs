// Must-not-break: opus opening watch() with parent veil.mjs vs habit copy.
// node measure_opening17.mjs <N> <seed0>
import { watch, PATCH } from '../opus/r4/opening.mjs';
import veilOrig from '../opus/brains/veil.mjs';
import veilHabit from './veil_habit.mjs';
const [N = 24, seed0 = 690501] = process.argv.slice(2).map(Number);
for (const [name, mk] of [['parent', () => veilOrig('veil', { patch: PATCH })], ['habit', () => veilHabit('veil', { patch: PATCH })], ['habitOff', () => veilHabit('veil', { patch: PATCH, habit: false })]]) {
  const R = Array.from({ length: N }, (_, i) => watch(seed0 + i, mk));
  const ok = R.filter(r => r.hull !== null && r.scout !== null && r.hull <= 0.3 && r.scout - r.hull >= 0.4 && !r.atYou).length;
  const med = k => { const v = R.map(r => r[k]).filter(x => x !== null).sort((a, b) => a - b); return v.length ? v[v.length >> 1] : null; };
  console.log(name.padEnd(9), `counts ${ok}/${N}`, 'hull', med('hull'), 'scout', med('scout'), 'you', med('you'), 'hitYou', R.filter(r => r.atYou).length, 'scoutDied', R.filter(r => r.died).length);
}
