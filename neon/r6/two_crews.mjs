// Round 6 One-Hull Two-Crew Scene: Astra's Bastion (astra/r4/shared.mjs, side 1)
// vs Neon's Shoal (neon/brains/shoal_shared.mjs, side 3) over ONE world-owned hull w.prize (side 2).
// Tests: (1) Nobody there (0-player, n=48, 625001..625048): who ends up with the hull?
//        (2) Controls: Shoal-only, Bastion-only, Shoal noWant.
//        (3) Player Trawl throw between the two crews (n=32, 625101..625132) vs single-crew controls.
//        (4) Exports track-only panel data (neon/r6/twocrew_panels.json + key) for 200-px blind judging.
import fs from 'node:fs';
import { createWorld, makeShip, step, dist, rng, headingOf, rocksNear, clamp, DT } from '../../petri/core.mjs';
import bastionShared from '../../astra/r4/shared.mjs';
import { light } from '../../astra/r4/rays.mjs';
import shoalShared from '../brains/shoal_shared.mjs';
import { trawlHook, trawlThrow, applyTrawlDrag } from './trawl_util.mjs';
import { flyTo } from '../r5_harness.mjs';

export function buildTwoCrewWorld(seed, {
  hasBastion = true,
  hasShoal = true,
  shoalNoWant = false,
  playerPresent = false,
  prizeMass = 215,
  holdFire = true,
} = {}) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, hullsStopShots: true, team: [] });
  const r = rng(seed * 7331 + 19);

  // Clear center basin so sun-rock and salvage pile sit on clean opposing sides
  rocksNear(w, { x: 0, y: 0 }, 85);
  for (const [k, v] of w.cells) {
    w.cells.set(k, v.filter(o => Math.abs(o.x) > 36 + o.r || Math.abs(o.y) > 26 + o.r));
  }

  // Sun-rock for Bastion shade on West (-20, +9, r=5): sun shines from +y -> shade south of rock (-25..-15, -16..+4)
  const sunRock = { x: -20, y: 9, r: 5.0 };
  const rkKey = Math.floor(sunRock.x / 14) + ',' + Math.floor(sunRock.y / 14);
  if (!w.cells.has(rkKey)) w.cells.set(rkKey, []);
  w.cells.get(rkKey).push(sunRock);
  w.piers = [sunRock];
  w.config = { skin: 0.45, cooling: 0.1 };

  // Shoal salvage pile on East (+22, -2, r=10.5)
  const pile = { x: 22, y: -2, r: 10.5 };

  // World-owned neutral prize hull in the center between both crews
  const px = (r() - 0.5) * 6, py = -2 + (r() - 0.5) * 6;
  const prize = makeShip(w, 900, 2, 'salvage', 'Vanguard', 'Lasers', px, py, r() * 6.28);
  prize.d = { ...prize.d, mass: prizeMass, radius: 1.4, inertia: 0.5 * prizeMass * 1.4 * 1.4, hull: 1e6, shield: 0, regenRate: 0, linearDrag: 0.35, maxSpeed: 32 };
  prize.hull = 1e6; prize.shield = 0;
  prize.fixture = true; prize.ward = true; prize.loose = true;
  w.ships.push(prize);
  w.prize = prize;

  // Spawn Bastion (side 1: 1 rival + 3 minions) near West sun-rock
  const bastionCrew = [];
  if (hasBastion) {
    const specs = [['rival', 'BulwarkRival', 'BastionTurbo'], ['minion', 'BulwarkMinion', 'LightLasers'], ['minion', 'BulwarkMinion', 'LightLasers'], ['minion', 'BulwarkMinion', 'LightLasers']];
    specs.forEach(([rank, cls, gun], i) => {
      const sx = -18 + (r() - 0.5) * 8, sy = -6 + (i - 1.5) * 4.2 + (r() - 0.5) * 1.5;
      const s = makeShip(w, 10 + i, 1, rank, cls, gun, sx, sy, headingOf(1, 0));
      w.ships.push(s); bastionCrew.push(s);
    });
  }

  // Spawn Shoal (side 3: 1 rival + 3 minions) near East pile
  const shoalCrew = [];
  if (hasShoal) {
    const specs = [['rival', 'ValisRival', 'RivalRippers'], ['minion', 'ValisMinion', 'LightRippers'], ['minion', 'ValisMinion', 'LightRippers'], ['minion', 'ValisMinion', 'LightRippers']];
    specs.forEach(([rank, cls, gun], i) => {
      const sx = 20 + (r() - 0.5) * 8, sy = -2 + (i - 1.5) * 4.2 + (r() - 0.5) * 1.5;
      const s = makeShip(w, 30 + i, 3, rank, cls, gun, sx, sy, headingOf(-1, 0));
      w.ships.push(s); shoalCrew.push(s);
    });
  }

  // Hero setup
  const h = w.hero;
  if (!playerPresent) {
    h.x = 900; h.y = 900; h.cloaked = true;
    w.briefing = { t: -1e4, x: 900, y: 900, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  } else {
    h.x = 0; h.y = -32; h.yaw = headingOf(0, 1);
    w.briefing = { t: -1e4, x: 0, y: -32, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  }

  const bastion = hasBastion ? bastionShared({ hatches: [], mute: holdFire }) : null;
  const shoal = hasShoal ? shoalShared({ pile, hulls: () => [prize], holdFire, noWant: shoalNoWant, allowBank: false }) : null;

  return { w, sunRock, pile, prize, bastion, shoal, bastionCrew, shoalCrew };
}

export function runTwoCrewEpisode(seed, opts = {}, { seconds = 60, record = false, pilot = null } = {}) {
  const S = buildTwoCrewWorld(seed, opts);
  const { w, sunRock, pile, prize, bastion, shoal, bastionCrew, shoalCrew } = S;
  let shadeTicks = 0, pileTicks = 0, crossings = 0, prevSign = Math.sign(prize.x);
  let shoalTethers = 0, bastionContacts = 0, shoalPullTicks = 0, bastionShadeStreak = 0, shoalPileStreak = 0;
  let firstSettled = null, settledBy = 'none';
  let minBastionDist = Infinity, minShoalDist = Infinity;
  const frames = [];

  for (let k = 0; k < Math.round(seconds / DT); k++) {
    if (pilot && w.hero.alive) pilot.act(w, w.hero, S);
    else w.hero.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
    prize.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };

    const tethBefore = w.events.length;
    if (bastion) {
      bastion.act(w, bastionCrew);
      if (opts.holdFire ?? true) for (const s of bastionCrew) s.cmd.fire = false;
    }
    if (shoal) shoal.act(w, shoalCrew);
    applyTrawlDrag(w);
    step(w);

    for (let i = tethBefore; i < w.events.length; i++) {
      const e = w.events[i];
      if (e.e === 'hook' && e.id === prize.id && shoalCrew.some(s => s.id === e.by)) shoalTethers++;
    }
    if (w.tethers.some(r => r.b === prize && shoalCrew.includes(r.a))) shoalPullTicks++;
    for (const s of bastionCrew) {
      const d = dist(s, prize);
      if (d < minBastionDist) minBastionDist = d;
      if (d < s.d.radius + prize.d.radius + 0.45) bastionContacts++;
    }
    for (const s of shoalCrew) {
      const d = dist(s, prize);
      if (d < minShoalDist) minShoalDist = d;
    }

    const sun = light(w, prize, [sunRock]);
    const inShade = sun < 0.15 && Math.abs(prize.x - sunRock.x) < sunRock.r + 1.5 && prize.y < sunRock.y;
    const inPile = dist(prize, pile) <= pile.r;
    if (inShade) { shadeTicks++; bastionShadeStreak++; } else bastionShadeStreak = 0;
    if (inPile) { pileTicks++; shoalPileStreak++; } else shoalPileStreak = 0;
    if (!firstSettled && bastionShadeStreak >= 150) { firstSettled = w.t; settledBy = 'bastion'; }
    if (!firstSettled && shoalPileStreak >= 150) { firstSettled = w.t; settledBy = 'shoal'; }

    const sgn = Math.abs(prize.x) > 3 ? Math.sign(prize.x) : prevSign;
    if (prevSign && sgn && sgn !== prevSign) crossings++;
    if (sgn) prevSign = sgn;

    if (record && k % 5 === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        prize: [+prize.x.toFixed(2), +prize.y.toFixed(2)],
        bastion: bastionCrew.filter(s => s.alive).map(s => [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]),
        shoal: shoalCrew.filter(s => s.alive).map(s => [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3)]),
        tethers: w.tethers.filter(r => r.b === prize).map(r => [r.a.side, +r.a.x.toFixed(2), +r.a.y.toFixed(2)]),
      });
    }
  }

  const endSun = light(w, prize, [sunRock]);
  const endInShade = endSun < 0.15 && Math.abs(prize.x - sunRock.x) < sunRock.r + 2.0 && prize.y < sunRock.y;
  const endInPile = dist(prize, pile) <= pile.r;
  const winner = endInPile ? 'shoal' : endInShade ? 'bastion' : (prize.x > 8 ? 'shoal_side' : prize.x < -8 ? 'bastion_side' : 'contested');
  return {
    seed,
    winner,
    settledBy,
    firstSettled: firstSettled ? +firstSettled.toFixed(1) : null,
    endX: +prize.x.toFixed(1),
    endY: +prize.y.toFixed(1),
    endDistPile: +dist(prize, pile).toFixed(1),
    endSun: +endSun.toFixed(2),
    shadeSec: +(shadeTicks * DT).toFixed(1),
    pileSec: +(pileTicks * DT).toFixed(1),
    crossings,
    shoalTethers,
    shoalPullSec: +(shoalPullTicks * DT).toFixed(1),
    bastionContacts,
    heroAlive: w.hero.alive,
    heroDmg: +w.hero.taken.toFixed(1),
    frames: record ? frames : undefined,
    sunRock: record ? sunRock : undefined,
    pile: record ? pile : undefined,
  };
}

if (process.argv[1]?.endsWith('two_crews.mjs')) {
  const N = +(process.argv[2] ?? 48);
  const s0 = +(process.argv[3] ?? 625001);
  const seeds = Array.from({ length: N }, (_, i) => s0 + i);
  const out = { seeds: `${s0}..${s0 + N - 1}`, empty: {}, trawl: {} };

  console.log(`=== Two-Crew One-Hull Empty Scene (0-player, 60 s, seeds ${s0}..${s0 + N - 1}) ===`);
  for (const [name, opts] of [
    ['both_crews_215t', { hasBastion: true, hasShoal: true, prizeMass: 215, holdFire: true }],
    ['both_crews_800t', { hasBastion: true, hasShoal: true, prizeMass: 800, holdFire: true }],
    ['ctrl_shoal_only', { hasBastion: false, hasShoal: true, prizeMass: 215, holdFire: true }],
    ['ctrl_bastion_only', { hasBastion: true, hasShoal: false, prizeMass: 215, holdFire: true }],
    ['ctrl_shoal_noWant', { hasBastion: true, hasShoal: true, shoalNoWant: true, prizeMass: 215, holdFire: true }],
  ]) {
    const rows = seeds.map(sd => runTwoCrewEpisode(sd, opts, { seconds: 60 }));
    const count = fn => rows.filter(fn).length;
    const sum = fn => rows.reduce((a, r) => a + fn(r), 0);
    const summary = {
      n: N,
      endInPile: count(r => r.winner === 'shoal'),
      endInShade: count(r => r.winner === 'bastion'),
      shoalSide: count(r => r.winner === 'shoal_side'),
      bastionSide: count(r => r.winner === 'bastion_side'),
      contested: count(r => r.winner === 'contested'),
      settledShoal: count(r => r.settledBy === 'shoal'),
      settledBastion: count(r => r.settledBy === 'bastion'),
      meanPileSec: +(sum(r => r.pileSec) / N).toFixed(1),
      meanShadeSec: +(sum(r => r.shadeSec) / N).toFixed(1),
      meanCrossings: +(sum(r => r.crossings) / N).toFixed(2),
      meanShoalTethers: +(sum(r => r.shoalTethers) / N).toFixed(1),
      meanShoalPullSec: +(sum(r => r.shoalPullSec) / N).toFixed(1),
      meanBastionContacts: +(sum(r => r.bastionContacts) / N).toFixed(1),
      meanEndX: +(sum(r => r.endX) / N).toFixed(1),
    };
    out.empty[name] = summary;
    console.log(name.padEnd(18), JSON.stringify(summary));
  }

  // Player Trawl throw between the two crews (32 seeds: s0+100..s0+131)
  const tSeeds = Array.from({ length: Math.min(32, N) }, (_, i) => s0 + 100 + i);
  console.log(`\n=== Two-Crew Trawl Throw (player throws prize toward Bastion shade vs Shoal pile vs no-throw, seeds ${tSeeds[0]}..${tSeeds[tSeeds.length - 1]}) ===`);
  function mkThrowPilot(dir) {
    let threw = false, hookT = -1;
    return {
      act(w, h, S) {
        const { prize, sunRock, pile } = S;
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
        if (dir === 'none' || threw) {
          flyTo(w, h, 0, -42, 16);
          return;
        }
        if (myTow) {
          if (w.t - hookT >= 0.35) {
            const tgt = dir === 'to_bastion' ? { x: sunRock.x, y: sunRock.y - 10 } : { x: pile.x, y: pile.y };
            trawlThrow(w, myTow, tgt);
            threw = true;
          } else {
            flyTo(w, h, 0, -24, 10);
          }
        } else {
          if (dist(h, prize) < 22) { trawlHook(w, h, prize); hookT = w.t; }
          flyTo(w, h, prize.x, prize.y - 10, 18);
        }
      },
    };
  }

  for (const [name, opts, dir] of [
    ['both_no_throw   ', { hasBastion: true, hasShoal: true, playerPresent: true, holdFire: false }, 'none'],
    ['both_throw_bast ', { hasBastion: true, hasShoal: true, playerPresent: true, holdFire: false }, 'to_bastion'],
    ['both_throw_shoal', { hasBastion: true, hasShoal: true, playerPresent: true, holdFire: false }, 'to_shoal'],
    ['bast_throw_bast ', { hasBastion: true, hasShoal: false, playerPresent: true, holdFire: false }, 'to_bastion'],
    ['shoal_throw_bast', { hasBastion: false, hasShoal: true, playerPresent: true, holdFire: false }, 'to_bastion'],
  ]) {
    const rows = tSeeds.map(sd => runTwoCrewEpisode(sd, opts, { seconds: 45, pilot: mkThrowPilot(dir) }));
    const n = rows.length;
    const summary = {
      n,
      endInPile: rows.filter(r => r.winner === 'shoal').length,
      endInShade: rows.filter(r => r.winner === 'bastion').length,
      meanPileSec: +(rows.reduce((a, r) => a + r.pileSec, 0) / n).toFixed(1),
      meanShadeSec: +(rows.reduce((a, r) => a + r.shadeSec, 0) / n).toFixed(1),
      meanEndX: +(rows.reduce((a, r) => a + r.endX, 0) / n).toFixed(1),
      heroAlive: rows.filter(r => r.heroAlive).length,
      meanDmg: +(rows.reduce((a, r) => a + r.heroDmg, 0) / n).toFixed(1),
    };
    out.trawl[name.trim()] = summary;
    console.log(name, JSON.stringify(summary));
  }

  // Record 12 unlabelled track-only panels (6 both crews, 3 Bastion only, 3 Shoal only; shuffled, key in separate file)
  const pSeeds = Array.from({ length: 12 }, (_, i) => s0 + 200 + i);
  const specs = [
    ...Array(6).fill({ kind: 'both', hasBastion: true, hasShoal: true }),
    ...Array(3).fill({ kind: 'bastion', hasBastion: true, hasShoal: false }),
    ...Array(3).fill({ kind: 'shoal', hasBastion: false, hasShoal: true }),
  ];
  const rShuf = rng(625999);
  for (let i = specs.length - 1; i > 0; i--) { const j = Math.floor(rShuf() * (i + 1)); [specs[i], specs[j]] = [specs[j], specs[i]]; }
  const panels = [], key = [];
  specs.forEach((sp, idx) => {
    const flip = rShuf() < 0.5;
    const ep = runTwoCrewEpisode(pSeeds[idx], { hasBastion: sp.hasBastion, hasShoal: sp.hasShoal, holdFire: true }, { seconds: 35, record: true });
    panels.push({ panel: idx + 1, flip, sunRock: ep.sunRock, pile: ep.pile, frames: ep.frames });
    key.push({ panel: idx + 1, kind: sp.kind, winner: ep.winner, bastionSide: sp.hasBastion ? (flip ? 'east' : 'west') : null, shoalSide: sp.hasShoal ? (flip ? 'west' : 'east') : null });
  });
  fs.writeFileSync(new URL('./twocrew_results.json', import.meta.url), JSON.stringify(out, null, 2));
  fs.writeFileSync(new URL('./twocrew_panels.json', import.meta.url), JSON.stringify(panels));
  fs.writeFileSync(new URL('./twocrew_key.json', import.meta.url), JSON.stringify(key, null, 2));
  console.log('\nSaved twocrew_results.json, twocrew_panels.json, twocrew_key.json');
}
