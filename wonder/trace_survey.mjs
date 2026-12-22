// Diagnostic: does dmgQ engage in veil-day survey variant while behind shoots?
import { run } from '../opus/r4/why.mjs';
import ordinary from './brains/ordinary.mjs';
for (const variant of [false, true]) {
  const samples = [];
  const r = run(640001, 'veil', 'today', 'as is', { brain: () => ordinary('veil-day', { mind: true, survey: variant }), each: (S, b) => { if (S.w.tick % 50 === 0) samples.push([+S.w.t.toFixed(0), 'shotLost', +(b.state.shotLost ?? 0).toFixed(2), 'sinceShot', +(S.w.t - (b.state.lastShotT ?? -99)).toFixed(1), 'foes', S.w.ships.filter(s => s.side === 1 && s.alive).length]); } });
  console.log('survey', variant, r.ok, 'hits', r.hits, 'kills', r.kills);
  console.log(samples.filter((_, i) => i % 4 === 0).map(s => s.join(' ')).join(' | '));
}
