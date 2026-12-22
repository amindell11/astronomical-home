// Parallel runner for table14.mjs. node table_pool.mjs <tag> <seed0> <seed1> <pilots> [factions] [kind] [workers]
import { Worker, isMainThread, parentPort } from 'node:worker_threads';
import fs from 'node:fs';
if (!isMainThread) {
  const { fly } = await import('./table14.mjs');
  parentPort.on('message', t => { try { parentPort.postMessage(fly(t.seed, t.f, t.kind, t.p)); } catch (e) { parentPort.postMessage({ f: t.f, kind: t.kind, p: t.p, seed: t.seed, ok: false, err: String(e && e.message || e) }); } });
} else {
  const [tag, s0, s1, P, F = 'bastion,shoal,veil', K = 'new', NW = '10'] = process.argv.slice(2);
  fs.mkdirSync('table14_out', { recursive: true });
  const out = `table14_out/${tag}.jsonl`; fs.writeFileSync(out, '');
  const tasks = [];
  for (let s = +s0; s <= +s1; s++) for (const f of F.split(',')) for (const p of P.split(',')) tasks.push({ seed: s, f, kind: K, p });
  let i = 0, done = 0; const t0 = Date.now();
  await new Promise(res => {
    let alive = 0;
    for (let j = 0; j < Math.min(+NW, tasks.length); j++) { const wk = new Worker(new URL('./table_pool.mjs', import.meta.url), { type: 'module' }); alive++;
      const next = () => { if (i >= tasks.length) { wk.terminate(); if (--alive === 0) res(); return; } wk.postMessage(tasks[i++]); };
      wk.on('message', r => { fs.appendFileSync(out, JSON.stringify(r) + '\n'); if (++done % 60 === 0) console.log(done, '/', tasks.length, ((Date.now() - t0) / 1000).toFixed(0) + 's'); next(); });
      wk.on('error', e => { console.error('worker error', e.message); next(); });
      next(); }
  });
  console.log('DONE', done, ((Date.now() - t0) / 1000).toFixed(0) + 's', out);
}
