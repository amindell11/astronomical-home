// The wordless auction. A Shoal ship is paid for the part of you it brings home, times how intact that part is.
// A rope is the bid: the side of your hull it hooks is that ship's property. Nothing here says "protect" or "take turns".
import { makePlanner, safety, rocksNear, perceive, headingOf, gunner, wrap, clamp, dist, clearLine, tether, nose, DT } from '../../petri/core.mjs';

export const variants = [
  { arg: 'auction', label: 'Shoal: the auction', note: 'their ropes are bids for your hull', ships: 'shoal' },
  { arg: 'reel', label: 'Shoal: the auction, on a reel', note: 'lines slip instead of snapping', ships: 'shoal' },
  { arg: 'reelfree', label: 'Shoal: reels, no property', note: 'control for the reel version', ships: 'shoal' },
  { arg: 'nohooks', label: 'Shoal: same ships, no property', note: 'control: ropes, but nobody owns anything', ships: 'shoal' },
];
// What each side of the hull is worth, by angle off the tail: engines sell best, the gun end is worth least.
const worth = off => 0.45 + 0.55 * (0.5 + 0.5 * Math.cos(off));
const REACH = 24, ARC = 1.0;

export default function auction(arg = 'auction') {
  const owns = arg === 'auction' || arg === 'reel', reel = arg.startsWith('reel'), minds = new Map(); let home = null;
  const mind = s => { let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null, rope: null, side: 0, hooks: 2, wait: 1 + s.rand(), flying: null, lost: 0 }); return m; };
  /** Which side of the hero a point is on, measured from the tail. */
  const sideOf = (h, x, y) => wrap(headingOf(x - h.x, y - h.y) - h.yaw - Math.PI);
  return {
    name: 'lead:' + arg,
    act(w, team) {
      const h = w.hero;
      if (!home) { const c = team.reduce((a, s) => ({ x: a.x + s.x, y: a.y + s.y }), { x: 0, y: 0 }), L = Math.hypot(c.x, c.y) || 1; home = { x: c.x / L, y: c.y / L }; }
      const claims = [];
      for (const s of team) { const m = mind(s); if (m.rope && !w.tethers.includes(m.rope)) { m.rope = null; m.lost = w.t; } if (m.rope) claims.push({ s, side: m.side }); }
      for (const s of team) {
        const m = mind(s), p = perceive(w, s), held = !!m.rope;
        // Throwing: the hook flies straight, so a sharp turn dodges it.
        m.wait -= DT; if (m.hooks < 2 && (m.load = (m.load ?? 5) - DT) <= 0) { m.hooks++; m.load = 5; }
        if (m.flying && (m.flying.t -= DT) <= 0) {
          const f = m.flying; m.flying = null;
          if (Math.hypot(h.x - f.x, h.y - f.y) < 3 && clearLine(w, s, h)) { m.rope = tether(w, s, h, reel ? { seconds: 20, reel: 2, slip: 1.2 } : { seconds: 9, reel: 2 }); m.side = sideOf(h, s.x, s.y); }
        }
        const D = dist(s, p), price = q => { let v = worth(q); if (owns) for (const c of claims) if (c.s !== s) v *= 1 - Math.exp(-0.5 * (wrap(q - c.side) / ARC) ** 2); return v; };
        const here = price(sideOf(p, s.x, s.y));
        if (!held && !m.flying && m.hooks > 0 && m.wait <= 0 && s.seesFoe && D < REACH && here > 0.35 && Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw)) < 0.6) {
          const t = D / 55; m.flying = { t, x: p.x + p.vx * t, y: p.y + p.vy * t }; m.hooks--; m.wait = 1.2;
          w.events.push({ t: w.t, e: 'throw', id: s.id });
        }
        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 40), mates = team.filter(o => o !== s).map(mind).filter(o => o.path);
          const rivals = team.filter(o => o !== s && !(mind(o).rope)).map(o => ({ o, path: mind(o).path }));
          const broke = s.hull < s.d.hull * 0.4 && !held;
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t, r = Math.hypot(q.x - ex, q.y - ey) || 1e-6;
            const side = wrap(headingOf(q.x - ex, q.y - ey) - (p.yaw + clamp(p.yawRate, -2, 2) * Math.min(t, 0.4)) - Math.PI);
            let J = safety(q, k, s, rocks, mates);
            if (broke) return J - 0.12 * r;                                   // nothing sold, nothing owed: go home
            if (!held) return J - 9 * price(side) * clamp((REACH + 14 - r) / 16, 0, 1) + 3 * Math.max(0, 11 - r) / 11 + 0.05 * Math.max(0, r - REACH); // stand where the best unsold part can be hooked
            // Holding: haul it home, stay on your side of it, and keep other people's bullets out of it.
            J -= 0.10 * ((q.x - ex) * home.x + (q.y - ey) * home.y);
            J += 5 * (Math.max(0, Math.abs(r - 14) - 4) / 6) ** 2;
            if (owns) for (const v of rivals) {
              const g = v.path?.[k] ?? v.o, gx = ex - g.x, gy = ey - g.y, L = Math.hypot(gx, gy) || 1, theirSide = wrap(headingOf(-gx, -gy) - p.yaw - Math.PI);
              const mine = Math.exp(-0.5 * (wrap(theirSide - m.side) / ARC) ** 2); if (mine < 0.1 || L > v.o.gun.range) continue;
              const al = ((q.x - g.x) * gx + (q.y - g.y) * gy) / L, off = Math.abs((q.x - g.x) * gy - (q.y - g.y) * gx) / L;
              J += (reel ? 14 : 5) * mine * (al > 0 && al < L ? 1 - Math.exp(-0.5 * (off / 1.6) ** 2) : 1);
            }
            return J;
          }, q => headingOf(p.x - q.x, p.y - q.y));
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        // Shooting spoils goods: never your own, and never a side somebody else has bought.
        const sold = owns && claims.some(c => c.s !== s && Math.abs(wrap(sideOf(p, s.x, s.y) - c.side)) < ARC * 0.8);
        gunner(w, s, { hold: held || (sold && !m.rope) });
        m.why = held ? 'mine' : sold ? 'sold' : m.hooks ? 'bidding' : 'reloading';
      }
    },
    draw(g, w, { X, Y, s: k }) {
      g.font = '12px system-ui'; const h = w.hero;
      for (const s of w.ships) { const m = minds.get(s.id); if (!m || !s.alive) continue; g.fillStyle = m.rope ? '#ffd27f' : '#8a97a8'; g.fillText(m.why ?? '', X(s.x) + 14, Y(s.y) + 4); }
      for (const [id, m] of minds) if (m.rope) { g.beginPath(); const a = -(h.yaw + Math.PI + m.side) - Math.PI / 2; g.arc(X(h.x), Y(h.y), 3.2 * k, a - ARC * 0.8, a + ARC * 0.8); g.strokeStyle = '#ffd27f'; g.lineWidth = 4; g.stroke(); }
    },
  };
}
