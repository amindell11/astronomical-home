// Veil stationary subject, second iteration: a long exposure of a rock-mounted listening vane.
// A camera killed while it can see the vane transmits a last frame worth a quarter of the picture.
// Killing a camera that cannot see the vane feeds nothing, so eclipsing a sightline comes before shooting it.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, clamp, DT, clearLine } from '../../petri/core.mjs';
export const variants = [
  { arg: 'vane2', label: 'Veil: the vane, long exposure', note: 'park in a sightline; do not shoot a camera that can see the vane', ships: 'veil' },
  { arg: 'vane2-noshade', label: 'Veil: the vane, long exposure (no hero shade)', note: 'ablation: your hull cannot eclipse a view', ships: 'veil' },
];
const NEED = 24, REACH = 46, FADE = 0.35;
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
const segDist = (px, py, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9, t = clamp(((px - ax) * dx + (py - ay) * dy) / L, 0, 1); return Math.hypot(px - ax - dx * t, py - ay - dy * t); };
export function subjectOf(w) {
  const rocks = rocksNear(w, { x: 0, y: 0 }, 80);
  let rock = null, bestScore = Infinity;
  for (const r of rocks) { const score = Math.hypot(r.x, r.y) - r.r; if (score < bestScore) { bestScore = score; rock = r; } }
  if (!rock) return { x: 25, y: 0, rock: null, nx: -1, ny: 0 };
  const d = Math.hypot(rock.x, rock.y) || 1, nx = -rock.x / d, ny = -rock.y / d;
  return { x: rock.x + nx * (rock.r + 0.6), y: rock.y + ny * (rock.r + 0.6), rock, nx, ny };
}
export default function vane2(arg = 'vane2', { need = NEED } = {}) {
  const heroShade = arg !== 'vane2-noshade', minds = new Map(), me = { got: 0, pair: null, subject: null, deathFrames: 0, deathGot: 0, flash: null };
  let prevViews = new Map();
  return {
    name: 'wonder:' + arg, state: me,
    act(w, team) {
      if (!me.subject) me.subject = subjectOf(w);
      const S = me.subject, h = w.hero;
      const eclipses = (ax, ay, hx, hy) => heroShade && segDist(hx, hy, ax, ay, S.x, S.y) < h.d.radius + 0.8;
      const canSee = s => Math.hypot(s.x - S.x, s.y - S.y) < REACH && clearLine(w, s, S) && !eclipses(s.x, s.y, h.x, h.y);
      const alive = new Set(team.map(s => s.id));
      for (const [id, prev] of prevViews) if (!alive.has(id) && prev.view) { const add = Math.min(need / 4, need - me.got); if (add > 0) { me.got += add; me.deathFrames++; me.deathGot += add; me.flash = { x: prev.x, y: prev.y, t: w.t }; } }
      let best = 0; me.pair = null;
      const see = team.filter(canSee);
      for (let i = 0; i < see.length; i++) for (let j = i + 1; j < see.length; j++) { const c = cross(see[i].x - S.x, see[i].y - S.y, see[j].x - S.x, see[j].y - S.y); if (c > best) { best = c; me.pair = [see[i], see[j]]; } }
      me.rate = best; me.got = clamp(me.got + (best > 0.15 ? best : -FADE) * DT, 0, need); me.need = need;
      if (me.got >= need) w.verdict = 'They have the vane';
      prevViews = new Map(team.map(s => [s.id, { view: canSee(s), x: s.x, y: s.y }]));
      for (const s of team) {
        let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null });
        if ((w.tick + s.id * 2) % 6 === 0) {
          const p = perceive(w, s), rocks = rocksNear(w, s, 55), mates = team.filter(o => o !== s && minds.get(o.id)?.path);
          if (S.rock && !rocks.includes(S.rock)) rocks.push(S.rock);
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
            const rx = q.x - S.x, ry = q.y - S.y, r = Math.hypot(rx, ry) || 1e-6;
            const mine = blocked(rocks, q.x, q.y, S.x, S.y) || segDist(ex, ey, q.x, q.y, S.x, S.y) < (heroShade ? h.d.radius + 0.8 : 0) ? 0 : clamp((REACH - r) / 8, 0, 1);
            let pay = 0;
            for (const o of mates) { const g = minds.get(o.id).path[k], gx = g.x - S.x, gy = g.y - S.y, gr = Math.hypot(gx, gy); if (gr < REACH && !blocked(rocks, g.x, g.y, S.x, S.y) && segDist(ex, ey, g.x, g.y, S.x, S.y) >= (heroShade ? h.d.radius + 0.8 : 0)) pay = Math.max(pay, mine * (0.15 + 0.85 * cross(rx, ry, gx, gy))); else pay = Math.max(pay, 0.15 * mine); }
            const px = q.x - ex, py = q.y - ey, pr = Math.hypot(px, py) || 1e-6;
            const off = Math.abs(headingDiff(headingOf(px, py), p.yaw)) / 0.6;
            return -6 * pay + 2.2 * clamp((40 - pr) / 16, 0, 1) * Math.exp(-0.5 * off * off) + 3 * Math.max(0, 20 - r) / 20 + 0.06 * Math.max(0, r - 34) + safety(q, k, s, rocks, mates.map(o => minds.get(o.id)));
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunner(w, s);
      }
    },
    scene(g, w, { X, Y, s }) {
      if (!me.subject) return; const S = me.subject;
      g.strokeStyle = '#7dffa8'; g.lineWidth = 2; g.beginPath(); g.arc(X(S.x), Y(S.y), 1.4 * s, 0, 7); g.stroke();
      if (me.flash && w.t - me.flash.t < 0.6) { g.strokeStyle = '#eafff1'; g.lineWidth = 3; g.beginPath(); g.arc(X(me.flash.x), Y(me.flash.y), (2 + 8 * (w.t - me.flash.t)) * s, 0, 7); g.stroke(); }
      if (me.pair) for (const o of me.pair) { g.strokeStyle = `rgba(125,255,168,${0.15 + 0.55 * me.rate})`; g.lineWidth = 2; g.beginPath(); g.moveTo(X(o.x), Y(o.y)); g.lineTo(X(S.x), Y(S.y)); g.stroke(); }
      if (me.got > 0) { g.strokeStyle = '#7dffa8'; g.lineWidth = 3; g.beginPath(); g.arc(X(S.x), Y(S.y), 2.6 * s, -Math.PI / 2, -Math.PI / 2 + 2 * Math.PI * me.got / me.need); g.stroke(); }
    },
  };
}
const headingDiff = (a, b) => { const d = a - b; return d - 2 * Math.PI * Math.round(d / (2 * Math.PI)); };
