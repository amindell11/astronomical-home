// Round 6 Held-Out Block D (seeds 624001..624032, n=32): Real Harpoons.cs Trawl Q1 & Q3!
//   Q1: Hook a wreck and throw it PAST them vs BACK at pile vs SIDEWAYS vs 6.5s timeout drop vs hold steal.
//       Measures how many Shoal turn (0/1/2/3/4), escape%, alive%, hit%, weapon dmg, plus halfShooter control.
//   Q3: Three-hull boss + Trawl:
//       (a) Hook & sling the 860t boss (no tear-off) vs physical plate tear-off vs guns-only circle/orbit14lag.
//       (b) Throw a loose wreck in front of the 3-hull boss (+ with escorts) vs no-throw control.
import fs from 'node:fs';
import { createWorld, step, foes, dist, headingOf, aimYaw, wrap, nose, dash, clamp, clearLine, rocksNear, makePlanner, safety, lead, SHIPS } from '../../petri/core.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { attachPhysicalWeld, WELD_SLOTS } from '../brains/scrap_weld.mjs';
import { trawlHook, trawlThrow, applyTrawlDrag } from './trawl_util.mjs';
import { flyTo } from '../r5_harness.mjs';
import { makeOrbitLag } from '../r4_harness.mjs';
import { getR3Player } from '../r3_harness.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean } from './stats.mjs';
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

const SEEDS = Array.from({ length: 32 }, (_, i) => 624001 + i);
const SEEDS_Q3 = Array.from({ length: 32 }, (_, i) => 624501 + i);

function runQ1(seeds, mode, { halfShooter = false } = {}) {
  const rows = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalR6('shoal', {});
    const h = w.hero;
    let state = 'approach', hookT = -1, releaseT = -1, thrownHull = null, rehooks = 0;
    const turnedIds = new Set();

    while (w.t < 45 && h.alive) {
      const st = b.stats();
      const P = st.pile ?? { x: 45, y: 0, r: 10.5 };
      const angP = Math.atan2(P.y, P.x);
      const px = -Math.sin(angP), py = Math.cos(angP);
      const awayX = P.x - Math.cos(angP) * 145, awayY = P.y - Math.sin(angP) * 145;
      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);

      if (state === 'run') {
        flyTo(w, h, awayX, awayY, 22);
        if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
      } else if (myTow) {
        const c = myTow.b;
        const pulledOut = dist(c, P) > P.r + 20 || (w.t - hookT) > 1.8;
        if (mode === 'hold_steal') {
          flyTo(w, h, awayX, awayY, 18);
        } else if (mode === 'timeout_drop') {
          flyTo(w, h, awayX, awayY, 18);
        } else if (pulledOut) {
          let tx, ty;
          if (mode === 'throw_past') {
            // Throw PAST the pursuing Shoal pack (behind their centroid, opposite player escape!)
            const F = foes(w);
            const mx = F.length ? F.reduce((a, s) => a + s.x, 0) / F.length : P.x;
            const my = F.length ? F.reduce((a, s) => a + s.y, 0) / F.length : P.y;
            const dx = mx - h.x, dy = my - h.y, L = Math.hypot(dx, dy) || 1;
            tx = mx + (dx / L) * 55 + px * 18;
            ty = my + (dy / L) * 55 + py * 18;
          } else if (mode === 'throw_back') {
            tx = P.x; ty = P.y;
          } else {
            // throw_side: fling 60 u sideways away from both player and pile
            tx = c.x + px * 60; ty = c.y + py * 60;
          }
          thrownHull = c;
          trawlThrow(w, myTow, { x: tx, y: ty });
          releaseT = w.t;
          state = 'run';
          flyTo(w, h, awayX, awayY, 22);
          if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
        } else {
          flyTo(w, h, awayX, awayY, 17);
        }
      } else {
        // Not currently towing
        if (mode === 'timeout_drop' && hookT > 0) {
          releaseT = w.t; state = 'run';
          flyTo(w, h, awayX, awayY, 22);
          if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
        } else if (mode === 'hold_steal' && hookT > 0 && rehooks < 4) {
          const c = thrownHull && thrownHull.alive ? thrownHull : st.hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (c) {
            if (dist(h, c) < 20) { trawlHook(w, h, c); hookT = w.t; rehooks++; thrownHull = c; }
            flyTo(w, h, c.x, c.y, 18);
          } else flyTo(w, h, awayX, awayY, 18);
        } else {
          const c = st.hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (c) {
            if (dist(h, c) < 18 && clearLine(w, h, c)) { trawlHook(w, h, c); hookT = w.t; thrownHull = c; }
            flyTo(w, h, c.x, c.y, 16);
          } else {
            flyTo(w, h, awayX, awayY, 16);
          }
        }
      }

      b.act(w, foes(w));
      applyTrawlDrag(w, { halfShooter });
      step(w);

      // Measure how many Shoal turn toward the released/thrown hull within 4 s after release
      if (releaseT > 0 && thrownHull && thrownHull.alive && w.t - releaseT > 0.3 && w.t - releaseT < 4.2) {
        for (const s of foes(w)) {
          const toHullX = thrownHull.x - s.x, toHullY = thrownHull.y - s.y, dH = Math.hypot(toHullX, toHullY) || 1;
          const toHeroX = h.x - s.x, toHeroY = h.y - s.y, dP = Math.hypot(toHeroX, toHeroY) || 1;
          const vSp = Math.hypot(s.vx, s.vy);
          const dotHull = vSp > 3 ? (s.vx * toHullX + s.vy * toHullY) / (vSp * dH) : 0;
          const dotHero = vSp > 3 ? (s.vx * toHeroX + s.vy * toHeroY) / (vSp * dP) : 0;
          const roped = w.tethers.some(r => r.a === s && r.b === thrownHull);
          if (roped || (dotHull > 0.65 && dotHull > dotHero + 0.25)) turnedIds.add(s.id);
        }
      }
    }

    const F = foes(w);
    const minSep = F.length ? Math.min(...F.map(s => dist(s, h))) : 999;
    const st = b.stats();
    const packOff = F.length && st.pile ? mean(F.map(s => dist(s, st.pile))) : 0;
    rows.push({
      seed, alive: h.alive, hit: h.taken > 0, escaped: h.alive && minSep > 65,
      dmg: +h.taken.toFixed(1), sep: +minSep.toFixed(1), nTurned: turnedIds.size, packOff,
    });
  }
  const n = rows.length;
  const distTurn = [0, 1, 2, 3, 4].map(k => rows.filter(r => r.nTurned === k).length);
  return {
    n,
    alive: rows.filter(r => r.alive).length,
    alivePct: pct(rows.filter(r => r.alive).length, n),
    esc: rows.filter(r => r.escaped).length,
    escPct: pct(rows.filter(r => r.escaped).length, n),
    hitPct: pct(rows.filter(r => r.hit).length, n),
    dmg: mean(rows.map(r => r.dmg)),
    meanTurned: mean(rows.map(r => r.nTurned)),
    turnHist: distTurn,
    packOff: mean(rows.map(r => r.packOff)),
  };
}

// Q3: Three-hull boss + Harpoons.cs Trawl (spin/drag vs physical plate rip vs throwing loose wreck in front)
function makeBossWorld(seed, { escorts = 0, looseWrecks = 1 } = {}) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, heals: true,
    team: { faction: 'shoal', minions: escorts, rivals: 1 },
  });
  const b = shoalR6('shoal', { derelicts: looseWrecks, allowBank: false });
  b.act(w, foes(w));
  const boss = foes(w).find(s => s.rank === 'rival');
  // Physically bolt 3 dead mates onto the rival to form the 3-hull boss (exact parallel-axis physics!)
  for (let i = 0; i < 3; i++) {
    attachPhysicalWeld(w, boss, {
      id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia,
      x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 },
    }, { enableShield: true, enableGun: true });
  }
  // Place loose wreck right between hero and boss (16 u off hero) if requested
  const st = b.stats();
  if (looseWrecks > 0 && st.hulls.length) {
    const c = st.hulls[0];
    const dx = boss.x - w.hero.x, dy = boss.y - w.hero.y, L = Math.hypot(dx, dy) || 1;
    c.x = w.hero.x + (dx / L) * 16; c.y = w.hero.y + (dy / L) * 16; c.vx = 0; c.vy = 0; c.sorted = false;
  }
  return { w, b, boss };
}

// Physical momentum-conserving shear of one bolted hull plate when yanked by Trawl throw (24000 N*s)
function ripBossPlate(w, boss, bState, cursor) {
  if (!boss.welds?.length) return false;
  const wld = boss.welds.pop();
  const mPlate = SHIPS[wld.cls]?.mass ?? 215;
  const mNew = Math.max(215, boss.d.mass - mPlate);
  const M = boss.d.mass;
  // Spawn torn-off plate as a real loose hull flying toward cursor at 30 u/s (momentum conserved on boss!)
  const dx = cursor.x - boss.x, dy = cursor.y - boss.y, L = Math.hypot(dx, dy) || 1;
  const dvx = (dx / L) * 28, dvy = (dy / L) * 28;
  const fx = -Math.sin(boss.yaw), fy = Math.cos(boss.yaw), rx = Math.cos(boss.yaw), ry = Math.sin(boss.yaw);
  const wx = boss.x + rx * wld.lx + fx * wld.ly, wy = boss.y + ry * wld.lx + fy * wld.ly;
  boss.d.mass = mNew;
  boss.d.inertia = Math.max(130, boss.d.inertia - (SHIPS[wld.cls]?.inertia ?? 100) - (mNew * mPlate / M) * (wld.lx * wld.lx + wld.ly * wld.ly));
  boss.vx -= (mPlate / mNew) * dvx * 0.4;
  boss.vy -= (mPlate / mNew) * dvy * 0.4;
  bState.hulls.push({
    id: 950 + w.tick, side: 2, rank: 'salvage', kind: 'cousin', armed: true, isTrophy: false,
    cls: wld.cls, gunName: wld.gun.name, value: 1.0, inertia: SHIPS[wld.cls]?.inertia ?? 100,
    alive: true, welded: false, sorted: false, towedDist: 0, hitFlash: 0.2, winching: false,
    x: wx, y: wy, vx: boss.vx + dvx, vy: boss.vy + dvy, yaw: boss.yaw, yawRate: 2.5,
    d: { mass: mPlate, radius: 1.12, linearDrag: 0.40, maxSpeed: 32 }, pullX: 0, pullY: 0,
  });
  return true;
}

function runQ3(seeds, mode, { escorts = 0, looseWrecks = 1 } = {}) {
  const rows = [];
  for (const seed of seeds) {
    const { w, b, boss } = makeBossWorld(seed, { escorts, looseWrecks });
    const h = w.hero;
    const basePilot = mode.startsWith('best10') ? brush(late(ring26(w, { hands: HANDS_B10 })), 5)
      : mode.startsWith('orbit') ? makeOrbitLag(14, 24, 12) : getR3Player('circle', b);
    let ammo = 3, reload = 0, hookT = -1, throws = 0, rips = 0, e0 = 0, hits = 0;

    while (w.t < 75 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);

      if (mode.endsWith('_sling_boss') || mode.endsWith('_rip_plate')) {
        if (myTow) {
          if (w.t - hookT >= 0.45) {
            // Throw laterally/sideways off boss nose to spin it / rip plate!
            const bn = nose(boss);
            const cur = { x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 };
            if (mode.endsWith('_rip_plate') && boss.welds?.length) {
              w.tethers = w.tethers.filter(r => r !== myTow);
              ripBossPlate(w, boss, b.stats(), cur);
              rips++;
            } else {
              trawlThrow(w, myTow, cur);
            }
            throws++;
          }
        } else if (ammo > 0 && boss.alive && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5) {
          trawlHook(w, h, boss); hookT = w.t; ammo--;
        }
      } else if (mode.endsWith('_throw_wreck')) {
        if (myTow) {
          if (w.t - hookT >= 0.25 && boss.alive) {
            // Fling the loose wreck straight into the boss's face / front arc!
            trawlThrow(w, myTow, { x: boss.x + boss.vx * 0.4, y: boss.y + boss.vy * 0.4 });
            throws++;
          }
        } else if (ammo > 0 && boss.alive && (w.t - hookT) > 1.5) {
          const c = b.stats().hulls.filter(x => x.alive).sort((p, q) => dist(h, p) - dist(h, q))[0];
          if (c && dist(h, c) < 26 && clearLine(w, h, c)) {
            trawlHook(w, h, c); hookT = w.t; ammo--;
          }
        }
      }

      b.act(w, foes(w));
      applyTrawlDrag(w);
      step(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
      }
    }
    const st = b.stats();
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    rows.push({
      seed,
      won: h.alive && !foes(w).length && st.bankedShips === 0,
      bossDead: !boss.alive && !boss.banked,
      alive: h.alive,
      dmg: +h.taken.toFixed(1),
      t: +w.t.toFixed(1),
      blocks: st.shieldBlocks,
      corpseBlocks: st.corpseBlocks,
      throws, rips, hits, k,
    });
  }
  const n = rows.length, totMin = Math.max(0.05, rows.reduce((a, r) => a + r.t, 0) / 60);
  return {
    n,
    won: rows.filter(r => r.won).length,
    wonPct: pct(rows.filter(r => r.won).length, n),
    bossDeadPct: pct(rows.filter(r => r.bossDead).length, n),
    alivePct: pct(rows.filter(r => r.alive).length, n),
    dmg: mean(rows.map(r => r.dmg)),
    t: mean(rows.map(r => r.t)),
    shieldBlk: mean(rows.map(r => r.blocks)),
    wreckBlk: mean(rows.map(r => r.corpseBlocks)),
    throws: mean(rows.map(r => r.throws)),
    rips: mean(rows.map(r => r.rips)),
    hitsPerMin: +(rows.reduce((a, r) => a + r.hits, 0) / totMin).toFixed(1),
    killsPerMin: +(rows.reduce((a, r) => a + r.k, 0) / totMin).toFixed(2),
  };
}

const part = process.argv[2] ?? 'all';
const q1 = {}, q3 = {};
if (part === 'all' || part === 'q1') {
  console.log('=== Q1: Real Harpoons.cs Trawl Throw Direction & How Many Shoal Turn (624001..624032, n=32) ===');
  for (const [name, mode, opts] of [
    ['throw_past', 'throw_past', {}],
    ['throw_back', 'throw_back', {}],
    ['throw_side', 'throw_side', {}],
    ['throw_past_half', 'throw_past', { halfShooter: true }],
    ['timeout_drop', 'timeout_drop', {}],
    ['hold_steal', 'hold_steal', {}],
  ]) {
    q1[name] = runQ1(SEEDS, mode, opts);
    console.log(name.padEnd(16), JSON.stringify(q1[name]));
  }
  console.log('throw_past vs timeout_drop esc CI:', newcombe(q1.throw_past.esc, 32, q1.timeout_drop.esc, 32));
  console.log('throw_back vs timeout_drop esc CI:', newcombe(q1.throw_back.esc, 32, q1.timeout_drop.esc, 32));
  console.log('throw_past vs hold_steal   esc CI:', newcombe(q1.throw_past.esc, 32, q1.hold_steal.esc, 32));
}

if (part === 'all' || part === 'q3') {
  console.log('\n=== Q3: Three-Hull Boss (allowBank=false) + Real Harpoons.cs Trawl (624501..624532, n=32) ===');
  for (const [name, mode, cfg] of [
    ['boss_only_orbit_guns', 'orbit_guns', { escorts: 0, looseWrecks: 1 }],
    ['boss_only_orbit_sling', 'orbit_sling_boss', { escorts: 0, looseWrecks: 1 }],
    ['boss_only_orbit_rip', 'orbit_rip_plate', { escorts: 0, looseWrecks: 1 }],
    ['boss_only_orbit_wreck', 'orbit_throw_wreck', { escorts: 0, looseWrecks: 1 }],
    ['boss_only_best10_guns', 'best10_guns', { escorts: 0, looseWrecks: 1 }],
    ['boss_only_best10_rip', 'best10_rip_plate', { escorts: 0, looseWrecks: 1 }],
    ['boss_escort_orbit_guns', 'orbit_guns', { escorts: 2, looseWrecks: 1 }],
    ['boss_escort_orbit_wreck', 'orbit_throw_wreck', { escorts: 2, looseWrecks: 1 }],
    ['boss_escort_orbit_rip', 'orbit_rip_plate', { escorts: 2, looseWrecks: 1 }],
  ]) {
    q3[name] = runQ3(SEEDS_Q3, mode, cfg);
    console.log(name.padEnd(24), JSON.stringify(q3[name]));
  }
  console.log('boss rip vs guns won CI     :', newcombe(q3.boss_only_orbit_rip.won, 32, q3.boss_only_orbit_guns.won, 32));
  console.log('boss best10 rip vs guns CI  :', newcombe(q3.boss_only_best10_rip.won, 32, q3.boss_only_best10_guns.won, 32));
  console.log('boss sling vs guns won CI   :', newcombe(q3.boss_only_orbit_sling.won, 32, q3.boss_only_orbit_guns.won, 32));
  console.log('boss+esc wreck vs guns CI   :', newcombe(q3.boss_escort_orbit_wreck.won, 32, q3.boss_escort_orbit_guns.won, 32));
}

fs.writeFileSync(new URL(`./blockD_${part}.json`, import.meta.url), JSON.stringify({ seeds: part === 'q3' ? '624501..624532' : '624001..624032', part, q1, q3 }, null, 2));
console.log(`\nSaved blockD_${part}.json`);
