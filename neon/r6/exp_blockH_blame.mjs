// Round 6 Held-Out Block H (fresh seeds 628101..628132 shared sky + 628201..628224 solo parity):
// Verifies per-attacker blame (harmBy + brain.harm(id) + per-contact hostOf) in shoal_shared.mjs and shoal.mjs.
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw, wrap, rocksNear, clearLine, tether, makePlanner, safety } from '../../petri/core.mjs';
import { wire } from '../../astra/r6/crews.mjs';
import bastion from '../../astra/r4/shared.mjs';
import veil, { flyFlares } from '../../opus/brains/veil.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import shoalSharedBefore from './shoal_shared_preblame.mjs';
import shoalLeadBlame from '../../lead/shoal_blame.mjs';
import shoalSharedAfter from '../brains/shoal_shared.mjs';
import shoalSoloBefore from './shoal_preblame.mjs';
import shoalSoloAfter from '../brains/shoal.mjs';
import { getR5Player } from '../r5_harness.mjs';
import { newcombe, pct, mean, median } from './stats.mjs';

const K = 0.55, C0 = { shoal: { x: -130 * K, y: -90 * K }, bastion: { x: 130 * K, y: -90 * K }, veil: { x: 0, y: 140 * K } };
const MID = { x: -20, y: 45 }, BACK = 75, AWAY = { x: -200, y: 60 };
const N = { 0: 'you', 1: 'veil', 3: 'bastion', 4: 'shoal' };

const clearPath = (w, a, b) => {
  const D = dist(a, b);
  for (let d = 0; d <= D; d += 2) if (rocksNear(w, { x: a.x + (b.x - a.x) * d / D, y: a.y + (b.y - a.y) * d / D }, 1.6).length) return false;
  return true;
};
const throwSpot = (w) => {
  for (const a of [0, 5, -5, 10, -10, 15, -15, 20, -20, 25, -25, 30, -30]) {
    const r = (180 + a) * Math.PI / 180, q = { x: MID.x + BACK * Math.cos(r), y: MID.y + BACK * Math.sin(r) };
    if (!rocksNear(w, q, 5).length && clearPath(w, q, MID)) return q;
  }
  return { x: MID.x - BACK, y: MID.y };
};

function runDoorstepArm(seeds, mkShoal, useSelect) {
  let wars = 0, alive = 0, warAlive = 0, deadByShoal = 0, deadByVeil = 0, deadByRock = 0;
  const shoalDmgs = [], veilDmgs = [], totDmgs = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.4, heroGun: 'Lasers', team: { faction: 'veil', minions: 3, rivals: 1 }, bump: 'game', heals: 'all', wrecks: 'soft' });
    const r = rng(seed * 3461 + 933), h = w.hero;
    w.hullsStopShots = true; w.goesOn = true; w.briefing = { ...w.briefing, t: -1e4 };
    for (const c of [...Object.values(C0), { x: 0, y: 0 }]) rocksNear(w, c, 90);
    const free = (s, g = 2) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
    const spot = (c, i) => { const a = i * 1.7 + r(), R = 12 + r() * 8; return { x: c.x + Math.cos(a) * R, y: c.y + Math.sin(a) * R, yaw: headingOf(-Math.cos(a), -Math.sin(a)) }; };
    const V = w.ships.filter(s => s.side === 1);
    V.forEach((s, i) => { Object.assign(s, spot(C0.veil, i)); s.known = null; s.seen.length = 0; free(s); });
    const mkCrew = (f, side) => [0, 1, 2, 3].map(i => { const p = spot(C0[f], i), rk = i ? 'minion' : 'rival', s = makeShip(w, w.ships.length, side, rk, ...FACTIONS[f][rk], p.x, p.y, p.yaw); free(s); w.ships.push(s); return s; });
    const mkWreck = (x, y, ward = false) => { const s = makeShip(w, w.ships.length, 2, 'salvage', 'Vanguard', 'Lasers', x, y, r() * 6.283); s.d = { ...s.d, hull: 1e6, shield: 0, regenRate: 0 }; s.hull = 1e6; s.shield = 0; s.ward = ward; s.loose = s.fixture = true; free(s); w.ships.push(s); return s; };
    const B = mkCrew('bastion', 3), S = mkCrew('shoal', 4);
    const own = [0, 1, 2].map(() => { const a = r() * 6.283, R = 18 + r() * 14; return mkWreck(C0.shoal.x + Math.cos(a) * R, C0.shoal.y + Math.sin(a) * R); });
    mkWreck(C0.bastion.x - 6, C0.bastion.y + 4, true);
    const L = Math.hypot(C0.shoal.x, C0.shoal.y), u = { x: C0.shoal.x / L, y: C0.shoal.y / L };
    h.x = u.x * (L + 78); h.y = u.y * (L + 78); h.vx = h.vy = 0; h.yaw = headingOf(-u.x, -u.y); free(h, 4);
    const mine = mkWreck(h.x - u.x * 10 - u.y * 4, h.y - u.y * 10 + u.x * 4);
    const pile = { ...C0.shoal, r: 10.5 };
    const hatches = [{ x: C0.bastion.x - 12, y: C0.bastion.y }, { x: C0.bastion.x, y: C0.bastion.y + 10 }, { x: C0.bastion.x + 12, y: C0.bastion.y }];
    const sBrain = mkShoal({ pile, hulls: [...own, mine], allowBank: false });
    const shoalCrew = useSelect && sBrain.harm
      ? { name: 'shoal', team: S, brain: sBrain, select: (_s, all) => [...all].sort((x, y) => (y.visible - x.visible) || (Math.max(1, sBrain.harm(y.id)) - Math.max(1, sBrain.harm(x.id))) || 0)[0] }
      : { name: 'shoal', team: S, brain: sBrain };
    const crews = [
      { name: 'bastion', team: B, brain: bastion({ hatches }) },
      shoalCrew,
      { name: 'veil', team: V, brain: veil('veil', { centre: C0.veil, patch: 55 }) },
    ];
    const sky = wire({ w, crews, hatches });
    const WAY = [{ x: -145, y: -10 }, throwSpot(w)];
    let rope = null, rounds = 3, back = 0, press = null;
    const shipsAlive = () => w.ships.filter(s => s.side > 0 && s.alive);
    const under = (at) => shipsAlive().filter(c => dist(c, h) < 35 && dist(c, at) < 6 && clearLine(w, h, c)).sort((a, b) => dist(a, at) - dist(b, at))[0];
    let k = 0, at = null, go = null, last = null, warHits = 0, e0 = 0, lastKiller = null;
    const bill = { shoal: 0, veil: 0, bastion: 0, rock: 0 };
    const fly = late(worker((_, q) => {
      const need = k < WAY.length && !rope && dist(mine, q) > 14 && dist(mine, q) < 60;
      return { ...(need ? { x: mine.x, y: mine.y } : WAY[k] ?? AWAY), stop: false };
    }, {}));

    while (w.t < 90 && h.alive) {
      fly.act(w, h); h.cmd.fire = false;
      if (k < WAY.length && dist(h, WAY[k]) < 12 && (rope || w.t > 40)) { k++; if (k === WAY.length) at = w.t; }
      if (at != null && go == null && w.t > at + (last != null ? 0 : 20) && (last == null || w.t > Math.max(last, at) + 6)) go = w.t;
      if (at != null && go == null) h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      if (w.tick % 5 === 0) {
        if (k < WAY.length && !rope && dist(mine, h) < 33 && w.t > 0.6) press = { x: mine.x, y: mine.y };
        else if (k === WAY.length && rope) press = clearPath(w, mine, MID) || w.t > at + 3 ? { x: mine.x + (MID.x - mine.x) * 9, y: mine.y + (MID.y - mine.y) * 9 } : null;
      }
      sky.act();
      if (rope && !w.tethers.includes(rope)) rope = null;
      if (rounds < 3 && (back += 0.02) >= 6) { rounds++; back = 0; }
      if (press) {
        if (rope) { const c = rope.b, v = webThrow(c, h, press); c.vx += v.x; c.vy += v.y; w.tethers = w.tethers.filter(q => q !== rope); rope = null; }
        else if (rounds > 0) { rounds--; const c = under(press); if (c) rope = tether(w, h, c); }
        press = null;
      }
      if (rope && rope.b.side !== 2) { rope.b.cmd.thrust *= 0.5; rope.b.cmd.strafe *= 0.5; }
      step(w); flyFlares(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e !== 'hit') continue;
        const a = w.ships.find(s => s.id === e.by), q = w.ships.find(s => s.id === e.id);
        if (q === h) { const z = a ? (N[a.side] ?? 'wreck') : 'rock'; bill[z] = (bill[z] ?? 0) + e.dmg; lastKiller = z; continue; }
        if (!a || !q || a.side === q.side || a.side === 2 || q.side === 2 || a === h) continue;
        warHits++; last = w.t;
      }
    }
    const war = warHits > 0;
    if (war) wars++;
    if (h.alive) alive++;
    if (war && h.alive) warAlive++;
    if (!h.alive) {
      if (lastKiller === 'shoal') deadByShoal++;
      else if (lastKiller === 'veil') deadByVeil++;
      else deadByRock++;
    }
    shoalDmgs.push(bill.shoal); veilDmgs.push(bill.veil); totDmgs.push(h.taken);
  }
  return {
    n: seeds.length, wars, warsPct: pct(wars, seeds.length), alive, alivePct: pct(alive, seeds.length),
    warAlive, warAlivePct: pct(warAlive, seeds.length),
    deadByShoal, deadByVeil, deadByRock,
    shoalDmg: mean(shoalDmgs), veilDmg: mean(veilDmgs), totDmg: mean(totDmgs),
  };
}

// H2: Solo parity check on 24 fresh seeds (628201..628224, bump=game, heals=all, wrecks=soft)
const freeR = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
function runSoloJob(seeds, mkBrain, pilName) {
  let ok = 0; const hulls = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = rng(seed * 4099 + 5), h = w.hero;
    h.gun.dmg *= 0.5; w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
    w.ships.filter(s => s.side === 1).forEach(s => { const b = r() * 6.283, R = 8 + 24 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; freeR(w, s); });
    h.x = 900; h.y = 900;
    const b = mkBrain(); b.act(w, foes(w));
    const C = { x: b.stats().pile.x, y: b.stats().pile.y };
    const getH = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
    w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; freeR(w, s); });
    const a = r() * 6.283; h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); freeR(w, h);
    const a0 = a + Math.PI, stops = [0.9, 3.14, -0.9].map((d, i) => freeR(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
    const J = { stops, i: 0, done: false, tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; }, goal: (_, q) => { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; } };
    let due = 16, n = 0;
    const land = () => { if (w.t < due) return; if (foes(w).length > 3) { due = w.t + 1; return; } due = w.t + 16; n++; const q = r() * 6.283; for (let i = 0; i < 2; i++) { const g = q + (i - 0.5) * 8 / 55, rk = i === 0 && n % 3 === 0 ? 'rival' : 'minion'; const s = makeShip(w, 100 + n * 2 + i, 1, rk, ...FACTIONS.shoal[rk], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g))); freeR(w, s); w.ships.push(s); } };
    let pil;
    if (pilName === 'burn') pil = late(worker(J.goal, {}));
    else if (pilName === 'throw') {
      const inner = worker(J.goal, {}); let ammo = 3, load = 0, T = null, atT = 0;
      pil = late({ act(w2, h2) { inner.act(w2, h2); if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; } if (T) { if (!w2.tethers.includes(T)) T = null; else if (w2.t - atT > 0.5) { const G = J.goal(w2, h2), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1, v = webThrow(c, h2, { x: c.x + x / L * 50, y: c.y + y / L * 50 }); c.vx += v.x; c.vy += v.y; w2.tethers = w2.tethers.filter(q => q !== T); T = null; } return; } if (!ammo || J.i > 2) return; const c = getH().filter(x => dist(x, h2) < 25 && clearLine(w2, h2, x) && !w2.tethers.some(q => q.b === x)).sort((p1, p2) => dist(p1, h2) - dist(p2, h2))[0]; if (!c) return; T = tether(w2, h2, c); atT = w2.t; ammo--; } });
    } else {
      const plan = makePlanner({ samples: 40 }); let o = { thrust: 0, strafe: 0 };
      pil = late({ act(w2, h2) { const G = J.goal(w2, h2), P = [...stops, C]; let hd = 0, top = -1; for (let i = 0; i < 16; i++) { const ang = i * 0.3927, mv = Math.min(...P.map(pt => Math.abs(wrap(headingOf(pt.x - h2.x, pt.y - h2.y) - ang)))) - 0.15 * Math.abs(wrap(ang - h2.yaw)); if (mv > top) { top = mv; hd = ang; } } if (w2.tick % 5 === 0) { const R = rocksNear(w2, h2, 40); o = plan.solve(w2, h2, (q, k) => { const D = Math.hypot(q.x - G.x, q.y - G.y); return safety(q, k, h2, R, []) + 0.22 * D + (G.stop ? 0.12 * Math.hypot(q.vx, q.vy) * Math.max(0, 1 - D / 12) : 0); }, () => hd); } h2.cmd = { ...o, yaw: aimYaw(h2, hd), fire: false }; } });
    }
    while (w.t < 150 && h.alive) { land(); pil.act(w, h); b.act(w, foes(w)); step(w); if (J.tick()) break; }
    if (J.done && h.alive) { ok++; hulls.push(h.hull + h.shield); } else hulls.push(0);
  }
  return { n: seeds.length, ok, okPct: pct(ok, seeds.length), hull: mean(hulls) };
}

function runSolo1v4(seeds, mkBrain, pilName, dur) {
  let bank = 0, alive = 0; const dmgs = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = mkBrain(), p = getR5Player(pilName, b), h = w.hero;
    while (w.t < dur && h.alive && foes(w).length) { p.act(w, h); b.act(w, foes(w)); step(w); }
    if (h.alive) alive++;
    if (!foes(w).length && b.stats().bankedShips > 0) bank++;
    dmgs.push(h.taken);
  }
  return { n: seeds.length, alivePct: pct(alive, seeds.length), bankPct: pct(bank, seeds.length), dmg: mean(dmgs) };
}

const SEEDS_H1 = Array.from({ length: 32 }, (_, i) => 628101 + i);
const SEEDS_H2 = Array.from({ length: 24 }, (_, i) => 628201 + i);

console.log('=== Held-Out Block H1: Shared-sky doorstep blame (628101..628132, n=32, game+soft) ===');
const h1 = {};
for (const [name, mk, sel] of [
  ['before_preblame', shoalSharedBefore, false],
  ['lead_shoal_blame', shoalLeadBlame, true],
  ['neon_blame_sel', shoalSharedAfter, true],
  ['neon_blame_nosel', shoalSharedAfter, false],
]) {
  h1[name] = runDoorstepArm(SEEDS_H1, mk, sel);
  const r = h1[name];
  console.log(`${name.padEnd(18)} wars=${r.wars}/32 (${r.warsPct}%) alive=${r.alive}/32 (${r.alivePct}%) warAlive=${r.warAlive}/32 | dead S/V/R=${r.deadByShoal}/${r.deadByVeil}/${r.deadByRock} | dmg S=${r.shoalDmg} V=${r.veilDmg} tot=${r.totDmg}`);
}
console.log('  neon_blame_sel vs before alive CI:', newcombe(h1.neon_blame_sel.alive, 32, h1.before_preblame.alive, 32));
console.log('  neon_blame_sel vs before deadByShoal CI:', newcombe(h1.neon_blame_sel.deadByShoal, 32, h1.before_preblame.deadByShoal, 32));

console.log('\n=== Held-Out Block H2: Solo parity check (628201..628224, n=24, game+soft) ===');
const h2 = {};
for (const [name, mk] of [['solo_before', () => shoalSoloBefore('shoal', {})], ['solo_after', () => shoalSoloAfter('shoal', { live: false })]]) {
  h2[name] = {
    burn: runSoloJob(SEEDS_H2, mk, 'burn'),
    throw: runSoloJob(SEEDS_H2, mk, 'throw'),
    noseaway: runSoloJob(SEEDS_H2, mk, 'noseaway'),
    kite49: runSolo1v4(SEEDS_H2, mk, 'kite49', 90),
    quiet_pass: runSolo1v4(SEEDS_H2, mk, 'quiet_pass', 35),
  };
  console.log(name, JSON.stringify(h2[name]));
}

fs.writeFileSync(new URL('./blockH_blame.json', import.meta.url), JSON.stringify({ seeds_h1: '628101..628132', seeds_h2: '628201..628224', h1, h2 }, null, 2));
console.log('Saved blockH_blame.json');
