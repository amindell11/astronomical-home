import { runPass } from '../astra/pass.mjs'; import { readFileSync, writeFileSync } from 'node:fs';
const R = readFileSync('../astra/pass_fresh.jsonl', 'utf8').trim().split('\n').map(JSON.parse).filter(r => r.mode === 'network' && r.style === 'middle' && !r.dry);
const holes = { 5: [], 4: [] };
for (const r of R) { const { seed, N, width, style, mode, prep, seconds, scale, samples, stride, aimLoose, noise, terminal, steps } = r; const { row, trace } = runPass({ seed, N, width, style, mode, dry: false, prep, seconds, scale, samples, stride, aimLoose, noise, terminal, steps, trace: true });
  if (Math.abs(row.late - r.late) > 1e-9) console.log('mismatch', seed, N, row.late, r.late);
  const F = trace.frames.filter(f => f.t > 6 && f.t <= 8); holes[N].push(F.reduce((s, f) => s + f.opening, 0) / F.length); if (seed === 101 || seed === R[0].seed) writeFileSync(`../lead/wall-${N}.json`, JSON.stringify(trace)); }
for (const n of [5, 4]) { const a = holes[n].sort((x, y) => x - y); console.log(n, 'ships: mean hole beyond a clean fit, last 2 s: median', a[a.length >> 1].toFixed(2), 'min', a[0].toFixed(2), 'max', a.at(-1).toFixed(2)); }
