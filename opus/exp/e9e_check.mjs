// E9e. Is the "wrong together" detector alive? Make the hero vanish (cloak) 3 s in, slip away sideways, and count. It must fire here, and stay quiet under 'live' for the 3 s of free truth.
import { createWorld, step, foes, dist, headingOf, wrap, perceive } from '../../petri/core.mjs';
import doubt from '../brains/doubt.mjs';
for (const [share, eyes] of [['live', 'round'], ['own', 'round'], ['own', 'ahead'], ['gaze', 'ahead']]) { const on = [0, 0, 0], first = [], max = []; const N = 12;
  for (let i = 0; i < N; i++) { const w = createWorld({ seed: 70 + i, density: 0.35, team: { faction: 'veil', minions: 3, rivals: 1 } }), b = doubt('veil', { share, eyes }), h = w.hero; h.hull = 1e9; let run = 0, best = 0, f = null, any = 0;
    while (w.t < 14) { if (w.t > 6) h.cloaked = true; h.cmd = { thrust: w.t > 6 ? 1 : 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); step(w); if (w.t < 6 || w.tick % 5) continue;
      const F = foes(w).filter(s => dist(s, h) < 50).map(s => ({ p: perceive(w, s), off: Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) > Math.PI / 3 })).filter(o => o.off && Math.hypot(o.p.x - h.x, o.p.y - h.y) > 10), t = F.some((a, j) => F.some((c, k) => k > j && Math.hypot(a.p.x - c.p.x, a.p.y - c.p.y) < 8));
      run = t ? run + 0.1 : 0; if (t && f === null) f = w.t - 6; best = Math.max(best, run); }
    max.push(best); if (f !== null) first.push(f); }
  console.log(`${share}/${eyes}`.padEnd(11), `fired for 1 s in ${max.filter(x => x >= 1).length}/${N} runs, longest ${Math.max(...max).toFixed(1)} s, first after ${first.length ? (first.sort((a, b) => a - b)[first.length >> 1]).toFixed(1) : '-'} s (median)`); }
