// Two judging sheets in the lead's point-test shape, player omitted from every panel.
// Sheet A: where is the player (some panels nobody). Sheet B: about to shoot in 1 s, or turned away in time.
// Keys go to files only. Seeds 610601+ (A) and 610701+ (B).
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
function site(b, w) {
  const S = b.state;
  return S.pile ?? (S.A ? { x: (S.A.x + S.B.x) / 2, y: (S.A.y + S.B.y) / 2 } : S.S);
}
function slowBot(C, plan) {
  let out = { thrust: 0, strafe: 0 };
  return (w, h, leave) => {
    const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
    const want = leave ? { x: -dx / m * 20, y: -dy / m * 20 } : m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 };
    if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(dx, dy));
    h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(dx, dy)), fire: false };
  };
}
const frameOf = w => foes(w).filter(s => s.rank !== 'salvage').map(s => [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.rank]);
const rand = rng(424242);
const shuffle = a => { for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };

// --- Sheet A: where is the player ---
{
  const kinds = [];
  for (const f of ['shoal', 'bastion', 'veil']) for (let i = 0; i < 8; i++) kinds.push({ f, near: i < 6 });
  shuffle(kinds);
  const panels = [], key = [];
  kinds.forEach((K, i) => {
    const w = createWorld({ seed: 610601 + i, density: 0.35, aimLoose: 1.8, team: { faction: K.f, minions: 3, rivals: 1 }, range: 20 });
    const b = ordinary(K.f + '-day', { mind: true }), h = w.hero, plan = makePlanner({ samples: 36 });
    peace(w, b, h);
    const C = site(b, w), ang = rand() * 2 * Math.PI;
    if (K.near) { h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = 0; h.vy = 0; }
    const bot = slowBot(C, plan), tr = [];
    let shot = false;
    while (w.t < 40) {
      if (!K.near) for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      bot(w, h, false); b.act(w, foes(w));
      if (!K.near) for (const s of foes(w)) s.cmd.fire = false;
      shot ||= foes(w).some(s => s.cmd.fire);
      step(w); tr.push(frameOf(w));
      if (K.near ? (shot || dist(h, C) < 30) : w.t > 15) break;
    }
    panels.push({ C, tr: tr.slice(-200), rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]) });
    key.push({ panel: i + 1, faction: K.f, present: K.near, angle: K.near ? +(Math.atan2(h.y - C.y, h.x - C.x) * 180 / Math.PI).toFixed(0) : null, d: +dist(h, C).toFixed(0), t: +(w.t - 10).toFixed(1) });
  });
  fs.mkdirSync(new URL('./point/', import.meta.url), { recursive: true });
  fs.writeFileSync(new URL('./point/panels.json', import.meta.url), JSON.stringify(panels));
  fs.writeFileSync(new URL('./point/key.json', import.meta.url), JSON.stringify(key));
  console.log('sheet A panels', panels.length);
}
// --- Sheet B: about to shoot, or not ---
{
  const entries = [];
  let seed = 610701;
  for (const f of ['shoal', 'bastion', 'veil']) {
    let gotShoot = 0, gotSafe = 0, guard = 0;
    while ((gotShoot < 4 || gotSafe < 4) && guard++ < 40) {
      const sd = seed++;
      for (const kind of ['shoot', 'safe']) {
        if (kind === 'shoot' && gotShoot >= 4) continue;
        if (kind === 'safe' && gotSafe >= 4) continue;
        const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, team: { faction: f, minions: 3, rivals: 1 }, range: 20 });
        const b = ordinary(f + '-day', { mind: true }), h = w.hero, plan = makePlanner({ samples: 36 });
        peace(w, b, h);
        const C = site(b, w), ang = rand() * 2 * Math.PI;
        h.x = C.x + Math.cos(ang) * 65; h.y = C.y + Math.sin(ang) * 65; h.vx = 0; h.vy = 0;
        const bot = slowBot(C, plan), tr = [];
        let shotTick = null;
        while (w.t < 40) {
          bot(w, h, kind === 'safe' && w.t >= 15); b.act(w, foes(w));
          if (shotTick === null && foes(w).some(s => s.cmd.fire)) shotTick = tr.length;
          step(w); tr.push(frameOf(w));
          if (kind === 'shoot' && shotTick !== null) break;
          if (kind === 'safe' && w.t >= 16) break;
        }
        if (kind === 'shoot') {
          if (shotTick === null || shotTick < 60) continue;
          entries.push({ f, cls: 'shoot', C, tr: tr.slice(Math.max(0, shotTick - 50 - 200), shotTick - 50), rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]) });
          gotShoot++;
        } else {
          if (shotTick !== null) continue;
          entries.push({ f, cls: 'safe', C, tr: tr.slice(-200), rocks: rocksNear(w, { x: C.x, y: C.y, vx: 0, vy: 0, d: h.d }, 60).map(q => [q.x, q.y, q.r]) });
          gotSafe++;
        }
      }
    }
    console.log('sheet B', f, 'shoot', gotShoot, 'safe', gotSafe, 'seeds tried to', seed - 1);
  }
  shuffle(entries);
  fs.writeFileSync(new URL('./point/shoot_panels.json', import.meta.url), JSON.stringify(entries.map(e => ({ C: e.C, tr: e.tr, rocks: e.rocks }))));
  fs.writeFileSync(new URL('./point/shoot_key.json', import.meta.url), JSON.stringify(entries.map((e, i) => ({ panel: i + 1, faction: e.f, cls: e.cls }))));
  console.log('sheet B panels', entries.length);
}
