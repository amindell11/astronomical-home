import { createWorld, step, foes, over, DT, wrap, headingOf, dist, SIGHT, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import auction from './brains/auction.mjs';
const N = +(process.argv[2] ?? 12), arc = 1.0, circ = a => Math.abs(wrap(a));
for (const arg of (process.argv[4] ?? 'auction,nohooks').split(',')) for (const b of (process.argv[3] ?? 'circle,kite,slash').split(',')) {
  const m = { t: 0, roped: 0, two: 0, hooks: 0, snaps: 0, holdS: 0, block: 0, blockN: 0, free: 0, freeN: 0, hitOwned: 0, hitFree: 0, moved: 0, sep: 0, sepN: 0, win: 0, first: 0, firstN: 0, hdmg: 0, gdmg: 0 };
  for (let i = 1; i <= N; i++) {
    const w = createWorld({ seed: i, team: { faction: 'shoal', minions: 3, rivals: 1 }, hullsStopShots: true }), brain = auction(arg), bot = BOTS[b](); let ev = 0, f = false;
    const vx0 = [], start = new Map();
    while (w.t < 90 && !over(w)) {
      bot.act(w, w.hero); brain.act(w, foes(w));
      const h = w.hero, ropes = w.tethers.filter(r => r.b === h), holders = new Set(ropes.map(r => r.a));
      m.t += DT; if (ropes.length) m.roped += DT; if (ropes.length > 1) { m.two += DT; const s = ropes.map(r => headingOf(r.a.x - h.x, r.a.y - h.y)); m.sep += circ(s[0] - s[1]); m.sepN++; }
      if (ropes.length && !f) { f = true; m.first += w.t; m.firstN++; }
      // is a friend standing on an unroped ship's line to you? split by whether that friend holds a rope
      for (const v of foes(w)) if (!holders.has(v) && dist(v, h) < v.gun.range) for (const s of foes(w)) if (s !== v) {
        const gx = h.x - v.x, gy = h.y - v.y, L = Math.hypot(gx, gy), al = ((s.x - v.x) * gx + (s.y - v.y) * gy) / L, off = Math.abs((s.x - v.x) * gy - (s.y - v.y) * gx) / L, on = al > 0 && al < L && off < 1.8 ? 1 : 0;
        if (holders.has(s)) { m.block += on; m.blockN++; } else { m.free += on; m.freeN++; }
      }
      step(w);
      for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hook') m.hooks++; if (e.e === 'snap') m.snaps++; if (e.e === 'block') { m.stop = (m.stop ?? 0) + 1; if (holders.has(w.ships[e.id])) m.stopH = (m.stopH ?? 0) + 1; }
        if (e.e === 'hit' && e.id === 0) { if (e.by < 0) m.hdmg += e.dmg; else { m.gdmg += e.dmg; const s = w.ships[e.by], q = headingOf(s.x - h.x, s.y - h.y); if (ropes.length) (ropes.some(r => r.a !== s && circ(q - headingOf(r.a.x - h.x, r.a.y - h.y)) < arc) ? m.hitOwned++ : m.hitFree++); } } }
    }
    if (w.hero.alive && over(w)) m.win++;
  }
  const p = (a, b) => (100 * a / (b || 1)).toFixed(1).padStart(5) + '%';
  console.log(`${arg.padEnd(8)} ${b.padEnd(7)} win ${p(m.win, N)} | roped ${p(m.roped, m.t)} two+ ${p(m.two, m.t)} first ${(m.first / (m.firstN || 1)).toFixed(1)}s hold ${(m.roped / (m.hooks || 1)).toFixed(1)}s | friend in gun line: holder ${p(m.block, m.blockN)} other ${p(m.free, m.freeN)} | hits while roped from held side ${p(m.hitOwned, m.hitOwned + m.hitFree)} n=${m.hitOwned + m.hitFree} | angle between two ropes ${(m.sep / (m.sepN || 1) * 57.3).toFixed(0)} | shots eaten ${((m.stop ?? 0) / N).toFixed(1)} by holders ${((m.stopH ?? 0) / N).toFixed(1)} | rock dmg ${(m.hdmg / N).toFixed(0)} gun ${(m.gdmg / N).toFixed(0)}`);
}
