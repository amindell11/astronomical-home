// Round 11, part 2: ordinary days. Each faction is already busy; the player is an interruption.
// One continuous business term added to today's flying per faction. Arrival changes the numbers
// (the hero terms in the base cost grow), never the mode: there is no mode.
// shoal-day: sort loose wrecks into a pile against a rock (stand behind a wreck, pile-ward).
// bastion-day: take evenly spaced station on a foundation line between two rocks.
// veil-day: hold a two-view survey angle on a fixed point on a rock.
import today from '../../petri/brains/today.mjs';
import { makeShip, rocksNear, dist, clamp, rng } from '../../petri/core.mjs';
import { subjectOf } from './vane2.mjs';

export const variants = [
  { arg: 'shoal-day', label: 'Ordinary Shoal: sorting the dead', note: 'watch before you shoot: they are ferrying wrecks to a pile', ships: 'shoal' },
  { arg: 'bastion-day', label: 'Ordinary Bastion: laying the breakwater', note: 'watch before you shoot: a foundation line, evenly spaced', ships: 'bastion' },
  { arg: 'veil-day', label: 'Ordinary Veil: the survey', note: 'watch before you shoot: two views of one point on a rock', ships: 'veil' },
];

const seg = (q, A, B) => {
  const dx = B.x - A.x, dy = B.y - A.y, L = dx * dx + dy * dy || 1e-9;
  const u = clamp(((q.x - A.x) * dx + (q.y - A.y) * dy) / L, 0, 1);
  return { d: Math.hypot(q.x - A.x - dx * u, q.y - A.y - dy * u), u: u * Math.sqrt(L) };
};
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };

export default function ordinary(arg = 'shoal-day') {
  const faction = arg.split('-')[0];
  const state = { init: false, wrecks: [], pile: null, A: null, B: null, S: null };
  function init(w) {
    state.init = true;
    const rocks = rocksNear(w, { x: 0, y: 0 }, 70);
    if (arg === 'shoal-day') {
      const rock = rocks.reduce((b, r) => !b || Math.hypot(r.x, r.y) - r.r < Math.hypot(b.x, b.y) - b.r ? r : b, null) ?? { x: 20, y: 0, r: 3 };
      const m = Math.hypot(rock.x, rock.y) || 1;
      state.pile = { x: rock.x - rock.x / m * (rock.r + 5), y: rock.y - rock.y / m * (rock.r + 5) };
      const rand = rng(w.seed * 31337 + 5);
      for (let i = 0; i < 3; i++) {
        const a = rand() * Math.PI * 2, r = 14 + rand() * 18;
        const s = makeShip(w, 500 + i, 2, 'salvage', 'ValisMinion', 'LightRippers', Math.cos(a) * r, Math.sin(a) * r, a);
        s.side = 2; s.d = { ...s.d, hull: 1e5, linearDrag: 0.25 }; s.hull = 1e5;
        s.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
        w.ships.push(s); state.wrecks.push(s);
      }
    } else if (arg === 'bastion-day') {
      let best = null;
      for (let i = 0; i < rocks.length; i++) for (let j = i + 1; j < rocks.length; j++) {
        const d = dist(rocks[i], rocks[j]);
        if (d > 28 && d < 58 && (!best || Math.abs(d - 42) < Math.abs(best.d - 42))) best = { A: rocks[i], B: rocks[j], d };
      }
      state.A = best ? { x: best.A.x, y: best.A.y } : { x: -21, y: 0 };
      state.B = best ? { x: best.B.x, y: best.B.y } : { x: 21, y: 0 };
    } else {
      state.S = subjectOf(w);
    }
  }
  const base = today(faction, {
    extra: (w, s, team) => {
      if (!state.init) return null;
      if (arg === 'shoal-day') {
        const P = state.pile, live = state.wrecks.filter(v => v.alive && dist(v, P) > 7);
        if (!live.length) return q => 1.5 * ((Math.hypot(q.x - P.x, q.y - P.y) - 10) / 8) ** 2;
        const crowd = live.map(v => team.filter(o => o !== s).reduce((a, o) => a + Math.exp(-dist(o, v) / 5), 0));
        return (q, k, t) => {
          let sum = 0, bestAlong = 0;
          live.forEach((v, i) => {
            const vx = v.x + v.vx * t, vy = v.y + v.vy * t;
            const hx = P.x - vx, hy = P.y - vy, hm = Math.hypot(hx, hy) || 1;
            const sx = vx - hx / hm, sy = vy - hy / hm;
            const ahead = Math.max(0, ((q.x - vx) * hx + (q.y - vy) * hy) / hm);
            const d = Math.hypot(q.x - sx, q.y - sy) + 8 * crowd[i] + 2.5 * ahead;
            sum += Math.exp(-d / 4);
            const dV = Math.hypot(q.x - vx, q.y - vy);
            bestAlong = Math.max(bestAlong, ((q.vx * hx + q.vy * hy) / hm) * Math.exp(-0.5 * (dV / 6) ** 2) * (1 - Math.min(1, ahead / 4)));
          });
          const soft = Math.max(0, -4 * Math.log(sum || 1e-9));
          return 9 * (soft / 8) ** 2 - 1.2 * bestAlong;
        };
      }
      if (arg === 'bastion-day') {
        const { A, B } = state;
        const mateU = team.filter(o => o !== s).map(o => seg(o, A, B).u);
        return q => {
          const { d, u } = seg(q, A, B);
          let J = 10 * (d / 7) ** 2;
          for (const mu of mateU) J += 2.5 * Math.exp(-(((u - mu) / 7) ** 2));
          return J;
        };
      }
      const S = state.S;
      const mates = team.filter(o => o !== s);
      return q => {
        const rx = q.x - S.x, ry = q.y - S.y, r = Math.hypot(rx, ry) || 1e-6;
        let pay = 0;
        for (const o of mates) if (Math.hypot(o.x - S.x, o.y - S.y) < 48 && r < 48) pay = Math.max(pay, cross(rx, ry, o.x - S.x, o.y - S.y));
        return -7 * pay + 2 * ((r - 26) / 9) ** 2;
      };
    },
  });
  return {
    name: 'wonder:' + arg, state,
    act(w, team) {
      if (!state.init) init(w);
      for (const v of state.wrecks) v.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      base.act(w, team);
    },
    scene(g, w, { X, Y, s }) {
      g.lineWidth = 2;
      if (state.pile) { g.strokeStyle = '#ffd27f'; g.beginPath(); g.arc(X(state.pile.x), Y(state.pile.y), 3 * s, 0, 7); g.stroke(); }
      if (state.A) { g.strokeStyle = 'rgba(255,159,90,0.7)'; g.setLineDash([6, 5]); g.beginPath(); g.moveTo(X(state.A.x), Y(state.A.y)); g.lineTo(X(state.B.x), Y(state.B.y)); g.stroke(); g.setLineDash([]); }
      if (state.S) { g.strokeStyle = '#7dffa8'; g.beginPath(); g.arc(X(state.S.x), Y(state.S.y), 1.4 * s, 0, 7); g.stroke(); }
      for (const v of state.wrecks) { g.strokeStyle = '#9fb4c8'; g.beginPath(); g.arc(X(v.x), Y(v.y), (v.d.radius + 0.7) * s, 0, 7); g.stroke(); }
    },
  };
}
