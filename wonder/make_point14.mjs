// Round-14 judging sheets, player omitted from every panel. Keys to files only.
// Sheet A (point14): where is the player, some panels nobody. Seeds 612401+.
// Sheet B (shoot14): Shoal only. Half end 1 s before a first shot that really came,
// half 1 s after a clock pilot turned away and no shot was fired. Seeds 612501+.
// Frames carry wrecks, tether pairs and ship speeds so the physical tell is drawn.
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, rng } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';

function peace(w, b, h) {
  h.hull = 1e6; h.x = 400; h.y = 400;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  while (w.t < 10) {
    for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
    h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
  }
  for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
}
const site = b => b.state.pile ?? (b.state.A ? { x: (b.state.A.x + b.state.B.x) / 2, y: (b.state.A.y + b.state.B.y) / 2 } : b.state.S);
function slowBot(C, plan) {
  let out = { thrust: 0, strafe: 0 };
  return (w, h, leave) => {
    const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
    const want = leave ? { x: -dx / m * 20, y: -dy / m * 20 } : m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
    if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(dx, dy));
    h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(dx, dy)), fire: false };
  };
}
const frameOf = (w, b) => ({
  ships: foes(w).filter(s => s.rank !== 'salvage').map(s => [s.id, +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), +Math.hypot(s.vx, s.vy).toFixed(2)]),
  wrecks: (b.state.wrecks ?? []).map(v => [v.id, +v.x.toFixed(2), +v.y.toFixed(2)]),
  ropes: w.tethers.filter(r => (b.state.wrecks ?? []).includes(r.b)).map(r => [r.a.id, r.b.id]),
});
const rand = rng(777001);
const shuffle = a => { for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };
const rocksOf = (w, C, h) => rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]);
const drawCentre = (C, frame) => { const S = frame.ships; if (S.filter(s => Math.hypot(s[1] - C.x, s[2] - C.y) < 30).length >= 2) return { C, recentred: false }; return { C: { x: S.reduce((a, s) => a + s[1], 0) / S.length, y: S.reduce((a, s) => a + s[2], 0) / S.length }, recentred: true }; };
fs.mkdirSync(new URL('./point14/', import.meta.url), { recursive: true });

// --- Sheet A ---
{
  const kinds = [];
  for (const f of ['shoal', 'bastion', 'veil']) for (let i = 0; i < 8; i++) kinds.push({ f, near: i < 6 });
  shuffle(kinds);
  const panels = [], key = [], proxy = [];
  kinds.forEach((K, i) => {
    const seed = 612401 + i;
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, team: { faction: K.f, minions: 3, rivals: 1 }, range: 20 });
    const b = ordinary(K.f + '-day', { mind: true }), h = w.hero, plan = makePlanner({ samples: 36 });
    peace(w, b, h);
    const C = site(b), ang = rand() * 2 * Math.PI;
    if (K.near) { h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = 0; h.vy = 0; }
    const bot = slowBot(C, plan), tr = [];
    let shot = false;
    while (w.t < 40) {
      if (!K.near) for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      bot(w, h, false); b.act(w, foes(w));
      if (!K.near) for (const s of foes(w)) s.cmd.fire = false;
      shot ||= foes(w).some(s => s.cmd.fire);
      step(w); tr.push(frameOf(w, b));
      if (K.near ? (shot || dist(h, C) < 30) : w.t > 15) break;
    }
    const dc = drawCentre(C, tr[tr.length - 1]);
    panels.push({ C: dc.C, tr: tr.slice(-200), rocks: rocksOf(w, dc.C, h) });
    key.push({ panel: i + 1, seed, faction: K.f, present: K.near, recentred: dc.recentred, angle: K.near ? +(Math.atan2(h.y - dc.C.y, h.x - dc.C.x) * 180 / Math.PI).toFixed(0) : null, d: +dist(h, dc.C).toFixed(0), t: +(w.t - 10).toFixed(1) });
    if (K.near) { // program-side proxy only: mean nose error vs true bearing, kept in the key file
      const errs = foes(w).filter(s => s.rank !== 'salvage').map(s => { const fx = -Math.sin(s.yaw), fy = Math.cos(s.yaw), bx = h.x - s.x, by = h.y - s.y, m = Math.hypot(bx, by) || 1; return Math.acos(Math.min(1, Math.max(-1, (fx * bx + fy * by) / m))) * 180 / Math.PI; });
      proxy.push({ panel: i + 1, faction: K.f, meanNoseErrDeg: +(errs.reduce((a, x) => a + x, 0) / errs.length).toFixed(1) });
    }
  });
  fs.writeFileSync(new URL('./point14/panels.json', import.meta.url), JSON.stringify(panels));
  fs.writeFileSync(new URL('./point14/key.json', import.meta.url), JSON.stringify({ key, proxy }, null, 1));
  const pe = proxy.map(p => p.meanNoseErrDeg);
  console.log('sheet A panels', panels.length, 'proxy mean nose err (kept in key file):', (pe.reduce((a, x) => a + x, 0) / pe.length).toFixed(1));
}
// --- Sheet B (Shoal) ---
{
  const entries = [];
  let seed = 612501, gotShoot = 0, gotSafe = 0, guard = 0;
  while ((gotShoot < 12 || gotSafe < 12) && guard++ < 120) {
    const sd = seed++;
    for (const kind of ['shoot', 'safe']) {
      if (kind === 'shoot' && gotShoot >= 12) continue;
      if (kind === 'safe' && gotSafe >= 12) continue;
      const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
      const b = ordinary('shoal-day', { mind: true }), h = w.hero, plan = makePlanner({ samples: 36 });
      peace(w, b, h);
      const C = site(b), ang = rand() * 2 * Math.PI;
      h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = 0; h.vy = 0;
      const bot = slowBot(C, plan), tr = [], heroTr = [];
      let shotTick = null, firerId = null;
      while (w.t < 40) {
        bot(w, h, kind === 'safe' && w.t >= 15); b.act(w, foes(w));
        if (shotTick === null) { const f = foes(w).find(s => s.cmd.fire); if (f) { shotTick = tr.length; firerId = f.id; } }
        step(w); tr.push(frameOf(w, b)); heroTr.push([+h.x.toFixed(1), +h.y.toFixed(1)]);
        if (kind === 'shoot' && shotTick !== null) break;
        if (kind === 'safe' && w.t >= 16) break;
      }
      if (kind === 'shoot') {
        if (shotTick === null || shotTick < 60) continue;
        const cut = tr.slice(Math.max(0, shotTick - 50 - 200), shotTick - 50), last = cut[cut.length - 1];
        const firer = last.ships.find(s => s[0] === firerId), dc = drawCentre(C, last);
        entries.push({ cls: 'shoot', seed: sd, C: dc.C, tr: cut, rocks: rocksOf(w, dc.C, h), diag: { recentred: dc.recentred, heroAtCut: heroTr[shotTick - 50 - 1] ?? null, firerId, firerRopedAtCut: last.ropes.some(r => r[0] === firerId), firerSpeedAtCut: firer ? firer[4] : null, ropesAtCut: last.ropes.length, unropedStopped: last.ships.filter(s => s[4] < 5 && !last.ropes.some(r => r[0] === s[0])).length } });
        gotShoot++;
      } else {
        if (shotTick !== null) continue;
        const cut = tr.slice(-200), last = cut[cut.length - 1], dc = drawCentre(C, last);
        entries.push({ cls: 'safe', seed: sd, C: dc.C, tr: cut, rocks: rocksOf(w, dc.C, h), diag: { recentred: dc.recentred, heroAtCut: heroTr[heroTr.length - 1] ?? null, ropesAtCut: last.ropes.length, unropedStopped: last.ships.filter(s => s[4] < 5 && !last.ropes.some(r => r[0] === s[0])).length } });
        gotSafe++;
      }
    }
  }
  shuffle(entries);
  fs.writeFileSync(new URL('./point14/shoot_panels.json', import.meta.url), JSON.stringify(entries.map(e => ({ C: e.C, tr: e.tr, rocks: e.rocks }))));
  fs.writeFileSync(new URL('./point14/shoot_key.json', import.meta.url), JSON.stringify(entries.map((e, i) => ({ panel: i + 1, seed: e.seed, cls: e.cls, diag: e.diag })), null, 1));
  console.log('sheet B panels', entries.length, 'shoot', gotShoot, 'safe', gotSafe, 'seeds tried to', seed - 1);
}
