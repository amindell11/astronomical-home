// Round 17 job 2: dressed as a neighbour. After 60 s of ordinary Shoal tow traffic past Veil's patch,
// the player spawns at a spare hull midfield and flies Shoal's road (midfield -> pile edge) at the same
// mean speed, steady or jerky, towing the hull or not. Veil doubt about you, shots and hits are the measure.
// node measure_trick17.mjs <N> <seed0> [out.json]
import fs from 'node:fs';
import { createWorld, DT, step, rng, dist, makeShip, FACTIONS, headingOf, aimYaw, rocksNear, makePlanner, safety, tether } from '../petri/core.mjs';
import { createSky } from '../petri/sky.mjs';
import shoalShared from '../neon/brains/shoal_shared.mjs';
import veilOrig, { flyFlares, inCone } from '../opus/brains/veil.mjs';
import veilHabit from './veil_habit.mjs';
const [N = 8, seed0 = 690801, outFile] = process.argv.slice(2);
function run(seed, brainName, style, tow) {
  const w = createWorld({ seed, density: .4, team: [], hullsStopShots: true, bump: 'game', heals: 'all', wrecks: 'soft' });
  const R = rng(seed * 3461 + 933), h = w.hero;
  h.alive = false; h.cloaked = true; h.x = 600; h.y = 600;
  w.briefing = { t: -1e4, x: 600, y: 600, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  const PILE = { x: -71, y: -49 }, VC = { x: 0, y: 77 }, START = { x: 55, y: 70 };
  for (const c of [PILE, VC, START, { x: 0, y: 0 }]) rocksNear(w, c, 90);
  const free = s => { for (let n = 0; n < 60 && rocksNear(w, s, s.d.radius + .5).length; n++) { s.x += 3; s.y += 2; } return s; };
  const mk = (side, rank, f, x, y, yaw) => { const s = makeShip(w, w.ships.length, side, rank, ...FACTIONS[f][rank], x, y, yaw); free(s); w.ships.push(s); return s; };
  const crewShips = (C0, side, f) => [0, 1, 2, 3].map(i => { const a = i * 1.7 + R(), r = 12 + R() * 8; return mk(side, i === 0 ? 'rival' : 'minion', f, C0.x + Math.cos(a) * r, C0.y + Math.sin(a) * r, headingOf(-Math.cos(a), -Math.sin(a))); });
  const wreck = (x, y, vx = 0, vy = 0) => { const s = mk(2, 'minion', 'shoal', x, y, R() * 6.28); s.rank = 'salvage'; s.vx = vx; s.vy = vy; s.loose = true; s.fixture = true; return s; };
  const S = crewShips(PILE, 4, 'shoal'), V = crewShips(VC, 1, 'veil');
  const own = [0, 1, 2].map(() => { const a = R() * 6.28, r = 18 + R() * 14; return wreck(PILE.x + Math.cos(a) * r, PILE.y + Math.sin(a) * r); });
  const mid = [wreck(-11, 0, 2, 1), wreck(14, 11, -1.5, -.5)];
  const mine = wreck(START.x, START.y);
  const pile = { ...PILE, r: 10.5 };
  const veilBrain = brainName === 'habit' ? veilHabit('veil', { centre: VC, patch: 55, habitTau: 1.2 }) : veilOrig('veil', { centre: VC, patch: 55 });
  const sky = createSky(w, [
    { name: 'shoal', team: S, brain: shoalShared({ pile, hulls: [...own, ...mid], allowBank: false }) },
    { name: 'veil', team: V, brain: veilBrain, sight: (w2, s, q) => inCone(s, q) },
  ]);
  for (let k = 0; k < 60 / DT; k++) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; sky.act(); sky.step(); flyFlares(w); }
  // player run
  h.alive = true; h.cloaked = false; h.x = START.x - 8; h.y = START.y - 6; h.vx = 0; h.vy = 0; h.hull = h.d.hull; h.taken = 0; free(h);
  if (tow) tether(w, h, mine, { len: Math.max(5, dist(h, mine)), min: 5, reel: 1, snap: 30, slip: 6, seconds: 1e9 });
  const m = Math.hypot(PILE.x, PILE.y) || 1, goal = { x: PILE.x - PILE.x / m * -18 * -1, y: PILE.y - PILE.y / m * -18 * -1 };
  const GOAL = { x: PILE.x + (0 - PILE.x) / m * 18, y: PILE.y + (0 - PILE.y) / m * 18 };
  const VIA = { x: 0, y: 35 }; let viaDone = false;
  const plan = makePlanner({ samples: 36 }); let out = { thrust: 0, strafe: 0 };
  let peakDoubt = 0, peakOdd = 0, peakDoubtSeen = 0, seenSecs = 0, shotsAt = 0, sid = w.shots.length ? w.shots.at(-1).id + 1 : 0, firstShot = null, e0 = w.events.length, hits = 0, gunHits = 0, rockHits = 0;
  const t0 = w.t;
  while (w.t < t0 + 70 && h.alive) {
    const speed = style === 'jerk' ? 12 + 7 * Math.sin((w.t - t0) * 2 * Math.PI / 3) : 12;
    if (!viaDone && dist(h, VIA) < 10) viaDone = true;
    const TGT = viaDone ? GOAL : VIA;
    if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => { const D = Math.hypot(q.x - TGT.x, q.y - TGT.y) || 1; const v = viaDone ? Math.min(speed, .6 * Math.max(0, D - 2)) : speed; return .4 * Math.hypot(q.vx + (q.x - TGT.x) / D * v, q.vy + (q.y - TGT.y) / D * v) + safety(q, k, h, rocksNear(w, h, 40), []); }, () => headingOf(TGT.x - h.x, TGT.y - h.y));
    h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(TGT.x - h.x, TGT.y - h.y)), fire: false };
    if (style === 'jerk' && (w.t - t0) % 2 < .3) h.cmd.strafe = Math.floor((w.t - t0) / 2) % 2 ? 1 : -1;
    sky.act(); sky.step(); flyFlares(w);
    peakDoubt = Math.max(peakDoubt, veilBrain.doubt ? veilBrain.doubt(w) : 0); peakOdd = Math.max(peakOdd, veilBrain.net?.you?.odd ?? 0);
    if (veilBrain.net?.you && w.t - veilBrain.net.you.k.t < 1) { peakDoubtSeen = Math.max(peakDoubtSeen, veilBrain.doubt(w)); seenSecs += DT; }
    for (const q of w.shots) if (q.id >= sid && q.by.side === 1) { shotsAt++; firstShot ??= +(w.t - t0).toFixed(1); }
    if (w.shots.length) sid = Math.max(sid, w.shots.at(-1).id + 1);
    for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e === 'hit' && e.id === 0) { hits++; if (e.by > 0) gunHits++; else rockHits++; } }
    if (dist(h, GOAL) < 9) break;
  }
  return { seed, brain: brainName, style, tow, reached: dist(h, GOAL) < 9 && h.alive, alive: h.alive, t: +(w.t - t0).toFixed(1), taken: Math.round(h.taken), hits, gunHits, rockHits, shotsAt, firstShot, peakDoubt: +peakDoubt.toFixed(1), peakDoubtSeen: +peakDoubtSeen.toFixed(1), seenSecs: +seenSecs.toFixed(1), peakOdd: +peakOdd.toFixed(1), youHab: veilBrain.net?.you ? +(veilBrain.net.you.hab ?? 0).toFixed(2) : null, habits: veilBrain.net?.habits ? [...veilBrain.net.habits.entries()].map(([k, B]) => [k, +B.hab.toFixed(2)]) : null };
}
const rows = [];
for (const brain of ['orig', 'habit']) for (const style of ['steady', 'jerk']) for (const tow of [true, false]) {
  for (let i = 0; i < +N; i++) rows.push(run(+seed0 + i, brain, style, tow));
  const r = rows.filter(x => x.brain === brain && x.style === style && x.tow === tow);
  const med = a => { const v = a.filter(x => x !== null).sort((x, y) => x - y); return v.length ? v[v.length >> 1] : null; };
  console.log(`${brain} ${style} tow=${tow} reached ${r.filter(x => x.reached).length}/${r.length} alive ${r.filter(x => x.alive).length} medTaken ${med(r.map(x => x.taken))} medShotsAt ${med(r.map(x => x.shotsAt))} medFirstShot ${med(r.map(x => x.firstShot))} medPeakDoubt ${med(r.map(x => x.peakDoubt))}`);
}
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify(rows, null, 1));
