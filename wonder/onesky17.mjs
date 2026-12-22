// Round 17: neighbours you've got used to. Same sky as onesky16 (spread .55, drift lane, side-fixed Bastion).
// cfg: base (opus veil original) | habit (veil_habit.mjs copy, habit on) | habitoff (copy, habit off) | brick suffix adds the ward plug.
// Veil opts are Opus defaults (calm 4) at patch 55 in all arms: the only difference is habituation.
// Veil: opus crew (side 1 — its brain classes side>1 ships as watchable things). Bastion: astra r4 shared (side 3). Shoal: neon round-6 shared adapter (side 4).
// Target handling follows astra/r5/sector.mjs: each crew in turn gets its nearest visible
// foreign ship swapped in as w.hero, with seen samples injected. No rule mentions another crew
// beyond the wants already shipped. Two loose hulks drift mid-field; job stops sit one per
// work area (the crossing nobody flies in this watch).
// Usage: node onesky16.mjs <seed> <seconds> <tag> [spread=.55] [cfg=base]
import fs from 'node:fs';
import { createWorld, DT, step, rng, dist, makeShip, FACTIONS, headingOf, clearLine, rocksNear } from '../petri/core.mjs';
import bastion from './bastion_shared_local.mjs';
import shoalShared from '../neon/brains/shoal_shared.mjs';
import veil, { flyFlares } from '../opus/brains/veil.mjs';
import veilHabit from './veil_habit.mjs';
import { late, worker } from '../opus/r3/pilots.mjs';

const [seed = 680201, seconds = 600, tag = 'habitsmoke', spread = .55, cfg = 'habit'] = process.argv.slice(2);
const BANK = false, BRICK = cfg.includes('brick'), CROSS = cfg.startsWith('cross');
const w = createWorld({ seed: +seed, density: .4, team: [], hullsStopShots: true });
const R = rng(+seed * 3461 + 933), h = w.hero;
if (CROSS) { h.alive = true; h.cloaked = false; h.x = -71; h.y = -135; h.yaw = 1.57; } else { h.alive = false; h.cloaked = true; h.x = 600; h.y = 600; h.hull = 1e6; h.d = { ...h.d, hull: 1e6 }; }
w.briefing = { t: -1e4, x: 600, y: 600, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
const C = { shoal: { x: -130 * +spread, y: -90 * +spread }, bastion: { x: 130 * +spread, y: -90 * +spread }, veil: { x: 0, y: 140 * +spread } };
for (const c of [...Object.values(C), { x: 0, y: 0 }]) rocksNear(w, c, 90);
const free = s => { for (let n = 0; n < 60 && rocksNear(w, s, s.d.radius + .5).length; n++) { s.x += 3; s.y += 2; } return s; };
const mk = (side, rank, f, x, y, yaw) => { const s = makeShip(w, w.ships.length, side, rank, ...FACTIONS[f][rank], x, y, yaw); free(s); w.ships.push(s); return s; };
const crewShips = (C0, side, f) => [0, 1, 2, 3].map(i => { const a = i * 1.7 + R(), r = 12 + R() * 8, s = mk(side, i === 0 ? 'rival' : 'minion', f, C0.x + Math.cos(a) * r, C0.y + Math.sin(a) * r, headingOf(C0.x - (C0.x + Math.cos(a) * r), C0.y - (C0.y + Math.sin(a) * r))); return s; });
const wreck = (x, y, vx = 0, vy = 0, ward = false) => { const s = mk(2, 'minion', 'shoal', x, y, R() * 6.28); s.rank = 'salvage'; s.vx = vx; s.vy = vy; s.ward = ward; s.loose = true; s.fixture = true; return s; };
// Sides: Veil must be 1 (opus treats side>1 ships as watchable things; side!=1 would make it watch its own mates).
const B = crewShips(C.bastion, 3, 'bastion'), S = crewShips(C.shoal, 4, 'shoal'), V = crewShips(C.veil, 1, 'veil');
const ownHulks = [0, 1, 2].map(i => { const a = R() * 6.28, r = 18 + R() * 14; return wreck(C.shoal.x + Math.cos(a) * r, C.shoal.y + Math.sin(a) * r); });
const midHulks = [wreck(-20 * +spread, 0, 2, 1), wreck(25 * +spread, 20 * +spread, -1.5, -0.5)];
const wardBody = wreck(C.bastion.x - 6, C.bastion.y + 4, 0, 0, true);
let brick = null;
if (BRICK) { const dx = -C.bastion.x, dy = -C.bastion.y, m = Math.hypot(dx, dy) || 1; brick = wreck(C.bastion.x, C.bastion.y + 10, dx / m * 1.2, dy / m * 1.2, true); brick.d = { ...brick.d, radius: 3.2, mass: 800, hull: 1e5 }; brick.hull = 1e5; }
const pile = { x: C.shoal.x, y: C.shoal.y, r: 10.5 };
const brains = [
  { name: 'bastion', side: 3, team: B, home: C.bastion, brain: bastion({ hatches: [{ x: C.bastion.x - 12, y: C.bastion.y }, { x: C.bastion.x, y: C.bastion.y + 10 }, { x: C.bastion.x + 12, y: C.bastion.y }] }) },
  { name: 'shoal', side: 4, team: S, home: C.shoal, brain: shoalShared({ pile, hulls: [...ownHulks, ...midHulks, ...(brick ? [brick] : [])], allowBank: BANK }) },
  { name: 'veil', side: 1, team: V, home: C.veil, brain: cfg.startsWith('habit') || CROSS ? veilHabit('veil', { centre: C.veil, patch: 55, habit: !cfg.includes('off'), habitTau: 3 }) : veil('veil', { centre: C.veil, patch: 55 }) },
];
const jobs = [{ ...C.shoal }, { ...C.bastion }, { ...C.veil }];
// Job 3 routes, written before running (round 16):
//  crossShort: shortest lines stop to stop, ordinary worker, nose at the goal.
//  crossAware: round the outside (waypoints pushed out to a 125 ring), every home approached
//  from its far side (approach point 28 u out from the stop, away from map centre), worker hush
//  (engines cold while a nose is on you). Neither pilot ever fires.
let crossPilot = null, crossState = null;
if (CROSS) {
  const stops = jobs.map(p => { const m = Math.hypot(p.x, p.y) || 1; return { x: p.x - p.x / m * 18, y: p.y - p.y / m * 18, stop: true, got: 0 }; }); // work-area edge, 18 u in from home centre
  const exit = { x: 0, y: 175, stop: false };
  const norm = (x, y) => { const m = Math.hypot(x, y) || 1; return { x: x / m, y: y / m }; };
  let pts = [];
  if (cfg === 'crossAware') { let cur = { x: h.x, y: h.y }; for (const st of stops) { const mid = { x: (cur.x + st.x) / 2, y: (cur.y + st.y) / 2 }, o = norm(mid.x, mid.y), so = norm(st.x, st.y); pts.push({ x: o.x * 125, y: o.y * 125, stop: false }, { x: st.x + so.x * 28, y: st.y + so.y * 28, stop: false }, st); cur = st; } pts.push(exit); }
  else pts = [...stops, exit];
  crossState = { pts, i: 0, done: false, tDone: null };
  const goal = (w2, hh) => { const p = crossState.pts[crossState.i]; if (!p) return { x: hh.x, y: hh.y, stop: true }; return { x: p.x, y: p.y, stop: !!p.stop }; };
  crossPilot = late(worker(goal, cfg === 'crossAware' ? { hush: 6 } : {}));
}
const empty = { ...w.briefing, id: -1, alive: false, cloaked: true, cmd: { fire: false }, dealt: 0, side: -1, x: 9999, y: 9999, vx: 0, vy: 0, yaw: 0, yawRate: 0, hull: 1, shield: 0, gun: { range: 1, speed: 1 }, d: { radius: 1 } };
const seen = [null, null, null];
const byId = id => w.ships.find(s => s.id === id);
function acquire(i) {
  const own = brains[i].team.filter(s => s.alive);
  if (seen[i]?.alive && own.some(s => dist(s, seen[i]) < 85)) return seen[i]; // retain chosen target until lost (astra's note: retargeting clears sight samples inside the aim delay)
  if (w.tick % 5 !== 0 && seen[i]?.alive) return seen[i];
  let best = 1e9, who = empty;
  const cand = []; for (const c of brains) { if (c === brains[i]) continue; cand.push(...c.team); } if (CROSS && h.alive) cand.push(h);
  for (const q of cand) { if (!q.alive) continue; for (const s of own) { const d = dist(s, q); if (d < 70 && d < best && clearLine(w, s, q)) { best = d; who = q; } } }
  if (seen[i] !== who) { for (const s of own) { s.seen.length = 0; s.known = null; s.seesFoe = false; } seen[i] = who; }
  return who;
}
function order(i, opp) {
  const team = brains[i].team.filter(s => s.alive); if (!team.length) return;
  const real = w.hero; w.hero = opp;
  try {
    for (const s of team) { s.seesFoe = opp.alive && dist(s, opp) < 70 && clearLine(w, s, opp); if (s.seesFoe) s.seen.push({ t: w.t, x: opp.x, y: opp.y, vx: opp.vx, vy: opp.vy, yaw: opp.yaw, yawRate: opp.yawRate }); }
    brains[i].brain.act(w, team);
  } finally { w.hero = real; }
}
const events = [], frames = [], samples = [], exchanges = []; let prevTargets = [null, null, null], prevRopes = new Set(), deliveredSet = new Set();
let e0 = 0, sid = 0; const shotsBy = {};
const cent = t => { const a = t.filter(s => s.alive); return a.length ? { x: a.reduce((x, s) => x + s.x, 0) / a.length, y: a.reduce((x, s) => x + s.y, 0) / a.length } : null; };
const ticks = Math.round(+seconds / DT);
for (let k = 0; k < ticks; k++) {
  if (crossPilot && h.alive) crossPilot.act(w, h); else h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  if (crossPilot) h.cmd.fire = false;
  const targets = [acquire(0), acquire(1), acquire(2)];
  for (let i = 0; i < 3; i++) order(i, targets[i]);
  step(w); flyFlares(w);
  { for (let i = 0; i < 3; i++) { const t = targets[i]; if (t !== prevTargets[i]) { if (t && t.alive && t.id >= 0) exchanges.push({ t: +w.t.toFixed(1), kind: 'acquire', crew: brains[i].name, toId: t.id, toSide: t.side }); prevTargets[i] = t; } }
    const keys = new Set(w.tethers.map(r => r.a.id + '>' + r.b.id));
    for (const r of w.tethers) { const kk = r.a.id + '>' + r.b.id; if (!prevRopes.has(kk)) exchanges.push({ t: +w.t.toFixed(1), kind: 'towStart', bySide: r.a.side, by: r.a.id, hull: r.b.id, hullSide: r.b.side }); }
    for (const kk of prevRopes) if (!keys.has(kk)) exchanges.push({ t: +w.t.toFixed(1), kind: 'towEnd', key: kk });
    prevRopes = keys;
    for (const m of [...midHulks, ...ownHulks, ...(brick ? [brick] : [])]) if (!deliveredSet.has(m.id) && dist(m, pile) <= pile.r) { deliveredSet.add(m.id); exchanges.push({ t: +w.t.toFixed(1), kind: 'delivered', hull: m.id }); } }
  if (crossState && !crossState.done) { const p = crossState.pts[crossState.i]; if (p) { const d = Math.hypot(h.x - p.x, h.y - p.y); if (p.stop) { if (d < 7) p.got = (p.got ?? 0) + DT; if ((p.got ?? 0) >= 3) crossState.i++; } else if (d < 9) crossState.i++; if (crossState.i >= crossState.pts.length) { crossState.done = true; crossState.tDone = +w.t.toFixed(1); } } if (!h.alive || crossState.done) { /* end promptly below via tick check */ } }
  if (crossState && (crossState.done || !h.alive)) { /* record a final frame then stop */ if (w.tick % 25 !== 0) frames.push({ t: +w.t.toFixed(1), ships: w.ships.filter(s => s.side > 0).map(s => [s.id, s.side, +s.x.toFixed(1), +s.y.toFixed(1), +s.yaw.toFixed(2), s.alive ? 1 : 0, s.cmd.fire ? 1 : 0]), ropes: [] }); break; }
  for (const q of w.shots) if (q.id >= sid) shotsBy[q.by.side] = (shotsBy[q.by.side] ?? 0) + 1;
  if (w.shots.length) sid = Math.max(sid, w.shots.at(-1).id + 1);
  for (; e0 < w.events.length; e0++) { const e = w.events[e0], q = byId(e.id), a = byId(e.by); if ((e.e === 'hit' || e.e === 'kill') && a && q && a.side !== q.side && a.side > 0 && q.side > 0) events.push({ t: +w.t.toFixed(1), e: e.e, bySide: a.side, idSide: q.side, by: e.by, id: e.id, dmg: e.dmg ?? null }); }
  if (w.tick % 50 === 0) {
    const cs = brains.map(b => cent(b.team));
    const pair = {};
    for (let i = 0; i < 3; i++) for (let j = i + 1; j < 3; j++) { let m = 1e9; for (const a of brains[i].team) for (const b of brains[j].team) if (a.alive && b.alive) m = Math.min(m, dist(a, b)); pair[brains[i].name[0] + brains[j].name[0]] = m === 1e9 ? null : +m.toFixed(0); }
    samples.push({ t: +w.t.toFixed(0), pairMin: pair, stray: Object.fromEntries(brains.map(b => [b.name, b.team.filter(s => s.alive && dist(s, b.home) > 80).length])), maxHome: Object.fromEntries(brains.map(b => [b.name, Math.round(Math.max(0, ...b.team.filter(s => s.alive).map(s => dist(s, b.home))))])), alive: Object.fromEntries(brains.map(b => [b.name, b.team.filter(s => s.alive).length])), crossTow: w.tethers.filter(t => t.a.side !== t.b.side).map(t => [t.a.side, t.b.side, t.b.id]), mid: midHulks.map(m => [Math.round(m.x), Math.round(m.y), m.alive ? 1 : 0]), veilThings: brains[2].brain.net ? [...brains[2].brain.net.things.keys()] : null, veilDoubtYou: brains[2].brain.doubt ? +brains[2].brain.doubt(w).toFixed(1) : null, brick: brick ? [Math.round(brick.x), Math.round(brick.y), brick.alive ? 1 : 0] : null, banked: brains[1].brain.stats ? brains[1].brain.stats().bankedShips : null });
  }
  if (w.tick % 25 === 0) frames.push({ t: +w.t.toFixed(1), ships: [...(CROSS ? [[0, 0, +h.x.toFixed(1), +h.y.toFixed(1), +h.yaw.toFixed(2), h.alive ? 1 : 0, 0]] : []), ...w.ships.filter(s => s.side > 0).map(s => [s.id, s.side, +s.x.toFixed(1), +s.y.toFixed(1), +s.yaw.toFixed(2), s.alive ? 1 : 0, s.cmd.fire ? 1 : 0])], ropes: w.tethers.map(t => [t.a.id, t.b.id]) });
}
const out = { seed: +seed, seconds: +seconds, spread: +spread, cfg, centres: C, jobs, events, exchanges, shotsBy, samples, losses: Object.fromEntries(brains.map(b => [b.name, b.team.filter(s => !s.alive).length])), aliveEnd: Object.fromEntries(brains.map(b => [b.name, b.team.filter(s => s.alive).length])), midEnd: midHulks.map(m => ({ x: Math.round(m.x), y: Math.round(m.y), alive: m.alive, dPile: Math.round(dist(m, pile)), dBastion: Math.round(dist(m, C.bastion)), dVeil: Math.round(dist(m, C.veil)) })), brickEnd: brick ? { x: Math.round(brick.x), y: Math.round(brick.y), alive: brick.alive, dHatch: Math.round(Math.hypot(brick.x - C.bastion.x, brick.y - (C.bastion.y + 10))), dPile: Math.round(dist(brick, pile)) } : null, midIds: midHulks.map(m => m.id), brickId: brick ? brick.id : null, crewIds: Object.fromEntries(brains.map(b => [b.name, b.team.map(s => s.id)])), ownEnd: ownHulks.map(m => Math.round(dist(m, pile))), shoalStats: brains[1].brain.stats ? brains[1].brain.stats() : null, cross: crossState ? { ok: crossState.done && h.alive, done: crossState.done, tDone: crossState.tDone, tEnd: +w.t.toFixed(1), taken: Math.round(h.taken), heroAlive: h.alive, stopsDone: crossState.pts.filter(p => p.stop && (p.got ?? 0) >= 3).length, route: crossState.pts.map(p => [Math.round(p.x), Math.round(p.y), p.stop ? 1 : 0]) } : null };
fs.mkdirSync(new URL('./onesky/', import.meta.url), { recursive: true });
fs.writeFileSync(new URL(`./onesky/${tag}.json`, import.meta.url), JSON.stringify(out, null, 1));
fs.writeFileSync(new URL(`./onesky/${tag}_frames.json`, import.meta.url), JSON.stringify(frames));
console.log(tag, 'events', events.length, 'kills', events.filter(e => e.e === 'kill').length, 'shotsBy', JSON.stringify(shotsBy), 'losses', JSON.stringify(out.losses), 'midEnd', JSON.stringify(out.midEnd), 'ownPileDist', JSON.stringify(out.ownEnd));
const mins = {}; for (const s of samples) for (const [k, v] of Object.entries(s.pairMin)) if (v !== null) mins[k] = Math.min(mins[k] ?? 1e9, v);
console.log('minPairDist', JSON.stringify(mins), 'maxStray', JSON.stringify(Object.fromEntries(['bastion', 'shoal', 'veil'].map(n => [n, Math.max(0, ...samples.map(s => s.stray[n]))]))), 'crossTowSamples', samples.filter(s => s.crossTow.length).length);
