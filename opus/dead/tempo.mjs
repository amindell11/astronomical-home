// Tempo: today's squad brain, with one change. How much a ship respects your guns is its belief that you can use them, now and over its plan.
// know: 'none' (today) | 'rhythm' (learned from what they see) | 'cheat' (reads your gun) | 'shifted' (the right rhythm at the wrong time)
import { DT, makePlanner, safety, rocksNear, perceive, headingOf, gunner, wrap, clamp, clearLine, dist } from '../../petri/core.mjs';
import { W, squadCost } from '../exp/lib.mjs';
import { Rhythm } from './rhythm.mjs';
export const variants = ['shoal', 'bastion', 'veil'].map(f => ({ arg: f, label: `Tempo, ${f}`, note: 'They time you. Silence with a shot in front of you tells them you are empty. Hold fire on purpose and see who comes.', ships: f }));
export default function tempo(faction = 'shoal', opts = {}) {
  const c = W[faction], know = opts.know ?? 'rhythm', Rin = +(opts.rin ?? 7), minds = new Map(), beat = opts.rhythm ?? new Rhythm(opts.prior), trace = []; let lastShot = 0, pend = [], shift = opts.shift ?? 0;
  const watch = (w, team) => { // everything arrives one reaction late, and only if someone could see it
    const h = w.hero, delay = Math.min(...team.map(s => s.aim.delay)); let shots = 0; for (let i = w.shots.length - 1; i >= 0 && w.shots[i].id >= lastShot; i--) if (w.shots[i].by === h) shots++; lastShot = w.shotId;
    let chance = 0, seen = false; for (const s of team) { if (!s.seesFoe) continue; seen = true; const D = dist(s, h), off = Math.abs(wrap(headingOf(s.x - h.x, s.y - h.y) - h.yaw)); if (D < h.gun.range * 0.85) chance = Math.max(chance, Math.exp(-0.5 * (off / 0.2) ** 2)); }
    pend.push([w.t + delay, seen ? shots : 0, seen ? chance : 0]); while (pend.length && pend[0][0] <= w.t + 1e-9) { const [, a, b] = pend.shift(); beat.see(DT, a, b); }
    if (w.tick % 5 === 0) trace.push([w.t, beat.dry, h.gun.locked || h.gun.reloading > 0 ? 1 : 0, chance]);
  };
  const dryAt = (w, t) => know === 'none' ? 0 : know === 'cheat' ? (w.hero.gun.locked || w.hero.gun.reloading > 0 ? 1 : 0) : know === 'shifted' ? (opts.yoke[Math.floor((w.t + t) * 10) % opts.yoke.length]?.[1] ?? 0) : beat.ahead(t);
  return { name: `tempo-${know}:${faction}`, beat, trace, act(w, team) {
    watch(w, team);
    for (const s of team) {
      let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner(), path: null, out: { thrust: 0, strafe: 0 } });
      if ((w.tick + s.id * 2) % 6 === 0) {
        const p = perceive(w, s), rocks = rocksNear(w, s, 40), mates = team.filter(x => x !== s).map(x => minds.get(x.id)).filter(x => x?.path), dt = m.plan.dt;
        const track = Array.from({ length: 10 }, (_, k) => ({ x: p.x + p.vx * (k + 1) * dt, y: p.y + p.vy * (k + 1) * dt, vx: p.vx, vy: p.vy, yaw: p.yaw })), dry = track.map((_, k) => dryAt(w, (k + 1) * dt));
        const loud = squadCost(c, w, s, track, mates, rocks), quiet = squadCost({ ...c, R: Rin, curl: 0, expose: 0, orbit: c.orbit * 0.2, herd: 0, cover: 0 }, w, s, track, mates, rocks);
        m.out = m.plan.solve(w, s, (q, k) => dry[k] < 0.02 ? loud(q, k) : (1 - dry[k]) * loud(q, k) + dry[k] * quiet(q, k), q => headingOf(p.x - q.x, p.y - q.y)); m.path = m.out.path;
      }
      s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
    }
  }, draw(ctx, w, { X, Y, s }) { const h = w.hero, x = X(h.x), y = Y(h.y); ctx.lineWidth = 4; ctx.strokeStyle = 'rgba(255,255,255,.15)'; ctx.beginPath(); ctx.arc(x, y, 34, 0, 7); ctx.stroke(); ctx.strokeStyle = 'rgba(120,255,170,.9)'; ctx.beginPath(); ctx.arc(x, y, 34, -Math.PI / 2, -Math.PI / 2 + 2 * Math.PI * beat.dry); ctx.stroke(); ctx.lineWidth = 1; ctx.fillStyle = 'rgba(120,255,170,.9)'; ctx.font = '12px sans-serif'; ctx.fillText(`they think: ${beat.dry > 0.6 ? 'empty' : beat.dry > 0.3 ? 'maybe empty' : 'loaded'}  (you fire about ${beat.burst.toFixed(0)}, go quiet ${beat.quiet.toFixed(1)}s, sit on a shot ${beat.patience.toFixed(1)}s)`, x + 42, y - 30); } };
}
