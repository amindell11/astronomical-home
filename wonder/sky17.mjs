// Round 17 one sky on petri/sky.mjs (astra's shared sight; it landed in time).
// Same scene as onesky17.mjs (spread .55, drift lane, sides veil1/bastion3/shoal4) but the sky
// owns sight/targets: every crew is told about everyone it can see via w.contacts.
// Rules per lead round-17 note: bump 'game', heals 'all', wrecks 'soft'.
// cfg: base (opus veil) | habit | habitoff | brick suffix. Veil opts are Opus defaults (calm 4) at patch 55.
// Usage: node sky17.mjs <seed> <seconds> <tag> [spread=.55] [cfg=habit]
import fs from 'node:fs';
import { createWorld, DT, rng, dist, makeShip, FACTIONS, headingOf, rocksNear } from '../petri/core.mjs';
import { createSky } from '../petri/sky.mjs';
import bastion from '../astra/r4/shared.mjs';
import shoalShared from '../neon/brains/shoal_shared.mjs';
import veil, { flyFlares, inCone } from '../opus/brains/veil.mjs';
import veilHabit from './veil_habit.mjs';

const [seed = 680201, seconds = 600, tag = 'sky17smoke', spread = .55, cfg = 'habit'] = process.argv.slice(2);
const BRICK = cfg.includes('brick');
const w = createWorld({ seed: +seed, density: .4, team: [], hullsStopShots: true, bump: 'game', heals: 'all', wrecks: 'soft' });
const R = rng(+seed * 3461 + 933), h = w.hero;
h.alive = false; h.cloaked = true; h.x = 600; h.y = 600; h.hull = 1e6; h.d = { ...h.d, hull: 1e6 };
w.briefing = { t: -1e4, x: 600, y: 600, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
const C = { shoal: { x: -130 * +spread, y: -90 * +spread }, bastion: { x: 130 * +spread, y: -90 * +spread }, veil: { x: 0, y: 140 * +spread } };
for (const c of [...Object.values(C), { x: 0, y: 0 }]) rocksNear(w, c, 90);
const free = s => { for (let n = 0; n < 60 && rocksNear(w, s, s.d.radius + .5).length; n++) { s.x += 3; s.y += 2; } return s; };
const mk = (side, rank, f, x, y, yaw) => { const s = makeShip(w, w.ships.length, side, rank, ...FACTIONS[f][rank], x, y, yaw); free(s); w.ships.push(s); return s; };
const crewShips = (C0, side, f) => [0, 1, 2, 3].map(i => { const a = i * 1.7 + R(), r = 12 + R() * 8; return mk(side, i === 0 ? 'rival' : 'minion', f, C0.x + Math.cos(a) * r, C0.y + Math.sin(a) * r, headingOf(-Math.cos(a), -Math.sin(a))); });
const wreck = (x, y, vx = 0, vy = 0, ward = false) => { const s = mk(2, 'minion', 'shoal', x, y, R() * 6.28); s.rank = 'salvage'; s.vx = vx; s.vy = vy; s.ward = ward; s.loose = true; s.fixture = true; return s; };
const B = crewShips(C.bastion, 3, 'bastion'), S = crewShips(C.shoal, 4, 'shoal'), V = crewShips(C.veil, 1, 'veil');
const ownHulks = [0, 1, 2].map(() => { const a = R() * 6.28, r = 18 + R() * 14; return wreck(C.shoal.x + Math.cos(a) * r, C.shoal.y + Math.sin(a) * r); });
const midHulks = [wreck(-20 * +spread, 0, 2, 1), wreck(25 * +spread, 20 * +spread, -1.5, -0.5)];
const wardBody = wreck(C.bastion.x - 6, C.bastion.y + 4, 0, 0, true);
let brick = null;
if (BRICK) { const dx = -C.bastion.x, dy = -C.bastion.y, m = Math.hypot(dx, dy) || 1; brick = wreck(C.bastion.x, C.bastion.y + 10, dx / m * 1.2, dy / m * 1.2, true); brick.d = { ...brick.d, radius: 3.2, mass: 800, hull: 1e5 }; brick.hull = 1e5; }
const pile = { x: C.shoal.x, y: C.shoal.y, r: 10.5 };
const veilBrain = cfg.startsWith('habit') ? veilHabit('veil', { centre: C.veil, patch: 55, habit: !cfg.includes('off'), habitTau: 1.2 }) : veil('veil', { centre: C.veil, patch: 55 });
const crews = [
  { name: 'bastion', team: B, brain: bastion({ hatches: [{ x: C.bastion.x - 12, y: C.bastion.y }, { x: C.bastion.x, y: C.bastion.y + 10 }, { x: C.bastion.x + 12, y: C.bastion.y }] }) },
  { name: 'shoal', team: S, brain: shoalShared({ pile, hulls: [...ownHulks, ...midHulks, ...(brick ? [brick] : [])], allowBank: false }) },
  { name: 'veil', team: V, brain: veilBrain, sight: (w2, s, q) => inCone(s, q) },
];
const homes = { bastion: C.bastion, shoal: C.shoal, veil: C.veil };
const sky = createSky(w, crews);
const byId = id => w.ships.find(s => s.id === id);
const events = [], frames = [], samples = [], exchanges = [];
let e0 = 0, sid = 0, prevRopes = new Set(); const shotsBy = {}, deliveredSet = new Set(), deathCauses = [];
let prevFocus = new Map();
const ticks = Math.round(+seconds / DT);
for (let k = 0; k < ticks; k++) {
  h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  sky.act(); sky.step(); flyFlares(w);
  for (const q of w.shots) if (q.id >= sid) shotsBy[q.by.side] = (shotsBy[q.by.side] ?? 0) + 1;
  if (w.shots.length) sid = Math.max(sid, w.shots.at(-1).id + 1);
  for (; e0 < w.events.length; e0++) { const e = w.events[e0], q = byId(e.id), a = byId(e.by); if (e.e === 'kill' && q) deathCauses.push({ t: +w.t.toFixed(1), id: e.id, side: q.side, cause: e.by < 0 || !a ? 'rock' : a.side === 2 ? 'wreck' : 'gun', by: e.by, bySide: a ? a.side : -1 }); if ((e.e === 'hit' || e.e === 'kill') && a && q && a.side !== q.side && a.side > 0 && q.side > 0) events.push({ t: +w.t.toFixed(1), e: e.e, bySide: a.side, idSide: q.side, by: e.by, id: e.id, dmg: e.dmg ?? null }); }
  for (const c of crews) for (const s of c.team) { const t = sky.target(s); const key = s.id; if (t && t.id >= 0 && prevFocus.get(key) !== t.id) exchanges.push({ t: +w.t.toFixed(1), kind: 'acquire', crew: c.name, ship: s.id, toId: t.id, toSide: t.worldSide ?? t.side }); prevFocus.set(key, t ? t.id : null); }
  { const keys = new Set(w.tethers.map(r => r.a.id + '>' + r.b.id));
    for (const r of w.tethers) { const kk = r.a.id + '>' + r.b.id; if (!prevRopes.has(kk)) exchanges.push({ t: +w.t.toFixed(1), kind: 'towStart', bySide: r.a.side, by: r.a.id, hull: r.b.id, hullSide: r.b.side }); }
    for (const kk of prevRopes) if (!keys.has(kk)) exchanges.push({ t: +w.t.toFixed(1), kind: 'towEnd', key: kk });
    prevRopes = keys;
    for (const m of [...midHulks, ...ownHulks, ...(brick ? [brick] : [])]) if (!deliveredSet.has(m.id) && dist(m, pile) <= pile.r) { deliveredSet.add(m.id); exchanges.push({ t: +w.t.toFixed(1), kind: 'delivered', hull: m.id }); } }
  if (w.tick % 50 === 0) {
    const pair = {};
    const teams = { bastion: B, shoal: S, veil: V };
    for (const [ni, ti] of Object.entries(teams)) for (const [nj, tj] of Object.entries(teams)) if (ni < nj) { let m = 1e9; for (const a of ti) for (const b of tj) if (a.alive && b.alive) m = Math.min(m, dist(a, b)); pair[ni[0] + nj[0]] = m === 1e9 ? null : +m.toFixed(0); }
    samples.push({ t: +w.t.toFixed(0), pairMin: pair, stray: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, t.filter(s => s.alive && dist(s, homes[n]) > 80).length])), maxHome: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, Math.round(Math.max(0, ...t.filter(s => s.alive).map(s => dist(s, homes[n]))))])), alive: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, t.filter(s => s.alive).length])), crossTow: w.tethers.filter(t => t.a.side !== t.b.side).map(t => [t.a.side, t.b.side, t.b.id]), mid: midHulks.map(m => [Math.round(m.x), Math.round(m.y), m.alive ? 1 : 0]), brick: brick ? [Math.round(brick.x), Math.round(brick.y), brick.alive ? 1 : 0] : null, veilDoubtYou: veilBrain.doubt ? +veilBrain.doubt(w).toFixed(1) : null, veilYouHab: veilBrain.net?.you ? +(veilBrain.net.you.hab ?? 0).toFixed(2) : null });
  }
  if (w.tick % 25 === 0) frames.push({ t: +w.t.toFixed(1), ships: w.ships.filter(s => s.side > 0).map(s => [s.id, s.side, +s.x.toFixed(1), +s.y.toFixed(1), +s.yaw.toFixed(2), s.alive ? 1 : 0, s.cmd.fire ? 1 : 0]), ropes: w.tethers.map(t => [t.a.id, t.b.id]) });
}
const teams = { bastion: B, shoal: S, veil: V };
const out = { seed: +seed, seconds: +seconds, spread: +spread, cfg, sky: 'petri/sky.mjs', rules: { bump: 'game', heals: 'all', wrecks: 'soft' }, centres: C, events, exchanges, deathCauses, shotsBy, samples,
  losses: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, t.filter(s => !s.alive).length])), aliveEnd: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, t.filter(s => s.alive).length])),
  midEnd: midHulks.map(m => ({ x: Math.round(m.x), y: Math.round(m.y), alive: m.alive, dPile: Math.round(dist(m, pile)), dBastion: Math.round(dist(m, C.bastion)), dVeil: Math.round(dist(m, C.veil)) })),
  brickEnd: brick ? { x: Math.round(brick.x), y: Math.round(brick.y), alive: brick.alive, dHatch: Math.round(Math.hypot(brick.x - C.bastion.x, brick.y - (C.bastion.y + 10))), dPile: Math.round(dist(brick, pile)) } : null,
  midIds: midHulks.map(m => m.id), brickId: brick ? brick.id : null, crewIds: Object.fromEntries(Object.entries(teams).map(([n, t]) => [n, t.map(s => s.id)])),
  ownEnd: ownHulks.map(m => Math.round(dist(m, pile))), shoalStats: crews[1].brain.stats ? crews[1].brain.stats() : null,
  veilHabits: veilBrain.net?.habits ? [...veilBrain.net.habits.entries()].map(([k, B]) => [k, +B.hab.toFixed(2), +B.typ.toFixed(1)]) : null };
fs.mkdirSync(new URL('./onesky/', import.meta.url), { recursive: true });
fs.writeFileSync(new URL(`./onesky/${tag}.json`, import.meta.url), JSON.stringify(out, null, 1));
fs.writeFileSync(new URL(`./onesky/${tag}_frames.json`, import.meta.url), JSON.stringify(frames));
console.log(tag, 'events', events.length, 'kills', events.filter(e => e.e === 'kill').length, 'shotsBy', JSON.stringify(shotsBy), 'losses', JSON.stringify(out.losses), 'deathCauses', JSON.stringify(deathCauses), 'midEnd', JSON.stringify(out.midEnd));
