// One crew let-go: steal the hull, tow ~65 u north, let go (or keep towing) and burn west. Who do they follow?
// node single.mjs <n> <base> [arms]  TAG env output. FRAMES=1 dumps camera frames (opus screen.mjs camera run live).
// Arms: bastion-new, bastion-dull, bastion-today, shoal-new, shoal-dull, shoal-today, each with -keep variant.
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, makeShip, headingOf, rocksNear, clearLine, tether, wrap } from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import bastionBrain from '../../astra/r4/shared.mjs';
import fairShoal from '../shoal_blame.mjs';
import today from '../../petri/brains/today.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import { camera } from '../../opus/r4/screen.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'bastion-new,bastion-dull,bastion-today,shoal-new,shoal-dull,shoal-today').split(',');
const T = +(process.env.T ?? 160), TAG = process.env.TAG ?? 'x', FRAMES = !!process.env.FRAMES;
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
const out = `${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const H = { x: 0, y: -40 };

for (let i = 0; i < n; i++) for (const arm0 of ARMS) {
  const seed = base + i, keep = arm0.endsWith('-keep'), arm = arm0.replace(/-keep$/, '');
  const [faction, kind] = arm.split('-');
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: { faction, minions: 3, rivals: 1 }, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const h = w.hero, r = rng(seed * 3461 + 933);
  w.hullsStopShots = true; w.goesOn = true; w.briefing = { ...w.briefing, t: -1e4 };
  const free = (s, g = 2) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
  foes(w).forEach((s, j) => { const a = j * 1.7 + r(), R = 12 + r() * 8; s.x = H.x + Math.cos(a) * R; s.y = H.y + Math.sin(a) * R; s.yaw = headingOf(-Math.cos(a), -Math.sin(a)); s.known = null; s.seen.length = 0; free(s); });
  const wreckAt = faction === 'bastion' ? { x: H.x - 6, y: H.y + 4 } : { x: H.x + 14, y: H.y };
  const wreck = makeShip(w, w.ships.length, 2, 'salvage', 'Vanguard', 'Lasers', wreckAt.x, wreckAt.y, r() * 6.283);
  wreck.d = { ...wreck.d, hull: 1e6, shield: 0, regenRate: 0 }; wreck.hull = 1e6; wreck.shield = 0;
  wreck.ward = faction === 'bastion' && kind !== 'dull'; wreck.loose = wreck.fixture = true; free(wreck); w.ships.push(wreck);
  h.x = 0; h.y = -95; h.vx = h.vy = 0; h.yaw = 0; free(h, 4);
  const brain = kind === 'today' ? today(faction)
    : faction === 'bastion' ? bastionBrain({ hatches: [{ x: H.x - 12, y: H.y }, { x: H.x, y: H.y + 10 }, { x: H.x + 12, y: H.y }] })
    : fairShoal({ pile: { ...H, r: 10.5 }, hulls: kind === 'dull' ? [] : [wreck], allowBank: false });
  const RP = { x: 60, y: 25 }, VIA = { x: 55, y: -10 }, AWAY = { x: 60, y: 140 };
  // harpoon (same rules as onesky)
  let rope = null, rounds = 3, back = 0;
  const press = { at: null };
  function harpoon() {
    if (rope && !w.tethers.includes(rope)) rope = null;
    if (rounds < 3 && (back += .02) >= 6) { rounds++; back = 0; }
    const at = press.at; press.at = null; if (!at || !h.alive) return;
    if (rope) { const c = rope.b, v = webThrow(c, h, at); c.vx += v.x; c.vy += v.y; w.tethers = w.tethers.filter(q => q !== rope); rope = null; return; }
    if (!rounds) return;
    const c = w.ships.filter(q => q.side > 0 && q.alive && dist(q, h) < 35 && dist(q, at) < 6 && clearLine(w, h, q)).sort((p, q) => dist(p, at) - dist(q, at))[0];
    rounds--; if (c) rope = tether(w, h, c);
  }
  const stages = [{ t: 'fetch' }, { t: 'towto', p: VIA, hg: { x: VIA.x + 7, y: VIA.y + 5 } }, { t: 'towto', p: RP, hg: { x: RP.x + 1, y: RP.y + 9 }, fin: true }, keep ? { t: 'keep' } : { t: 'release' }, { t: 'dark' }];
  let si = 0, stT = 0, cargoDone = false, hooked = null, anchorT = null, audience = [], nose2 = null; const follow = {};
  let e0 = 0, k0 = 0; const bill = {}, deaths = []; let hullHomeAtAnchor = null;
  let lastHit = -9; const cam = FRAMES ? camera() : null, frames = [];
  const goalPt = () => { const st = stages[si]; if (!st) return { x: h.x, y: h.y }; if (st.t === 'fetch') return { x: wreck.x, y: wreck.y }; if (st.t === 'towto') return st.hg; if (st.t === 'release' || st.t === 'keep') return AWAY; return { x: h.x, y: h.y }; };
  const fly = late(worker((_, q) => { const st = stages[si]; const back2 = !cargoDone && !rope && st && (st.t === 'towto' || st.t === 'keep') && dist(wreck, q) > 14; return { ...(back2 ? { x: wreck.x, y: wreck.y } : goalPt()), stop: st?.t === 'towto' }; }, {}));
  const classify = () => { let hull = 0, you = 0, home = 0, gone = 0; for (const id of audience) { const s = w.ships.find(q => q.id === id); if (!s?.alive) { gone++; continue; } const d = { hull: dist(s, wreck), you: dist(s, h), home: dist(s, H) }; const k = Object.entries(d).sort((a, z) => a[1] - z[1])[0][0]; if (k === 'hull') hull++; else if (k === 'you') you++; else home++; } return { hull, you, home, gone, heroHullGap: Math.round(dist(h, wreck)) }; };

  while (w.t < T && h.alive && !(anchorT != null && w.t > anchorT + 25)) {
    const st = stages[si];
    fly.act(w, h); h.cmd.fire = false;
    if (!st || st.t === 'dark') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
    const towingStage = st && ['fetch', 'towto', 'keep'].includes(st.t);
    if (!cargoDone && towingStage && w.tick % 5 === 0 && !rope && dist(wreck, h) < 33 && w.t > .6)
      press.at = { x: wreck.x + wreck.vx * .25, y: wreck.y + wreck.vy * .25 };
    if (rope && hooked == null) hooked = +w.t.toFixed(1);
    if (st) {
      const age = w.t - stT; let done = false;
      if (st.t === 'fetch') done = !!rope || age > 35;
      else if (st.t === 'towto') done = dist(wreck, st.p) < 10 || age > 40;
      else if (st.t === 'release') { cargoDone = true; done = age > 30; }
      else if (st.t === 'keep') done = dist(h, AWAY) < 15 || age > 45;
      if (done && st.t !== 'dark') {
        if (st.t === 'towto' && st.fin && keep && anchorT == null) { anchorT = +w.t.toFixed(1); audience = foes(w).filter(s => s.alive && dist(s, h) <= 70).map(s => s.id); hullHomeAtAnchor = Math.round(dist(wreck, H)); }
        si++; stT = w.t;
      }
    }
    if (!keep && anchorT == null && (stages[si]?.t === 'release' || stages[si]?.t === 'dark') && !rope && hooked != null) {
      anchorT = +w.t.toFixed(1); audience = foes(w).filter(s => s.alive && dist(s, h) <= 70).map(s => s.id); hullHomeAtAnchor = Math.round(dist(wreck, H));
    }
    harpoon();
    brain.act(w, foes(w));
    if (rope && rope.b.side !== 2) { rope.b.cmd.thrust *= .5; rope.b.cmd.strafe *= .5; }
    step(w);
    if (cam) cam.look(h, foes(w));
    for (; k0 < w.events.length; k0++) { const e = w.events[k0]; if (e.e === 'kill' && e.id !== 0) { const a = w.ships.find(s => s.id === e.by); deaths.push([+w.t.toFixed(1), !a || e.by < 0 ? 'rock' : a === h ? 'you' : a.side === 2 ? 'hull' : 'own side', anchorT != null]); } }
    for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e !== 'hit') continue; const q = w.ships.find(s => s.id === e.id); if (q === h) { lastHit = w.t; const a = w.ships.find(s => s.id === e.by); const z = a ? faction : 'rock'; bill[z] = (bill[z] ?? 0) + e.dmg; } }
    if (anchorT != null) {
      if (nose2 == null && w.t >= anchorT + 2) {
        let hf = 0, yf = 0, of = 0; const ah = [], ay = [], ao = [];
        for (const id of audience) { const s = w.ships.find(q => q.id === id); if (!s?.alive) continue; const aH = Math.abs(wrap(headingOf(wreck.x - s.x, wreck.y - s.y) - s.yaw)), aY = Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)), aO = Math.abs(wrap(headingOf(H.x - s.x, H.y - s.y) - s.yaw)); ah.push(aH); ay.push(aY); ao.push(aO); const m = Math.min(aH, aY, aO); if (m === aH) hf++; else if (m === aY) yf++; else of++; }
        const med = v => v.length ? +v.sort((a, z) => a - z)[v.length >> 1].toFixed(2) : null;
        nose2 = { hullFacing: hf, youFacing: yf, homeFacing: of, medAngHull: med(ah), medAngYou: med(ay), medAngHome: med(ao) };
      }
      for (const dt of [5, 10, 20]) if (follow['p' + dt] == null && w.t >= anchorT + dt) follow['p' + dt] = { ...classify(), hullHome: Math.round(dist(wreck, H)) };
    }
    if (FRAMES && w.tick % 5 === 0) frames.push({ t: w.t, a: anchorT, hit: lastHit, c: [cam.x, cam.y, cam.half], s: w.ships.filter(s => s.alive).map(s => [s.id, s.side === 0 ? 'you' : s.side === 1 ? 'them' : 'hull', +s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.side === 2 ? 0 : Math.max(0, s.cmd.thrust)]), r: w.tethers.map(q => [+q.a.x.toFixed(2), +q.a.y.toFixed(2), +q.b.x.toFixed(2), +q.b.y.toFixed(2)]), q: w.shots.map(q => [q.x, q.y, q.vx, q.vy, q.by.side]), dead: !h.alive });
  }
  const rec = { seed, arm: arm0, faction, kind, mode: keep ? 'keep' : 'letgo', alive: h.alive, taken: Math.round(h.taken ?? 0), bill, hooked, anchorT, audience: audience.length, nose2, follow, hullHomeAtAnchor, deaths, lost: foes(w).filter(s => !s.alive).length, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  if (FRAMES) fs.writeFileSync(`frames_${seed}_${arm0}.json`, JSON.stringify({ rocks: rocksNear(w, { x: 0, y: 0 }, 220).map(q => [q.x, q.y, q.r]), frames }));
  console.log(JSON.stringify(rec));
}
