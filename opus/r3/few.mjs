// A pilot that wastes a set number of missiles, on the game's real rack: two rounds, and ONE comes back every 10 s. (`lurer` in pilots.mjs got both back at once, so it fired more than the game allows. Every result from it says so.)
import { rocksNear, foes, dist, headingOf, aimYaw, wrap } from '../../petri/core.mjs'; import { fireFlare } from '../brains/veil.mjs'; import { watched } from './pilots.mjs';
/** total: how many it will ever fire. when: 'first' = as soon as a nose is on it. 'stuck' = a nose has been on it for a second, it has somewhere to be, and it isn't getting there. 'leave' = like stuck, but saves them for the trip out. */
export const few = (inner, J, { total = Infinity, when = 'stuck' } = {}) => { let ammo = 2, load = 0, aim = null, since = 0, last = -9, used = 0, held = 0;
  const free = (w, h, a) => { for (let d = 6; d <= 60; d += 3) if (rocksNear(w, { x: h.x - Math.sin(a) * d, y: h.y + Math.cos(a) * d }, 1).length) return d; return 60; };
  return { get used() { return used; }, act(w, h) { inner.act(w, h); if (ammo < 2 && (load += 0.02) >= 10) { ammo++; load = 0; }
    const G = J.goal(w, h), D = Math.hypot(G.x - h.x, G.y - h.y), closing = (h.vx * (G.x - h.x) + h.vy * (G.y - h.y)) / (D || 1);
    if (w.tick % 10 === 0) held = watched(w, h, foes(w)) && foes(w).some(f => dist(f, h) < 55) ? held + 0.2 : 0;
    const want = when === 'first' ? held > 0 : held >= 1 && D > 12 && closing < 7 && (when !== 'leave' || J.i === 3);
    if (aim === null && ammo > 0 && used < total && w.t - last > 4 && want) { const g = headingOf(G.x - h.x, G.y - h.y); let top = -1; for (let i = 0; i < 16; i++) { const a = i * 0.3927, off = Math.abs(wrap(a - g)), v = free(w, h, a) * (off > 1.2 ? 1 : 0.2) - 6 * Math.abs(wrap(a - h.yaw)); if (v > top) { top = v; aim = a; } } since = w.t; }
    if (aim !== null) { h.cmd.yaw = aimYaw(h, aim); if (Math.abs(wrap(aim - h.yaw)) < 0.12 || w.t - since > 1.5) { fireFlare(w, h); ammo--; used++; last = w.t; aim = null; } } } }; };
