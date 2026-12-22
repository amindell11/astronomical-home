// The Choral: today's planner, actuation gated by a per-ship phase. Coupling is pulse-coupled
// through perception only — a perceived muzzle flash (shot spawned within sight, clear line,
// anybody's) kicks the phase by -eps*sin(2pi*phi); hits/kills nearby kick harder. Nobody reads
// another ship's clock. mode: 'choral' | 'deaf' (eps 0) | 'metronome' (one shared phase, deaf).
import { dist, clearLine, SIGHT, DT } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';

const DUTY = 0.35;            // gun may fire in the first 35% of the cycle after the peak
const TAU = 2 * Math.PI;
const periodOf = id => 1.85 + 0.1 * ((id * 37) % 4);   // 1.85..2.15 s, fixed per ship

export default function choral({ mode = 'choral', floor = 0.3, eps = 0.06, epsHit = 0.15 } = {}) {
  const inner = today('shoal');
  const clocks = new Map();   // id -> {phi, T}
  let shared = 0.13;          // metronome phase
  const seenShots = new Set();
  let evIdx = 0;
  const kick = (c, e) => { c.phi = ((c.phi - e * Math.sin(TAU * c.phi)) % 1 + 1) % 1; };
  return {
    name: 'choral:' + mode,
    clocks,
    act(w, team) {
      for (const s of team) if (!clocks.has(s.id)) clocks.set(s.id, { phi: (s.id * 0.618) % 1, T: periodOf(s.id) });
      // advance
      if (mode === 'metronome') shared = (shared + DT / 2.0) % 1;
      else for (const s of team) { const c = clocks.get(s.id); c.phi = (c.phi + DT / c.T) % 1; }
      // coupling through perceived events since last tick
      if (mode === 'choral') {
        for (const q of w.shots) {
          if (seenShots.has(q.id)) continue; seenShots.add(q.id);
          for (const s of team) {
            if (!s.alive || q.by === s) continue;
            if (dist(s, q) <= SIGHT && clearLine(w, s, q)) kick(clocks.get(s.id), eps);
          }
        }
        for (; evIdx < w.events.length; evIdx++) {
          const e = w.events[evIdx];
          if (e.e !== 'hit' && e.e !== 'kill') continue;
          const at = e.e === 'kill' ? e : w.ships.find(s => s.id === e.id);
          if (!at) continue;
          for (const s of team) {
            if (!s.alive || s.id === e.id) continue;
            const d = dist(s, at);
            if (d <= SIGHT) kick(clocks.get(s.id), epsHit / (1 + d / 20));
          }
        }
      } else {
        for (const q of w.shots) seenShots.add(q.id);
        evIdx = w.events.length;
      }
      inner.act(w, team);
      for (const s of team) {
        const phi = mode === 'metronome' ? shared : clocks.get(s.id).phi;
        if (phi >= DUTY) s.cmd.fire = false;
        const g = floor + (1 - floor) * (0.5 + 0.5 * Math.cos(TAU * phi));
        s.cmd.thrust *= g; s.cmd.strafe *= g;
      }
    },
  };
}
