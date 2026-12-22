// Veil, "Photograph a pass, player-caused" (Wonder round 8).
// Only angular change produced by moving the player between ticks while both observing ships are held frozen is credited.
// The planner uses the same frozen-ship finite difference along the perceived player velocity. Posed time remains a small trickle.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, clamp, DT } from '../../petri/core.mjs';
export const variants = [
  { arg: 'pass2', label: 'Veil: photograph a pass (player-caused)', note: 'break a sightline; their own motion no longer develops the picture', ships: 'veil' },
];
const NEED = 2.4, REACH = 46, FADE = 0.35; // NEED tuned only against kite on tuning seeds; see round8 for the protocol
const POSE = 0.10, SWEEP_CAP = 1.5;
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
const angle = (ax, ay, bx, by) => Math.acos(clamp((ax * bx + ay * by) / (Math.hypot(ax, ay) * Math.hypot(bx, by) || 1), -1, 1));
export default function pass2(arg = 'pass2', { need = NEED } = {}) {
  const minds = new Map(), me = { got: 0, pair: null, prevKey: null, prevHero: null, prevPos: new Map(), sweepRate: 0, playerSweepRate: 0 };
  return {
    name: 'wonder:' + arg, state: me,
    act(w, team) {
      const h = w.hero; let best = 0, theta = null, key = null; me.pair = null;
      const see = team.filter(s => s.seesFoe && Math.hypot(s.x - h.x, s.y - h.y) < REACH);
      for (let i = 0; i < see.length; i++) for (let j = i + 1; j < see.length; j++) { const c = cross(see[i].x - h.x, see[i].y - h.y, see[j].x - h.x, see[j].y - h.y); if (c > best) { best = c; me.pair = [see[i], see[j]]; theta = angle(see[i].x - h.x, see[i].y - h.y, see[j].x - h.x, see[j].y - h.y); key = see[i].id + ':' + see[j].id; } }
      let sweep = 0;
      if (me.pair && key === me.prevKey && me.prevHero) {
        const [a, b] = me.pair, pa = me.prevPos.get(a.id), pb = me.prevPos.get(b.id);
        if (pa && pb) {
          const before = angle(pa.x - me.prevHero.x, pa.y - me.prevHero.y, pb.x - me.prevHero.x, pb.y - me.prevHero.y);
          const afterPlayerMove = angle(pa.x - h.x, pa.y - h.y, pb.x - h.x, pb.y - h.y);
          sweep = Math.min(Math.abs(afterPlayerMove - before), SWEEP_CAP * DT) * Math.sin(afterPlayerMove);
        }
      }
      me.sweepRate = DT ? sweep / DT : 0; me.playerSweepRate = me.sweepRate;
      me.rate = best;
      me.got = clamp(me.got + (me.pair ? sweep + POSE * best * DT : -FADE * DT), 0, need); me.need = need;
      me.prevKey = key; me.prevHero = { x: h.x, y: h.y }; me.prevPos = new Map(team.map(s => [s.id, { x: s.x, y: s.y }]));
      if (me.got >= need) w.verdict = 'They have your picture';
      for (const s of team) {
        let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null });
        if ((w.tick + s.id * 2) % 6 === 0) {
          const p = perceive(w, s), rocks = rocksNear(w, s, 45), mates = team.filter(o => o !== s && minds.get(o.id)?.path);
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
            const mine = blocked(rocks, q.x, q.y, ex, ey) ? 0 : clamp((REACH - r) / 8, 0, 1);
            const eps = t / (k + 1), nx = ex + p.vx * eps, ny = ey + p.vy * eps;
            let pay = 0;
            for (const o of mates) {
              const g = minds.get(o.id).path[k], gx = g.x - ex, gy = g.y - ey, gr = Math.hypot(gx, gy);
              if (gr < REACH && !blocked(rocks, g.x, g.y, ex, ey)) {
                const now = angle(rx, ry, gx, gy), after = angle(q.x - nx, q.y - ny, g.x - nx, g.y - ny);
                pay = Math.max(pay, mine * clamp(Math.abs(after - now) / 0.22, 0, 1) * Math.sin(now));
              }
            }
            const off = Math.abs(headingDiff(headingOf(rx, ry), p.yaw)) / 0.6;
            return -6 * pay + 2.2 * clamp((40 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off) + 3 * Math.max(0, 20 - r) / 20 + 0.06 * Math.max(0, r - 34) + safety(q, k, s, rocks, mates.map(o => minds.get(o.id)));
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
      }
    },
    scene(g, w, { X, Y, s }) {
      const h = w.hero; if (me.pair) for (const o of me.pair) { g.strokeStyle = `rgba(125,255,168,${0.15 + 0.55 * me.rate})`; g.lineWidth = 2; g.beginPath(); g.moveTo(X(o.x), Y(o.y)); g.lineTo(X(h.x), Y(h.y)); g.stroke(); }
      if (me.got > 0) { g.strokeStyle = '#7dffa8'; g.lineWidth = 3; g.beginPath(); g.arc(X(h.x), Y(h.y), 2.6 * s, -Math.PI / 2, -Math.PI / 2 + 2 * Math.PI * me.got / me.need); g.stroke(); }
    },
  };
}
const headingDiff = (a, b) => { const d = a - b; return d - 2 * Math.PI * Math.round(d / (2 * Math.PI)); };
