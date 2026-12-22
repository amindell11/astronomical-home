// Rhythm: a group's belief about WHEN you can hurt it, read only from what it can see: your shots, and your silences while you had a shot.
import { clamp } from '../../petri/core.mjs';
const sig = x => 1 / (1 + Math.exp(-x));
export class Rhythm {
  /** burst: shots you fire before the gun gives out. quiet: seconds it then stays out. patience: seconds you will sit on a good shot. */
  constructor({ burst = 10, quiet = 2.5, patience = 0.5, forget = 0.7, trust = 1 } = {}) { Object.assign(this, { burst, quiet, patience, forget }); this.nb = trust; this.np = trust * 2; this.h = 0.02; this.sat = 0; this.n = 0; this.gap = 9; this.beat = 0.4; this.dry = 0; this.fooled = 0; this.read = 0; }
  last(n) { return clamp(sig((n - this.burst) / 0.8), 0.02, 0.97); }
  back(gap) { return sig((gap - this.quiet) / 0.25); }
  /** dt seconds pass. shots: how many were seen. chance: 0..1, how good a shot you had at one of us. */
  see(dt, shots, chance) {
    if (shots > 0) {
      if (this.gap > Math.max(0.7, this.beat * 2)) { // a silence just ended, so now they know which kind it was
        if (this.gap > this.quiet * 0.7 && this.gap < this.quiet * 1.8 && this.n > 2) { this.quiet += (this.gap - this.quiet) / (this.nb + 1); this.burst += (this.n - this.burst) / (this.nb + 1); this.nb = this.nb * this.forget + 1; this.read++; this.n = 0; }
        else if (this.sat > 0.2) { this.patience += (Math.min(this.sat, 4) * 1.3 - this.patience) / (this.np + 1); this.np = this.np * this.forget + 1; if (this.dry > 0.5) this.fooled++; if (this.gap > 1.2) this.n = Math.max(0, this.n - 2.4 * this.gap); }
        else if (this.gap > 1.5) this.n = 0;
      } else if (this.gap < 1) this.beat += 0.2 * (clamp(this.gap, 0.05, 1) - this.beat);
      this.n += shots; this.h = this.last(this.n); this.gap = 0; this.sat = 0;
    }
    this.gap += dt; if (this.gap > this.beat * 1.3) this.sat += dt * chance;
    const held = (1 - this.h) * Math.exp(-this.sat / Math.max(0.15, this.patience));
    this.dry = this.gap < this.beat * 1.3 ? this.h * 0.5 : this.h / (this.h + held) * (1 - this.back(this.gap));
  }
  /** Chance you cannot shoot t seconds from now, if you carry on as you usually do. */
  ahead(t) {
    if (this.gap >= this.beat * 1.3) return this.dry * (1 - this.back(this.gap + t)) / Math.max(1e-6, 1 - this.back(this.gap));
    let d = this.h * (1 - this.back(t)), alive = 1 - this.h; for (let i = 1; i * this.beat <= t; i++) { const h = this.last(this.n + i); d += alive * h * (1 - this.back(t - i * this.beat)); alive *= 1 - h; } return clamp(d, 0, 1);
  }
}
