// E2. Can a ship learn this pilot's reflexes during one fight? Prediction error of straight line / held controls / learned reflex / a stranger's reflex.
import { DT, createWorld, rocksNear, step, foes } from '../../petri/core.mjs';
import { BOTS } from '../../petri/bots/index.mjs';
import today from '../../petri/brains/today.mjs';
import { mean, sem } from './lib.mjs';
import { Book, push, nearestRock, NAMES } from './reflex.mjs';
const seeds = +(process.argv[2] ?? 6), SEC = 60, H = [0.5, 1, 1.7, 2.5];
function log(faction, bot, seed) {
  const w = createWorld({ seed, team: { faction, minions: 3, rivals: 1 } }); for (const s of w.ships) { s.d = { ...s.d, hull: 1e9, shield: 0 }; s.hull = 1e9; }
  const b = BOTS[bot](), br = today(faction), L = [];
  while (w.t < SEC + 3) { b.act(w, w.hero); br.act(w, foes(w)); step(w); const h = w.hero; L.push({ x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yr: h.yawRate, E: foes(w).map(s => ({ x: s.x, y: s.y })) }); }
  return { L, w };
}
const acc = (L, i, n = 8) => [(L[i].vx - L[i - n].vx) / (n * DT) + 0.3 * L[i].vx, (L[i].vy - L[i - n].vy) / (n * DT) + 0.3 * L[i].vy];
const FWD = 25; // teach on the mean acceleration over the next half second
function teach(book, L, w, i) { const j = i - FWD, h = L[j], [hx, hy] = acc(L, j), ax = (L[i].vx - h.vx) / (FWD * DT) + 0.3 * (h.vx + L[i].vx) / 2, ay = (L[i].vy - h.vy) / (FWD * DT) + 0.3 * (h.vy + L[i].vy) / 2; book.learn(h, L[j].E, hx, hy, nearestRock(rocksNear(w, h, 14), h), ax, ay); }
function whole(rec, opts) { const b = new Book(opts); for (let i = 60; i < rec.L.length; i += 5) teach(b, rec.L, rec.w, i); return b; }
function score(rec, stranger, opts) {
  const { L, w } = rec, own = new Book(opts), err = { line: [[], [], [], []], hold: [[], [], [], []], reflex: [[], [], [], []], stranger: [[], [], [], []] }, o = [0, 0];
  for (let i = 60; i < SEC / DT; i += 5) {
    teach(own, L, w, i); if (i < 10 / DT || i % 25) continue;
    const h = L[i], [hx, hy] = acc(L, i), rocks = rocksNear(w, h, 60), sn = Math.sin(h.yaw), cs = Math.cos(h.yaw), af = -sn * hx + cs * hy, al = cs * hx + sn * hy;
    const run = (name, f) => { const q = { x: h.x, y: h.y, vx: h.vx, vy: h.vy }; let k = 0; for (let n = 1; n <= 63; n++) { const t = n * 0.04; f(q, t); if (k < 4 && t >= H[k] - 1e-6) { const tr = L[i + Math.round(t / DT)]; err[name][k++].push(Math.hypot(q.x - tr.x, q.y - tr.y)); } } };
    run('line', (q) => { q.x += q.vx * 0.04; q.y += q.vy * 0.04; });
    run('hold', (q, t) => { const y = h.yaw + h.yr * (t - 0.02), a = Math.sin(y), c = Math.cos(y); push(q, -a * af + c * al, c * af + a * al, 0.04); });
    // Enemy positions are held at their true future here: the planner knows its own side's plans.
    for (const [name, bk] of [['reflex', own], ['stranger', stranger]]) run(name, (q, t) => { bk.accel(q, L[Math.min(L.length - 1, i + Math.round(t / DT))].E, hx * Math.exp(-t / 0.5), hy * Math.exp(-t / 0.5), nearestRock(rocks, q), o); push(q, o[0], o[1], 0.04); });
  }
  return { err: Object.fromEntries(Object.entries(err).map(([k, v]) => [k, v.map(mean)])), own };
}
const bots = ['circle', 'rush', 'kite', 'cover', 'slash'];
for (const f of ['shoal', 'bastion', 'veil']) {
  const recs = Object.fromEntries(bots.map(b => [b, Array.from({ length: seeds }, (_, i) => log(f, b, 300 + i))]));
  bots.forEach((b, bi) => {
    const R = recs[b].map((r, i) => score(r, whole(recs[bots[(bi + 1 + i % 4) % 5]][i], {}), {}));
    console.log(f.padEnd(8), b.padEnd(7), ['line', 'hold', 'reflex', 'stranger'].map(k => k + ' ' + H.map((_, j) => mean(R.map(r => r.err[k][j])).toFixed(1)).join('/')).join('   '));
    if (f === 'shoal') console.log('   book', NAMES.map((n, i) => n + ' ' + mean(R.map(r => r.own.w[i])).toFixed(2)).join('  '));
  });
}
