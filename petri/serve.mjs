// node serve.mjs [--open]: serves the council folder on localhost, lists brains, saves human flights to petri/flights/.
import http from 'node:http'; import { readFile, writeFile, readdir, mkdir } from 'node:fs/promises'; import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url'; import { join, normalize, extname, dirname } from 'node:path'; import { exec } from 'node:child_process';
const petri = dirname(fileURLToPath(import.meta.url)), root = dirname(petri), PORT = 4517;
const TYPES = { '.mjs': 'text/javascript', '.js': 'text/javascript', '.html': 'text/html; charset=utf-8', '.json': 'application/json', '.png': 'image/png', '.css': 'text/css' };
http.createServer(async (q, r) => {
  try {
    const u = new URL(q.url, 'http://x');
    if (u.pathname === '/api/brains') {
      const out = [];
      for (const seat of await readdir(root)) { const d = join(root, seat, 'brains'); if (existsSync(d)) for (const f of await readdir(d)) if (f.endsWith('.mjs')) out.push({ seat, file: f.slice(0, -4), url: `/${seat}/brains/${f}` }); }
      r.setHeader('content-type', 'application/json'); return r.end(JSON.stringify(out));
    }
    if (u.pathname === '/api/flight' && q.method === 'POST') {
      let b = ''; for await (const c of q) { b += c; if (b.length > 4e7) throw new Error('too big'); }
      const n = `flight-${new Date().toISOString().replace(/[:.]/g, '-')}.json`; await mkdir(join(petri, 'flights'), { recursive: true }); await writeFile(join(petri, 'flights', n), b); return r.end(n);
    }
    const p = normalize(join(root, u.pathname === '/' ? 'petri/play.html' : decodeURIComponent(u.pathname)));
    if (!p.startsWith(root)) { r.statusCode = 403; return r.end(); }
    r.setHeader('content-type', TYPES[extname(p)] ?? 'application/octet-stream'); r.setHeader('cache-control', 'no-store'); r.end(await readFile(p));
  } catch (e) { r.statusCode = 404; r.end(String(e.message)); }
}).on('error', e => { if (e.code !== 'EADDRINUSE') throw e; console.log('Petri is already running'); if (process.argv.includes('--open')) exec(`start http://localhost:${PORT}`); }).listen(PORT, '127.0.0.1', () => { console.log(`Petri: http://localhost:${PORT}`); if (process.argv.includes('--open')) exec(`start http://localhost:${PORT}`); });
