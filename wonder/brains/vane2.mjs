// Veil stationary subject, slowed into a panorama: the picture is four viewing quadrants around a rock-mounted vane.
// A quadrant saturates, so the pair must reposition to another side. A ship killed while it can see the vane transmits
// a last frame that fills its own quadrant; killing a blind camera feeds nothing. Rocks and the hero hull break views.
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, clamp, DT, clearLine } from '../../petri/core.mjs';
export const variants = [
  { arg: 'vane2', label: 'Veil: the vane, slowly', note: 'park in a sightline; do not shoot a camera that can see the vane', ships: 'veil' },
  { arg: 'vane2-noshade', label: 'Veil: the vane, slowly (no hero shade)', note: 'ablation: your hull cannot eclipse a view', ships: 'veil' },
];
const NEED = 20, REACH = 46, FADE = 0.35, SECTORS = 4;
const blocked = (rocks, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9; for (const k of rocks) { const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1), ex = ax + dx * t - k.x, ey = ay + dy * t - k.y; if (ex * ex + ey * ey < k.r * k.r) return true; } return false; };
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
const segDist = (px, py, ax, ay, bx, by) => { const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9, t = clamp(((px - ax) * dx + (py - ay) * dy) / L, 0, 1); return Math.hypot(px - ax - dx * t, py - ay - dy * t); };
// Sectors are four 45-degree slices across the vane's visible front semicircle, not impossible quadrants behind its rock.
const sectorOf = (dx, dy, S) => { const m = Math.hypot(dx, dy) || 1, ux = dx / m, uy = dy / m, a = Math.atan2(ux * S.ny - uy * S.nx, ux * S.nx + uy * S.ny); return clamp(Math.floor((a + Math.PI / 2) / (Math.PI / 4)), 0, SECTORS - 1); };
export function subjectOf(w) {
  const rocks = rocksNear(w, { x: 0, y: 0 }, 80);
  let rock = null, bestScore = Infinity;
  for (const r of rocks) { const score = Math.hypot(r.x, r.y) - r.r; if (score < bestScore) { bestScore = score; rock = r; } }
  if (!rock) return { x: 25, y: 0, rock: null, nx: -1, ny: 0 };
  const d = Math.hypot(rock.x, rock.y) || 1, nx = -rock.x / d, ny = -rock.y / d;
  return { x: rock.x + nx * (rock.r + 0.6), y: rock.y + ny * (rock.r + 0.6), rock, nx, ny };
}
export default function vane2(arg = 'vane2', { need = NEED } = {}) {
  const heroShade = arg !== 'vane2-noshade', cap = need / SECTORS, minds = new Map();
  const me = { got: 0, sectors: Array(SECTORS).fill(0), pair: null, subject: null, deathFrames: 0, deathGot: 0 };
  let prevViews = new Map();
  const syncTotal = () => { me.got = me.sectors.reduce((a, x) => a + x, 0); };
  return {
    name: 'wonder:' + arg, state: me,
    act(w, team) {
      if (!me.subject) me.subject = subjectOf(w);
      const S = me.subject, h = w.hero;
      const eclipses = (ax, ay, hx, hy) => heroShade && segDist(hx, hy, ax, ay, S.x, S.y) < h.d.radius + 0.8;
      const canSee = s => Math.hypot(s.x - S.x, s.y - S.y) < REACH && clearLine(w, s, S) && !eclipses(s.x, s.y, h.x, h.y);
      // A camera killed since last act transmits a last frame only if it could see the vane then.
      const alive = new Set(team.map(s => s.id));
      for (const [id, prev] of prevViews) if (!alive.has(id) && prev.view) { const add = Math.max(0, cap - me.sectors[prev.sector]); if (add > 0) { me.sectors[prev.sector] = cap; me.deathFrames++; me.deathGot += add; } }
      syncTotal();
      let best = 0, bestScore = 0, bestSector = null; me.pair = null;
      const see = [];
      for (const s of team) if (canSee(s)) see.push({ s, ux: (s.x - S.x) / (Math.hypot(s.x - S.x, s.y - S.y) || 1), uy: (s.y - S.y) / (Math.hypot(s.x - S.x, s.y - S.y) || 1) });
      for (let i = 0; i < see.length; i++) for (let j = i + 1; j < see.length; j++) {
        const c = cross(see[i].s.x - S.x, see[i].s.y - S.y, see[j].s.x - S.x, see[j].s.y - S.y), sec = sectorOf(see[i].ux + see[j].ux, see[i].uy + see[j].uy, S);
        const score = c * clamp(1 - me.sectors[sec] / cap, 0, 1);
        if (score > bestScore) { bestScore = score; best = c; bestSector = sec; me.pair = [see[i].s, see[j].s]; }
      }
      me.rate = best; me.sector = bestSector;
      if (best > 0.15 && bestSector !== null) me.sectors[bestSector] = Math.min(cap, me.sectors[bestSector] + best * DT);
      else for (let i = 0; i < SECTORS; i++) me.sectors[i] = Math.max(0, me.sectors[i] - FADE / SECTORS * DT);
      syncTotal(); me.need = need;
      if (me.got >= need - 1e-9) w.verdict = 'They have the vane';
      prevViews = new Map(team.map(s => [s.id, { view: canSee(s), sector: sectorOf(s.x - S.x, s.y - S.y, S) }]));
      me.prevViews = [...prevViews.entries()].map(([id, v]) => ({ id, ...v }));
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
            for (const o of mates) {
              const g = minds.get(o.id).path[k], gx = g.x - S.x, gy = g.y - S.y, gr = Math.hypot(gx, gy);
              if (gr < REACH && !blocked(rocks, g.x, g.y, S.x, S.y) && segDist(ex, ey, g.x, g.y, S.x, S.y) >= (heroShade ? h.d.radius + 0.8 : 0)) {
                const sec = sectorOf(rx / r + gx / (gr || 1), ry / r + gy / (gr || 1), S);
                pay = Math.max(pay, mine * (0.15 + 0.85 * cross(rx, ry, gx, gy)) * clamp(1 - me.sectors[sec] / cap, 0, 1));
              } else pay = Math.max(pay, 0.15 * mine * clamp(1 - me.sectors[sectorOf(rx, ry, S)] / cap, 0, 1));
            }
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
      if (me.pair) for (const o of me.pair) { g.strokeStyle = `rgba(125,255,168,${0.15 + 0.55 * me.rate})`; g.lineWidth = 2; g.beginPath(); g.moveTo(X(o.x), Y(o.y)); g.lineTo(X(S.x), Y(S.y)); g.stroke(); }
      for (let i = 0; i < SECTORS; i++) { const a0 = -Math.PI + i * Math.PI / 2, frac = me.sectors[i] / (me.need / SECTORS); if (frac > 0) { g.strokeStyle = '#7dffa8'; g.lineWidth = 3; g.beginPath(); g.arc(X(S.x), Y(S.y), (2.6 + i * 0.55) * s, a0, a0 + Math.PI / 2 * frac); g.stroke(); } }
    },
  };
}
const headingDiff = (a, b) => { const d = a - b; return d - 2 * Math.PI * Math.round(d / (2 * Math.PI)); };
