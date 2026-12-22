// Lever: the group learns your reflexes and each ship plans its own flight as a way of moving you.
// belief: 'line' | 'hold' (held controls) | 'book' (learned reflex, ignores my own influence) | 'lever' (learned reflex, my candidate path pushes you) | 'stranger' (lever with someone else's frozen book)
import { DT, makePlanner, safety, rocksNear, perceive, headingOf, gunner, wrap, clamp, SHIPS } from '../../petri/core.mjs';
import { Book, push, nearestRock, NAMES } from './reflex.mjs';
export const variants = [
  { arg: 'shoal', label: 'Lever, Shoal', note: 'They learn what makes you turn, then do it.', ships: 'shoal' },
  { arg: 'bastion', label: 'Lever, Bastion', note: 'They learn what makes you turn, then do it.', ships: 'bastion' },
  { arg: 'veil', label: 'Lever, Veil', note: 'They learn what makes you turn, then do it.', ships: 'veil' }];
const FEAR = { shoal: 1, bastion: 0.3, veil: 0.5 };
const dps = g => g.kind === 'rail' ? g.dmg / (g.rate + g.charge) : g.dmg / g.rate;
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
/** Share of shots that land at this distance: the aim error grows with range, the reach is soft at its edge. */
const lands = (d, range) => clamp((range * 0.95 - d) / 5, 0, 1) * 6 / (6 + d);
export default function lever(faction = 'shoal', opts = {}) {
  const kind = opts.belief ?? 'lever', rocksPay = +(opts.rocksPay ?? 1), fear = +(opts.fear ?? FEAR[faction] ?? 0.6), minds = new Map();
  const book = opts.book ?? new Book(opts.bookOpts); const learn = !opts.book || opts.keepLearning; let log = [], lastT = -1, held = [0, 0], o = [0, 0], lastPlan = null;
  const watch = (w, team) => { // the freshest sighting anyone holds, with where we were at that moment
    let k = null; for (const s of team) { perceive(w, s); if (s.known && (!k || s.known.t > k.t)) k = s.known; }
    if (!k || k.t <= lastT) return; lastT = k.t; if (log.length && k.t - log[log.length - 1].t > 0.1) log = [];
    log.push({ ...k, E: k.E ?? team.map(s => ({ x: s.x, y: s.y })) }); if (log.length > 200) log.splice(0, 100);
    const n = log.length, h = log[n - 1]; if (n < 9) { held = [0, 0]; return; }
    const g = log[n - 9]; held = [(h.vx - g.vx) / (8 * DT) + 0.3 * h.vx, (h.vy - g.vy) / (8 * DT) + 0.3 * h.vy];
    if (learn && n > 34 && w.tick % 5 === 0) { const a = log[n - 26], b = log[n - 34]; book.learn(a, a.E, (a.vx - b.vx) / (8 * DT) + 0.3 * a.vx, (a.vy - b.vy) / (8 * DT) + 0.3 * a.vy, nearestRock(rocksNear(w, a, 14), a), (h.vx - a.vx) / (25 * DT) + 0.15 * (a.vx + h.vx), (h.vy - a.vy) / (25 * DT) + 0.15 * (a.vy + h.vy)); }
  };
  return { name: `${kind}:${faction}`, book, act(w, team) {
    watch(w, team);
    for (const s of team) {
      let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner(), path: null, out: { thrust: 0, strafe: 0 } });
      if ((w.tick + s.id * 2) % 6 === 0) {
        const p = perceive(w, s), rocks = rocksNear(w, s, 40), mates = team.filter(x => x !== s && minds.get(x.id)?.path), H = w.hero, hg = H.gun;
        const near = rocks.filter(r => Math.hypot(r.x - p.x, r.y - p.y) - r.r < 45), E = [{ x: 0, y: 0 }, ...mates.map(() => ({ x: 0, y: 0 }))];
        const q0 = { x: p.x, y: p.y, vx: p.vx, vy: p.vy }; for (let t = 0; t < Math.min(p.age, 1.5); t += 0.1) { /* perceive already carried it forward */ }
        const sn = Math.sin(p.yaw), cs = Math.cos(p.yaw), af = -sn * held[0] + cs * held[1], al = cs * held[0] + sn * held[1];
        const reactive = kind === 'lever' || kind === 'stranger', dt = m.plan.dt;
        const next = (h, k, me) => { const t = (k + 0.5) * dt;
          if (kind === 'line') { h.x += h.vx * dt; h.y += h.vy * dt; return; }
          if (kind === 'hold') { const y = p.yaw + p.yawRate * t, a = Math.sin(y), c = Math.cos(y); push(h, -a * af + c * al, c * af + a * al, dt); return; }
          E[0].x = me.x; E[0].y = me.y; mates.forEach((x, i) => { const g = minds.get(x.id).path[k]; E[i + 1].x = g.x; E[i + 1].y = g.y; });
          book.accel(h, E, held[0] * Math.exp(-t / 0.5), held[1] * Math.exp(-t / 0.5), nearestRock(near, h), o); push(h, o[0], o[1], dt); };
        let track = null;
        if (!reactive) { const h = { ...q0 }; track = []; for (let k = 0; k < 10; k++) { next(h, k, m.path?.[k] ?? { x: s.x + s.vx * (k + 1) * dt, y: s.y + s.vy * (k + 1) * dt }); track.push({ ...h }); } }
        const h = { ...q0 }, myDps = dps(s.gun) * (s.gun.locked || s.gun.reloading > 0 ? 0.4 : 1), hisDps = dps(hg);
        const cost = (q, k) => {
          let e; if (reactive) { if (k === 0) Object.assign(h, q0); next(h, k, q); e = h; } else e = track[k];
          const d = Math.hypot(q.x - e.x, q.y - e.y); let win = 0;
          win += blocked(near, q.x, q.y, e.x, e.y) ? 0 : myDps * lands(d, s.gun.range);
          if (reactive) for (const x of mates) { const g = minds.get(x.id).path[k]; if (!blocked(near, g.x, g.y, e.x, e.y)) win += dps(x.gun) * lands(Math.hypot(g.x - e.x, g.y - e.y), x.gun.range); }
          if (rocksPay && reactive) for (const r of near) { const rx = r.x - e.x, ry = r.y - e.y, L = Math.hypot(rx, ry) || 1; if (L < r.r + 1.5) { const v = (e.vx * rx + e.vy * ry) / L; if (v > 4) win += Math.min(30, 0.06 * v * v) / dt * rocksPay; } }
          const off = Math.abs(wrap(headingOf(q.x - e.x, q.y - e.y) - p.yaw)) / 0.45, risk = hisDps * lands(d, hg.range) * 2 * Math.exp(-0.5 * off * off);
          return -(win - fear * risk) * dt * 3 + safety(q, k, s, rocks, mates.map(x => minds.get(x.id)));
        };
        m.out = m.plan.solve(w, s, cost, q => headingOf(p.x - q.x, p.y - q.y)); m.path = m.out.path;
        if (s === team[0]) { const g = { ...q0 }; lastPlan = [{ ...g }]; for (let k = 0; k < 10; k++) { next(g, k, m.path[k]); lastPlan.push({ ...g }); } }
      }
      s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
    }
  }, draw(ctx, w, { X, Y }) { // where they think you are going, given what they are about to do
    if (!lastPlan) return; ctx.strokeStyle = 'rgba(120,255,170,.8)'; ctx.setLineDash([4, 4]); ctx.beginPath(); lastPlan.forEach((q, i) => ctx[i ? 'lineTo' : 'moveTo'](X(q.x), Y(q.y))); ctx.stroke(); ctx.setLineDash([]);
    for (const m of minds.values()) if (m.path) { ctx.strokeStyle = 'rgba(255,150,120,.5)'; ctx.beginPath(); m.path.forEach((q, i) => ctx[i ? 'lineTo' : 'moveTo'](X(q.x), Y(q.y))); ctx.stroke(); }
  } };
}
