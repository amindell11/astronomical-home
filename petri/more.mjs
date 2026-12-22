// Fights where wiping them isn't on offer: a new squad lands while a friend is still alive, as 72% of squads do in the real game.
// const more = reinforce(w, 'shoal'); then each tick: more(); bot.act(...); brain.act(w, foes(w)); step(w). Don't stop on over(w): an empty field is not the end.
import { makeShip, FACTIONS, foes, dist, rocksNear, headingOf, rng } from './core.mjs';
/** keep: land the next squad once this many or fewer are left. gap: seconds after that. size: ships per squad. Every `rivalEach`-th squad brings a rival. Same seed, same bearings. */
export function reinforce(w, faction, { keep = 2, gap = 2, size = 2, ring = 55, rivalEach = 3, max = Infinity, count = w => foes(w).filter(s => s !== w.cargo).length } = {}) {
  const rand = rng(w.seed * 6101 + 77); let due = null, squads = 0; const landed = [];
  const tick = () => {
    if (squads >= max) return landed;
    if (due === null) { if (count(w) <= keep) due = w.t + gap; return landed; }
    if (w.t < due) return landed;
    const h = w.hero, a0 = rand() * 2 * Math.PI; due = null; squads++;
    for (let i = 0; i < size; i++) {
      const rank = i === 0 && squads % rivalEach === 0 ? 'rival' : 'minion', a = a0 + (i - (size - 1) / 2) * 8 / ring, x = h.x + Math.cos(a) * ring, y = h.y + Math.sin(a) * ring;
      const s = makeShip(w, Math.max(...w.ships.map(q => q.id)) + 1, 1, rank, ...FACTIONS[faction][rank], x, y, headingOf(h.x - x, h.y - y));
      for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); }
      s.known = { t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate };
      w.ships.push(s);
    }
    landed.push({ t: w.t, size }); w.events.push({ t: w.t, e: 'land', squad: squads });
    return landed;
  };
  return tick;
}
