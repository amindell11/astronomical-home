// A "reflex book": the hero's acceleration written as a weighted sum of a few directions, weights learned online by recursive least squares.
// Every weight is a scalar on a vector feature, so the book is the same whichever way the fight is facing.
import { DT, clamp } from '../../petri/core.mjs';
export const NAMES = ['hold', 'away', 'away·d', 'around', 'awayAll', 'aroundAll', 'vel', 'turn', 'rock'];
export const NF = NAMES.length, PRIOR = [0.9, 0, 0, 0, 0, 0, 0, 0, 0];
/** Vector features at hero state h, for enemy positions E [{x,y}], held acceleration (hx,hy) and nearest rock k. Fills fx, fy. */
export function features(h, E, hx, hy, rock, fx, fy) {
  let n = null, nd = 1e9, cx = 0, cy = 0;
  for (const e of E) { const d = Math.hypot(h.x - e.x, h.y - e.y); if (d < nd) { nd = d; n = e; } cx += e.x; cy += e.y; }
  fx.fill(0); fy.fill(0); fx[0] = hx; fy[0] = hy;
  if (n) {
    const ux = (h.x - n.x) / (nd || 1), uy = (h.y - n.y) / (nd || 1), g = clamp(nd / 20 - 1, -1, 2);
    fx[1] = 10 * ux; fy[1] = 10 * uy; fx[2] = 10 * g * ux; fy[2] = 10 * g * uy; fx[3] = -10 * uy; fy[3] = 10 * ux;
    cx = h.x - cx / E.length; cy = h.y - cy / E.length; const c = Math.hypot(cx, cy) || 1, s = 10 * Math.min(1, c / 10);
    fx[4] = s * cx / c; fy[4] = s * cy / c; fx[5] = -s * cy / c; fy[5] = s * cx / c;
  }
  fx[6] = h.vx / 2; fy[6] = h.vy / 2; fx[7] = -h.vy / 2; fy[7] = h.vx / 2;
  if (rock) { const dx = h.x - rock.x, dy = h.y - rock.y, d = Math.hypot(dx, dy) || 1, g = clamp(1 - (d - rock.r) / 10, 0, 1); fx[8] = 10 * g * dx / d; fy[8] = 10 * g * dy / d; }
}
export class Book {
  constructor({ memory = 15, ridge = 40, w = PRIOR } = {}) { this.w = Float64Array.from(w); this.prior = Float64Array.from(w); this.P = new Float64Array(NF * NF); for (let i = 0; i < NF; i++) this.P[i * NF + i] = 1 / ridge; this.lam = Math.exp(-0.1 / memory); this.fx = new Float64Array(NF); this.fy = new Float64Array(NF); this.K = new Float64Array(NF); this.n = 0; }
  one(f, y) { const { P, K, w } = this; let s = this.lam, e = y; for (let i = 0; i < NF; i++) { let v = 0; for (let j = 0; j < NF; j++) v += P[i * NF + j] * f[j]; K[i] = v; s += f[i] * v; e -= w[i] * f[i]; }
    for (let i = 0; i < NF; i++) w[i] += K[i] / s * e; for (let i = 0; i < NF; i++) for (let j = 0; j < NF; j++) P[i * NF + j] = (P[i * NF + j] - K[i] * K[j] / s) / this.lam;
    let tr = 0; for (let i = 0; i < NF; i++) tr += P[i * NF + i]; if (tr > 5) for (let i = 0; i < NF * NF; i++) P[i] *= 5 / tr; }
  /** Teach it one moment: features then, and the mean acceleration that followed. */
  learn(h, E, hx, hy, rock, ax, ay) { features(h, E, hx, hy, rock, this.fx, this.fy); this.one(this.fx, ax); this.one(this.fy, ay); this.n++; }
  accel(h, E, hx, hy, rock, out) { features(h, E, hx, hy, rock, this.fx, this.fy); let ax = 0, ay = 0; for (let i = 0; i < NF; i++) { ax += this.w[i] * this.fx[i]; ay += this.w[i] * this.fy[i]; } const a = Math.hypot(ax, ay); if (a > 40) { ax *= 40 / a; ay *= 40 / a; } out[0] = ax; out[1] = ay; }
}
export function push(h, ax, ay, dt, cap = 25) { const k = 1 / (1 + 0.3 * dt); h.vx = h.vx * k + ax * dt; h.vy = h.vy * k + ay * dt; const v = Math.hypot(h.vx, h.vy); if (v > cap) { h.vx *= cap / v; h.vy *= cap / v; } h.x += h.vx * dt; h.y += h.vy * dt; }
export const nearestRock = (rocks, h) => { let b = null, m = 1e9; for (const r of rocks) { const d = Math.hypot(h.x - r.x, h.y - r.y) - r.r; if (d < m) { m = d; b = r; } } return b; };
