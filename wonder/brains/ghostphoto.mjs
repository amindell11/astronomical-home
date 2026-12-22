// Veil, "They photograph a lie" (Wonder round 8, wrong.md #1).
// One eligibility rule changed from the static photograph: for up to ghostSecs after losing sight, a ship's own believed
// point (perceive: last sighting carried forward) still counts as a camera, if its line to that believed point is clear.
// Pair quality is the angle between the two ships' bearing lines to their own believed points. arg 'strict' is the control.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, clamp, DT } from '../../petri/core.mjs';
export const variants = [
  { arg: 'ghost', label: 'Veil: photograph a lie', note: 'break one view, then move: they may finish the picture without you', ships: 'veil', density: 0.6 },
  { arg: 'strict', label: 'Veil: photograph a lie, control', note: 'same brain, only ships that currently see you count', ships: 'veil', density: 0.6 },
];
const NEED = 4.5, REACH = 46, FADE = 0.35, GHOST_SECS = 3;
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
export default function ghostphoto(arg = 'ghost', { need = NEED, ghostSecs = GHOST_SECS } = {}) {
  const ghost = arg !== 'strict', minds = new Map(), me = { got: 0, gotGhost: 0, pair: null, pairGhost: false, beliefs: [] };
  let lastBeliefs = new Map();
  return {
    name: 'wonder:' + arg, state: me,
    act(w, team) {
      const h = w.hero, pMap = new Map(team.map(s => [s.id, perceive(w, s)]));
      lastBeliefs = pMap;
      me.beliefs = team.map(s => { const p = pMap.get(s.id); return { id: s.id, x: p.x, y: p.y, age: p.age, sees: !!s.seesFoe }; });
      let best = 0; me.pair = null; me.pairGhost = false;
      const eligible = [];
      for (const s of team) {
        const p = pMap.get(s.id);
        if (!ghost) { if (s.seesFoe && Math.hypot(s.x - h.x, s.y - h.y) < REACH) eligible.push({ s, bx: h.x - s.x, by: h.y - s.y }); }
        else if (s.known && p.age <= ghostSecs && Math.hypot(s.x - p.x, s.y - p.y) < REACH && !blocked(rocksNear(w, s, REACH), s.x, s.y, p.x, p.y)) eligible.push({ s, bx: p.x - s.x, by: p.y - s.y });
      }
      for (let i = 0; i < eligible.length; i++) for (let j = i + 1; j < eligible.length; j++) { const c = cross(eligible[i].bx, eligible[i].by, eligible[j].bx, eligible[j].by); if (c > best) { best = c; me.pair = [eligible[i].s, eligible[j].s]; me.pairGhost = ghost && (!eligible[i].s.seesFoe || !eligible[j].s.seesFoe); } }
      me.rate = best;
      const inc = (best > 0.15 ? best : -FADE) * DT;
      me.got = clamp(me.got + inc, 0, need); if (me.pairGhost && inc > 0) me.gotGhost += inc;
      me.need = need;
      if (me.got >= need) w.verdict = 'They have your picture';
      for (const s of team) {
        let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null });
        if ((w.tick + s.id * 2) % 6 === 0) {
          const p = pMap.get(s.id), rocks = rocksNear(w, s, 45), mates = team.filter(o => o !== s && minds.get(o.id)?.path);
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
            const mine = blocked(rocks, q.x, q.y, ex, ey) ? 0 : clamp((REACH - r) / 8, 0, 1);
            let pay = 0;
            for (const o of mates) { const g = minds.get(o.id).path[k], gx = g.x - ex, gy = g.y - ey, gr = Math.hypot(gx, gy); if (gr < REACH && !blocked(rocks, g.x, g.y, ex, ey)) pay = Math.max(pay, mine * (0.15 + 0.85 * cross(rx, ry, gx, gy))); else pay = Math.max(pay, 0.15 * mine); }
            const off = Math.abs(headingDiff(headingOf(rx, ry), p.yaw)) / 0.6;
            return -6 * pay + 2.2 * clamp((40 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off) + 3 * Math.max(0, 20 - r) / 20 + 0.06 * Math.max(0, r - 34) + safety(q, k, s, rocks, mates.map(o => minds.get(o.id)));
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
      }
    },
    scene(g, w, { X, Y, s }) {
      const h = w.hero; if (me.pair) for (const o of me.pair) { const p = lastBeliefs.get(o.id) ?? h; g.strokeStyle = `rgba(125,255,168,${0.15 + 0.55 * me.rate})`; g.lineWidth = 2; g.beginPath(); g.moveTo(X(o.x), Y(o.y)); g.lineTo(X(p.x), Y(p.y)); g.stroke(); }
      if (me.got > 0) { g.strokeStyle = '#7dffa8'; g.lineWidth = 3; g.beginPath(); g.arc(X(h.x), Y(h.y), 2.6 * s, -Math.PI / 2, -Math.PI / 2 + 2 * Math.PI * me.got / me.need); g.stroke(); }
    },
  };
}
const headingDiff = (a, b) => { const d = a - b; return d - 2 * Math.PI * Math.round(d / (2 * Math.PI)); };
