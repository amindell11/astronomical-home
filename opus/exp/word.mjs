// Word: who can tell whom what they saw. Wraps any brain; the brain is untouched, only each ship's last known sighting changes.
// pool: everyone knows what anyone knows (today's game). none: each ship knows only what it saw.
// earshot: word passes hand to hand between ships within `ear`. captain: the rival signals what IT knows by lamp to whoever has a clear line to it, and only the rival's word counts. voice: one shared belief, whoever spoke last with fresh eyes, right or wrong.
import { clearLine, dist } from '../../petri/core.mjs';
import { perceive } from '../../petri/core.mjs';
export function word(inner, how = 'pool', { ear = 18, hop = 0.25 } = {}) {
  const book = new Map(); let last = -1; const err = [], split = [];
  return { ...inner, name: `${inner.name}+${how}`, err, split, act(w, team) {
    for (const s of team) { perceive(w, s); const own = s.known; let b = book.get(s.id); if (own && (!b || own.t > b.t)) book.set(s.id, b = own); }
    if (how !== 'none' && w.t - last > hop) { last = w.t; const now = new Map(team.map(s => [s.id, book.get(s.id)])), better = (a, b) => b && (!a || b.t > a.t + 1e-6) ? b : a, cap = team.find(s => s.rank === 'rival');
      for (const s of team) { let k = now.get(s.id);
        if (how === 'pool') for (const o of team) k = better(k, now.get(o.id));
        if (how === 'earshot') for (const o of team) if (o !== s && dist(o, s) < ear) k = better(k, now.get(o.id));
        if (how === 'captain' && cap && cap !== s && clearLine(w, cap, s)) k = better(k, now.get(cap.id));
        if (k) book.set(s.id, k); } }
    for (const s of team) { const k = book.get(s.id); if (k && (!s.known || k.t > s.known.t)) s.known = k; }
    if (w.tick % 10 === 0 && w.t > 6 && team.length > 1) { const P = team.map(s => perceive(w, s)), e = P.map(p => Math.hypot(p.x - w.hero.x, p.y - w.hero.y)); err.push(e.filter(x => x > 6).length / e.length); let m = 0; for (const a of P) for (const b of P) m = Math.max(m, Math.hypot(a.x - b.x, a.y - b.y)); split.push(m > 8 ? 1 : 0); }
    inner.act(w, team);
  } };
}
