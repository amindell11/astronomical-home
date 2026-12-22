// Round 6 Held-Out Block K (fresh seeds 629501..629548, n=48, bump=game, heals=all, wrecks=soft, friends=game vs off):
// Answers Lead's friendly-fire questions:
//  1) Unit test: Shoal-on-Shoal friendly fire hurts the friend for full damage, bolted plates block friendly shots too,
//     and Shoal's grudge (harm(id) & packHarm) ignores hits from its own side completely (0 grudge).
//  2) Normal Shoal fights (1v4 flank_best10, 1v4 kite49, 3stop burn, 3stop throw):
//     measures share of Shoal damage taken from Shoal (ffSharePct), friendly-fire kills, bolted-shield friendly blocks,
//     and hero outcomes with friends:'game' vs friends:undefined control.
import fs from 'node:fs';
import {
  createWorld, step, foes, dist, rng, makeShip, FACTIONS, headingOf, aimYaw,
  wrap, rocksNear, clearLine, tether, SHIPS
} from '../../petri/core.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { webThrow } from '../../astra/r4/trawl.mjs';
import { getR5Player } from '../r5_harness.mjs';
import { attachPhysicalWeld } from './weld_phys.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { newcombe, pct, mean } from './stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 629501 + i);
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });
const free = (w, s, g = 4) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };

// K0: Deterministic unit check for friendly-fire grudge immunity + bolted-shield friendly-shot blocking.
function runUnitCheck() {
  // Part A: friendly shot hits Shoal #1 directly -> full damage, zero grudge.
  const w1 = createWorld({ seed: 629501, density: 0, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 1, rivals: 1 } });
  const b1 = shoalR6('shoal', { derelicts: 0 });
  const [s0, s1] = foes(w1);
  w1.hero.x = 500; w1.hero.y = 500;
  s0.x = 0; s0.y = 0; s0.vx = 0; s0.vy = 0; s0.yaw = 0;
  s1.x = 0; s1.y = 8; s1.vx = 0; s1.vy = 0; s1.yaw = Math.PI;
  b1.act(w1, foes(w1));
  const hp0 = s1.hull + s1.shield;
  w1.shots.push({ id: w1.shotId++, x: 0, y: 6, vx: 0, vy: 80, left: 0.5, dmg: 12, by: s0 });
  b1.act(w1, foes(w1)); step(w1); b1.act(w1, foes(w1));
  const dmgDealt = +(hp0 - (s1.hull + s1.shield)).toFixed(2);
  const grudgeOnFriend = b1.harm(s0.id);
  const grudgeOnHero = b1.harm(0);
  const hostAfter = b1.stats().hostility;

  // Part B: bolted prow plate on s1 stops s0's friendly shot when friends==='game'.
  const w2 = createWorld({ seed: 629502, density: 0, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 1, rivals: 1 } });
  const b2 = shoalR6('shoal', { derelicts: 0 });
  const [f0, f1] = foes(w2);
  w2.hero.x = 500; w2.hero.y = 500;
  f0.x = 0; f0.y = 0; f0.vx = 0; f0.vy = 0; f0.yaw = 0;
  f1.x = 0; f1.y = 10; f1.vx = 0; f1.vy = 0; f1.yaw = Math.PI; // prow points at (0, 7.95) toward f0
  b2.act(w2, foes(w2));
  attachPhysicalWeld(w2, f1, { id: 801, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia, x: f1.x, y: f1.y, vx: 0, vy: 0, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 } }, { enableShield: true, enableGun: true });
  const hpB = f1.hull + f1.shield;
  w2.shots.push({ id: w2.shotId++, x: 0, y: 6.5, vx: 0, vy: 80, left: 0.5, dmg: 12, by: f0 });
  b2.act(w2, foes(w2)); step(w2);
  const dmgAfterPlate = +(hpB - (f1.hull + f1.shield)).toFixed(2);
  const plateBlockedFriend = w2.events.some(e => e.e === 'weld_block' && e.id === f1.id && e.friendly);
  return { dmgDealt, grudgeOnFriend, grudgeOnHero, hostAfter, dmgAfterPlate, plateBlockedFriend, pass: dmgDealt === 12 && grudgeOnFriend === 0 && grudgeOnHero === 0 && hostAfter === 0 && dmgAfterPlate === 0 && plateBlockedFriend };
}

function tallyShoal(w, b, teamIds) {
  let dmgHero = 0, dmgFF = 0, dmgRock = 0, dmgOther = 0;
  let ffHits = 0, blkHero = 0, blkFF = 0;
  const lastBy = new Map();
  for (const e of w.events) {
    if (e.e === 'weld_block') { if (e.friendly) blkFF++; else blkHero++; continue; }
    if (e.e !== 'hit' || !teamIds.has(e.id)) continue;
    let src = 'other';
    if (e.by < 0) { dmgRock += e.dmg; src = 'rock'; }
    else if (e.by === 0) { dmgHero += e.dmg; src = 'hero'; }
    else if (teamIds.has(e.by) && e.by !== e.id) { dmgFF += e.dmg; ffHits++; src = 'ff'; }
    else { dmgOther += e.dmg; }
    lastBy.set(e.id, src);
  }
  let deadHero = 0, deadFF = 0, deadRock = 0;
  for (const s of w.ships) {
    if (teamIds.has(s.id) && !s.alive && !s.banked) {
      const c = lastBy.get(s.id) ?? 'hero';
      if (c === 'hero') deadHero++; else if (c === 'ff') deadFF++; else if (c === 'rock') deadRock++;
    }
  }
  let maxFriendHarm = 0;
  for (const id of teamIds) maxFriendHarm = Math.max(maxFriendHarm, b.harm(id));
  return { dmgHero, dmgFF, dmgRock, dmgOther, ffHits, blkHero, blkFF, deadHero, deadFF, deadRock, maxFriendHarm };
}

function run1v4(seeds, pilName, friendsMode) {
  const agg = { n: seeds.length, clr: 0, bank: 0, unf: 0, alive: 0, heroDmg: 0, dmgHero: 0, dmgFF: 0, dmgRock: 0, ffHits: 0, blkHero: 0, blkFF: 0, deadHero: 0, deadFF: 0, deadRock: 0, maxFriendHarm: 0 };
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', friends: friendsMode, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {}), h = w.hero;
    const teamIds = new Set(foes(w).map(s => s.id));
    const p = pilName === 'flank_best10'
      ? brush(late(ring26(w, { hands: HANDS_B10 })), 5)
      : brush(late(getR5Player('kite49', b)), 5);
    while (w.t < 90 && h.alive && foes(w).length) { p.act(w, h); b.act(w, foes(w)); step(w); }
    const st = b.stats(), t = tallyShoal(w, b, teamIds);
    if (h.alive) agg.alive++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) agg.bank++; else agg.clr++; } else if (h.alive) agg.unf++;
    agg.heroDmg += h.taken;
    for (const k of ['dmgHero', 'dmgFF', 'dmgRock', 'ffHits', 'blkHero', 'blkFF', 'deadHero', 'deadFF', 'deadRock']) agg[k] += t[k];
    agg.maxFriendHarm = Math.max(agg.maxFriendHarm, t.maxFriendHarm);
  }
  const totShoalDmg = agg.dmgHero + agg.dmgFF + agg.dmgRock;
  return {
    n: agg.n, clrPct: pct(agg.clr, agg.n), bankPct: pct(agg.bank, agg.n), unfPct: pct(agg.unf, agg.n), alivePct: pct(agg.alive, agg.n),
    heroDmg: +(agg.heroDmg / agg.n).toFixed(1),
    shoalDmgTot: +(totShoalDmg / agg.n).toFixed(1),
    shoalDmgHero: +(agg.dmgHero / agg.n).toFixed(1),
    shoalDmgFF: +(agg.dmgFF / agg.n).toFixed(1),
    shoalDmgRock: +(agg.dmgRock / agg.n).toFixed(1),
    ffSharePct: totShoalDmg > 0 ? +(100 * agg.dmgFF / totShoalDmg).toFixed(1) : 0,
    ffHits: agg.ffHits, blkHero: agg.blkHero, blkFF: agg.blkFF,
    dead: { hero: agg.deadHero, ff: agg.deadFF, rock: agg.deadRock },
    maxFriendHarm: agg.maxFriendHarm,
  };
}

function run3Stop(seeds, pilName, friendsMode) {
  const agg = { n: seeds.length, ok: 0, alive: 0, heroDmg: 0, dmgHero: 0, dmgFF: 0, dmgRock: 0, ffHits: 0, blkHero: 0, blkFF: 0, deadHero: 0, deadFF: 0, deadRock: 0, maxFriendHarm: 0 };
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.4, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', friends: friendsMode, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const r = rng(seed * 4099 + 5), h = w.hero;
    w.hullsStopShots = true; w.briefing = { ...w.briefing, t: -1e4 };
    w.ships.filter(s => s.side === 1).forEach(s => { const b = r() * 6.283, R = 8 + 24 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; free(w, s); });
    h.x = 900; h.y = 900;
    const b = shoalR6('shoal', {});
    b.act(w, foes(w));
    const teamIds = new Set(foes(w).map(s => s.id));
    const C = { x: b.stats().pile.x, y: b.stats().pile.y };
    const getH = () => b.stats().hulls.filter(c => c.alive && !c.sorted && !c.armed);
    w.ships.filter(s => s.side === 1).forEach(s => { s.x += C.x; s.y += C.y; free(w, s); });
    const a = r() * 6.283; h.x = C.x - Math.cos(a) * 85; h.y = C.y - Math.sin(a) * 85; h.yaw = headingOf(Math.cos(a), Math.sin(a)); free(w, h);
    const a0 = a + Math.PI, stops = [0.9, 3.14, -0.9].map((d, i) => free(w, { x: C.x + Math.cos(a0 + d) * (i === 1 ? 10 : 30), y: C.y + Math.sin(a0 + d) * (i === 1 ? 10 : 30), got: 0 }, 5));
    const J = {
      stops, i: 0, done: false,
      tick() { const s = stops[J.i]; if (s) { if (dist(s, h) < 7) s.got += 0.02; if (s.got >= 3) J.i++; } else if (dist(h, C) > 85) J.done = true; return J.done; },
      goal: (_, q) => { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = dist(q, C) || 1; return { x: C.x + (q.x - C.x) / L * 110, y: C.y + (q.y - C.y) / L * 110, stop: false }; },
    };
    let due = 16, n = 0;
    const land = () => {
      if (w.t < due) return;
      if (foes(w).length > 3) { due = w.t + 1; return; }
      due = w.t + 16; n++; const q = r() * 6.283;
      for (let i = 0; i < 2; i++) {
        const g = q + (i - 0.5) * 8 / 55, rk = i === 0 && n % 3 === 0 ? 'rival' : 'minion';
        const s = makeShip(w, 100 + n * 2 + i, 1, rk, ...FACTIONS.shoal[rk], C.x + Math.cos(g) * 55, C.y + Math.sin(g) * 55, headingOf(-Math.cos(g), -Math.sin(g)));
        free(w, s); w.ships.push(s); teamIds.add(s.id);
      }
    };
    let pil;
    if (pilName === 'burn') pil = late(worker(J.goal, {}));
    else if (pilName === 'throw') {
      const inner = worker(J.goal, {}); let ammo = 3, load = 0, T = null, atT = 0;
      pil = late({
        act(w2, h2) {
          inner.act(w2, h2);
          if (ammo < 3 && (load += 0.02) >= 6) { ammo++; load = 0; }
          if (T) {
            if (!w2.tethers.includes(T)) T = null;
            else if (w2.t - atT > 0.5) {
              const G = J.goal(w2, h2), c = T.b, x = c.x - G.x, y = c.y - G.y, L = Math.hypot(x, y) || 1;
              const v = webThrow(c, h2, { x: c.x + x / L * 50, y: c.y + y / L * 50 });
              c.vx += v.x; c.vy += v.y; w2.tethers = w2.tethers.filter(q => q !== T); T = null;
            }
            return;
          }
          if (!ammo || J.i > 2) return;
          const c = getH().filter(x => dist(x, h2) < 25 && clearLine(w2, h2, x) && !w2.tethers.some(q => q.b === x)).sort((p1, p2) => dist(p1, h2) - dist(p2, h2))[0];
          if (!c) return;
          T = tether(w2, h2, c); atT = w2.t; ammo--;
        }
      });
    } else {
      const g = ring26(w, { hands: HANDS_B10 }), j = worker(J.goal, {});
      pil = brush(late({ act(w2, h2) { (foes(w2).some(f => dist(f, h2) < 60) ? g : j).act(w2, h2); } }), 5);
    }
    while (w.t < 150 && h.alive) { land(); pil.act(w, h); b.act(w, foes(w)); step(w); if (J.tick()) break; }
    const t = tallyShoal(w, b, teamIds);
    if (J.done && h.alive) agg.ok++;
    if (h.alive) agg.alive++;
    agg.heroDmg += h.taken;
    for (const k of ['dmgHero', 'dmgFF', 'dmgRock', 'ffHits', 'blkHero', 'blkFF', 'deadHero', 'deadFF', 'deadRock']) agg[k] += t[k];
    agg.maxFriendHarm = Math.max(agg.maxFriendHarm, t.maxFriendHarm);
  }
  const totShoalDmg = agg.dmgHero + agg.dmgFF + agg.dmgRock;
  return {
    n: agg.n, ok: agg.ok, okPct: pct(agg.ok, agg.n), alivePct: pct(agg.alive, agg.n),
    heroDmg: +(agg.heroDmg / agg.n).toFixed(1),
    shoalDmgTot: +(totShoalDmg / agg.n).toFixed(1),
    shoalDmgHero: +(agg.dmgHero / agg.n).toFixed(1),
    shoalDmgFF: +(agg.dmgFF / agg.n).toFixed(1),
    shoalDmgRock: +(agg.dmgRock / agg.n).toFixed(1),
    ffSharePct: totShoalDmg > 0 ? +(100 * agg.dmgFF / totShoalDmg).toFixed(1) : 0,
    ffHits: agg.ffHits, blkHero: agg.blkHero, blkFF: agg.blkFF,
    dead: { hero: agg.deadHero, ff: agg.deadFF, rock: agg.deadRock },
    maxFriendHarm: agg.maxFriendHarm,
  };
}

console.log('=== Held-Out Block K: Friendly Fire (friends=game vs off, 629501..629548, n=48, bump=game, heals=all, soft) ===');
const unit = runUnitCheck();
console.log('K0 unit:', JSON.stringify(unit));
const rows = {};
for (const [label, fn] of [
  ['1v4_flank_ff',    () => run1v4(SEEDS, 'flank_best10', 'game')],
  ['1v4_flank_ctrl',  () => run1v4(SEEDS, 'flank_best10', undefined)],
  ['1v4_kite49_ff',   () => run1v4(SEEDS, 'kite49', 'game')],
  ['3stop_burn_ff',   () => run3Stop(SEEDS, 'burn', 'game')],
  ['3stop_burn_ctrl', () => run3Stop(SEEDS, 'burn', undefined)],
  ['3stop_throw_ff',  () => run3Stop(SEEDS, 'throw', 'game')],
  ['3stop_throw_ctrl',() => run3Stop(SEEDS, 'throw', undefined)],
  ['3stop_b10_ff',    () => run3Stop(SEEDS, 'best10+', 'game')],
]) {
  const r = fn();
  rows[label] = r;
  console.log(`${label.padEnd(17)}`, JSON.stringify(r));
}
console.log('3stop throw vs burn (friends=game) CI:', newcombe(rows['3stop_throw_ff'].ok, 48, rows['3stop_burn_ff'].ok, 48));
fs.writeFileSync(new URL('./blockK_friends.json', import.meta.url), JSON.stringify({ seeds: '629501..629548', unit, rows }, null, 2));
console.log('Saved blockK_friends.json');
