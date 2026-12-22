// Round-15 scoring pool. Imports the frozen table (via opus why.mjs) - no copy.
// node r15_pool.mjs <tag> <seed0> <seed1> <factions> <brains: ctrl,variant,today,newauth> <pilots: behind,behind10,burn,noseaway,throw,missile> [workers]
import { Worker, isMainThread, parentPort } from 'node:worker_threads';
import fs from 'node:fs';
if (!isMainThread) {
  const { run } = await import('../opus/r4/why.mjs');
  const { PILOTS } = await import('../lead/table.mjs');
  const { default: ordinary } = await import('./brains/ordinary.mjs');
  const { dist, foes } = await import('../petri/core.mjs');
  const VARIANT = { shoal: { funeral: true }, bastion: { relay: true }, veil: { survey: true } };
  parentPort.on('message', t => {
    try {
      const base = t.brain.replace(/N$/, '');
      const brain = base === 'ctrl' ? () => ordinary(t.f + '-day', { mind: true })
        : base === 'variant' ? () => ordinary(t.f + '-day', { mind: true, ...VARIANT[t.f] }) : null;
      const kind = (t.brain === 'newauth' || /N$/.test(t.brain)) ? 'new' : 'today';
      const pilot = (t.pilot === 'behind' || t.pilot === 'behind10') ? null : (S) => PILOTS[t.pilot](S);
      const probe = t.pilot === 'behind10' ? 'best10' : t.pilot === 'behind' ? 'as is' : 'p:' + t.pilot;
      let N = 0, front = 0, rear = 0, R = [];
      const r = run(t.seed, t.f, kind, probe, { brain, pilot, each: (S) => { const h = S.w.hero; if (!h.cmd?.fire) return; const T = foes(S.w).filter(e => e.alive).sort((a, b) => dist(a, h) - dist(b, h))[0]; if (!T) return; const d = dist(T, h) || 1, c = ((h.x - T.x) * -Math.sin(T.yaw) + (h.y - T.y) * Math.cos(T.yaw)) / d; N++; R.push(d); if (c > .707) front++; if (c < 0) rear++; } });
      R.sort((a, b) => a - b);
      parentPort.postMessage({ ...r, brain: t.brain, pilot: t.pilot, fireN: N, fireFrontPct: N ? Math.round(100 * front / N) : null, fireRearPct: N ? Math.round(100 * rear / N) : null, fireRangeMed: R.length ? Math.round(R[R.length >> 1]) : null });
    } catch (e) { parentPort.postMessage({ f: t.f, brain: t.brain, pilot: t.pilot, seed: t.seed, ok: false, err: String(e && e.message || e) }); }
  });
} else {
  const [tag, s0, s1, F, B, P, NW = '12'] = process.argv.slice(2);
  fs.mkdirSync('r15_out', { recursive: true });
  const out = `r15_out/${tag}.jsonl`; fs.writeFileSync(out, '');
  const tasks = [];
  for (let s = +s0; s <= +s1; s++) for (const f of F.split(',')) for (const brain of B.split(',')) for (const pilot of P.split(',')) tasks.push({ seed: s, f, brain, pilot });
  let i = 0, done = 0; const t0 = Date.now();
  await new Promise(res => {
    let alive = 0;
    for (let j = 0; j < Math.min(+NW, tasks.length); j++) { const wk = new Worker(new URL('./r15_pool.mjs', import.meta.url), { type: 'module' }); alive++;
      const next = () => { if (i >= tasks.length) { wk.terminate(); if (--alive === 0) res(); return; } wk.postMessage(tasks[i++]); };
      wk.on('message', r => { fs.appendFileSync(out, JSON.stringify(r) + '\n'); if (++done % 80 === 0) console.log(done, '/', tasks.length, ((Date.now() - t0) / 1000).toFixed(0) + 's'); next(); });
      wk.on('error', e => { console.error('worker error', e.message); next(); });
      next(); }
  });
  console.log('DONE', done, ((Date.now() - t0) / 1000).toFixed(0) + 's', out);
}
