// Shared pieces: today's squad cost with a pluggable belief about where the hero goes, and hero-on-rails replay.
import os from 'node:os';
import { DT, SHIPS, createWorld, makePlanner, safety, rocksNear, perceive, headingOf, aimYaw, wrap, clearLine, clamp, dist, nose, lead, step, foes } from '../../petri/core.mjs';
try { os.setPriority(process.pid, 10); } catch {}
export const W = {
  shoal:   { ring: 1.6, R: 21.5, curl: 0,    spread: 1.8, width: 0.72, orbit: 2.8, orbitV: 20, align: 2, herd: 0.25, expose: 2.4, exposeW: 0.55, cover: 0,   ribbon: 0 },
  bastion: { ring: 2.2, R: 19,   curl: 3.5,  spread: 2.6, width: 0.62, orbit: 0,   orbitV: 18, align: 0, herd: 1.8,  expose: 0,   exposeW: 0.6,  cover: 0,   ribbon: 1.5 },
  veil:    { ring: 2.2, R: 28,   curl: -5.5, spread: 4.5, width: 0.95, orbit: 0,   orbitV: 18, align: 0, herd: 0,    expose: 4,   exposeW: 0.7,  cover: 2.6, ribbon: 0 },
};
const RAD = Math.PI / 180;
/** Today's squad cost against a track of hero states [{x,y,vx,vy,yaw}] per planner step. */
export function squadCost(c, w, s, track, mates, rocks) {
  const R0 = Math.min(c.R, s.gun.range * 0.8), ready = !(s.gun.locked || s.gun.reloading > 0);
  return (q, k) => {
    const e = track[k], sp = Math.hypot(e.vx, e.vy), esc = Math.atan2(e.vy, e.vx), rx = q.x - e.x, ry = q.y - e.y, r = Math.hypot(rx, ry) || 1e-6, a = Math.atan2(ry, rx);
    let R = ready ? R0 : c.R; if (sp > 1.5) R = Math.max(8, R - c.curl * Math.cos(a - esc));
    let J = c.ring * ((r - R) / 9) ** 2, near = 1e9;
    for (const o of mates) { const g = o.path[k], d = wrap(a - Math.atan2(g.y - e.y, g.x - e.x)) / c.width; J += c.spread * Math.exp(-0.5 * d * d); near = Math.min(near, Math.hypot(q.x - g.x, q.y - g.y));
      if (c.align) { const v = Math.hypot(q.vx, q.vy), gv = Math.hypot(g.vx, g.vy); if (v > 1 && gv > 0.1) J += c.align / mates.length * 0.5 * (1 - (q.vx * g.vx + q.vy * g.vy) / (v * gv)); } }
    if (c.ribbon && near < 1e8) J += c.ribbon * (Math.max(0, near - 15.5) / 10) ** 2;
    if (c.herd && sp > 1.5) J += c.herd * 0.5 * (1 - Math.cos(a - esc));
    if (c.orbit) { const vt = ((q.vx - e.vx) * -ry + (q.vy - e.vy) * rx) / r; J += c.orbit * ((Math.abs(vt) - c.orbitV) / c.orbitV) ** 2; }
    if (c.expose) { const off = Math.abs(wrap(headingOf(rx, ry) - e.yaw)) / c.exposeW; J += c.expose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off); }
    if (c.cover) { let best = 0; for (const o of rocks) { const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1, f = (L - o.r - 5.5) / 4.5, hx = e.x - o.x, hy = e.y - o.y; best = Math.max(best, Math.exp(-0.5 * f * f) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1)); } J += c.cover * (1 - best); }
    return J + safety(q, k, s, rocks, mates);
  };
}
/** Held-control estimate, like the game since #2236: body-frame acceleration and turn rate from the last 0.16 s of what the ship saw. */
export function holdEstimate(w, s) {
  const p = perceive(w, s), back = Math.round(s.aim.delay / DT), i = w.heroTrail.length - 1 - back, h1 = w.heroTrail[i], h0 = w.heroTrail[i - 8];
  if (!h1 || !h0) return { ...p, af: 0, al: 0, yr: 0 };
  const d = w.hero.d.linearDrag, ax = (h1.vx - h0.vx) / (8 * DT) + d * h1.vx, ay = (h1.vy - h0.vy) / (8 * DT) + d * h1.vy, sn = Math.sin(h1.yaw), cs = Math.cos(h1.yaw);
  return { x: h1.x, y: h1.y, vx: h1.vx, vy: h1.vy, yaw: h1.yaw, af: clamp(-sn * ax + cs * ay, -36, 36), al: clamp(cs * ax + sn * ay, -23, 23), yr: h1.yawRate, age: Math.min(s.aim.delay, w.t) };
}
/** Roll an estimate forward to each time in ts (seconds from now). */
export function rollHold(e, ts, d) {
  const out = []; let { x, y, vx, vy, yaw } = e, t = -(e.age ?? 0); const h = 0.04;
  for (const T of ts) {
    while (t < T - 1e-9) { const u = Math.min(h, T - t), sn = Math.sin(yaw), cs = Math.cos(yaw), k = 1 / (1 + d.linearDrag * u);
      vx = vx * k + (-sn * e.af + cs * e.al) * u; vy = vy * k + (cs * e.af + sn * e.al) * u; const v = Math.hypot(vx, vy); if (v > d.maxSpeed) { vx *= d.maxSpeed / v; vy *= d.maxSpeed / v; }
      x += vx * u; y += vy * u; yaw += e.yr * u; t += u; }
    out.push({ x, y, vx, vy, yaw });
  }
  return out;
}
export const lineTrack = (p, ts) => ts.map(t => ({ x: p.x + p.vx * t, y: p.y + p.vy * t, vx: p.vx, vy: p.vy, yaw: p.yaw }));
/** Aim at where `at(t)` says the hero will be when the bullet lands. Same wander as Petri's gunner. */
export function gunnerAt(w, s, at) {
  const g = s.gun, A = s.aim; A.tracked = s.seesFoe ? A.tracked + DT : 0;
  A.wx += (-A.wx * DT / 0.5) + Math.sqrt(2 * DT / 0.5) * w.rand.gauss();
  const size = (A.start + (A.wander - A.start) * Math.min(1, A.tracked / A.tighten)) * 0.5 * RAD;
  let L;
  if (g.kind === 'rail') L = at(g.charging > 0 ? Math.max(0, g.charge - g.charging) : g.charge);
  else { let t = 0; L = at(0); for (let i = 0; i < 4; i++) { t = Math.hypot(L.x - s.x - s.vx * t, L.y - s.y - s.vy * t) / g.speed; L = at(t); } L = { x: L.x - s.vx * t, y: L.y - s.vy * t }; }
  const now = at(0), head = headingOf(L.x - s.x, L.y - s.y) + A.wx * size; s.cmd.yaw = aimYaw(s, head);
  const D = dist(s, now), off = Math.abs(wrap(head - s.yaw)), n = nose(s);
  let ok = s.seesFoe && D < g.range * 0.95 && off < Math.max(3 * RAD, Math.atan(1.6 / D));
  if (ok) for (const o of w.ships) if (o.alive && o.side === s.side && o !== s) { const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y; if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { ok = false; break; } }
  s.cmd.fire = ok || (g.kind === 'rail' && g.charging > 0);
}
export const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
export const sem = a => { const m = mean(a); return Math.sqrt(a.reduce((x, y) => x + (y - m) ** 2, 0) / (a.length - 1) / a.length); };
