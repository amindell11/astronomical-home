// Round 6 Held-Out Block J (fresh seeds 629001..629048, n=48, bump=game, heals=all, wrecks=soft):
//  J0: Tick-for-tick parity between play.html variant scrapWeld('boss') (via b.press/w._shoalUi)
//      and a standalone scored harness calling attachPhysicalWeld + ripBossPlate directly.
//  J1: Tougher boss-rip evaluation (n=48, boss_only & boss+2escorts):
//      - Human harpoon misses (cursor ray wanders with Opus HANDS delay/wander, narrow corridor, misses burn a charge)
//      - Boss tug-of-war telemetry: hookMissPct, rips, boss re-welds of torn-off plates, boss chasing ripped hulls,
//        and share of time the boss keeps a bolted shield between itself and the player.
//      - Controls: guns only, hook-and-spin only (no rip), perfect-hook rip, human-miss rip (best10 & typical),
//        plus human-miss rip against a live-to-bring-home boss!
import fs from 'node:fs';
import {
  createWorld, step, foes, dist, headingOf, aimYaw, wrap, nose, dash, clamp,
  clearLine, rocksNear, rng, SHIPS
} from '../../petri/core.mjs';
import scrapWeld, { attachPhysicalWeld, weldWorldPos, ripBossPlate } from '../brains/scrap_weld.mjs';
import shoalR6 from '../brains/shoal.mjs';
import { TRAWL, trawlHook, trawlThrow, applyTrawlDrag, pickTrawlTarget } from './trawl_util.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean } from './stats.mjs';

const RAD = Math.PI / 180;
const HANDS_B10 = { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 };
const HANDS_TYP = { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

// J0: Tick-for-tick parity check between play.html scrapWeld('boss') (driving E via w._shoalUi.request)
// and an independent direct harness using shoalR6 + attachPhysicalWeld + ripBossPlate directly.
function runParityCheck(seeds) {
  let maxErr = 0, totalTicks = 0, totalRipsA = 0, totalRipsB = 0;
  for (const seed of seeds) {
    // Arm A: exact play.html path (scrapWeld('boss'), pressing E via w._shoalUi.request)
    const wA = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 0, rivals: 1 } });
    const bA = scrapWeld('boss', { derelicts: 1, live: false });
    const pA = brush(late(ring26(wA, { hands: HANDS_B10 })), 5);
    wA._shoalUi = { cursor: null, request: null };

    // Arm B: direct harness calling shoalR6 + onInit + ripBossPlate via b.press
    const wB = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft', team: { faction: 'shoal', minions: 0, rivals: 1 } });
    const bB = shoalR6('shoal', {
      derelicts: 1, allowBank: false, live: false,
      onInit(w, team, hulls) {
        const boss = team.find(s => s.rank === 'rival') ?? team[0];
        for (let i = 0; i < 3; i++) attachPhysicalWeld(w, boss, {
          id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia,
          x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 },
        }, { enableShield: true, enableGun: true });
        if (hulls.length) {
          const c = hulls[0], dx = boss.x - w.hero.x, dy = boss.y - w.hero.y, L = Math.hypot(dx, dy) || 1;
          c.x = w.hero.x + (dx / L) * 16; c.y = w.hero.y + (dy / L) * 16; c.vx = 0; c.vy = 0; c.sorted = false;
        }
      },
    });
    const pB = brush(late(ring26(wB, { hands: HANDS_B10 })), 5);

    let hookTA = -9, hookTB = -9;
    while (wA.t < 45 && wA.hero.alive && foes(wA).length) {
      pA.act(wA, wA.hero);
      pB.act(wB, wB.hero);
      const bossA = foes(wA).find(s => s.rank === 'rival');
      const bossB = foes(wB).find(s => s.rank === 'rival');
      const towA = wA.tethers.find(r => r.a === wA.hero && r.isTrawl);
      const towB = wB.tethers.find(r => r.a === wB.hero && r.isTrawl);
      if (towA && bossA && wA.t - hookTA >= 0.45) {
        const bn = nose(bossA);
        wA._shoalUi.request = { x: bossA.x + bn.y * 40, y: bossA.y - bn.x * 40 };
      } else if (!towA && bossA && dist(wA.hero, bossA) < 30 && clearLine(wA, wA.hero, bossA) && (wA.t - hookTA) > 1.5) {
        wA._shoalUi.request = { x: bossA.x, y: bossA.y }; hookTA = wA.t;
      }
      if (towB && bossB && wB.t - hookTB >= 0.45) {
        const bn = nose(bossB);
        bB.press({ x: bossB.x + bn.y * 40, y: bossB.y - bn.x * 40 });
      } else if (!towB && bossB && dist(wB.hero, bossB) < 30 && clearLine(wB, wB.hero, bossB) && (wB.t - hookTB) > 1.5) {
        bB.press({ x: bossB.x, y: bossB.y }); hookTB = wB.t;
      }
      bA.act(wA, foes(wA)); step(wA);
      bB.act(wB, foes(wB)); step(wB);
      totalTicks++;
      for (let i = 0; i < wA.ships.length; i++) {
        const a = wA.ships[i], b = wB.ships[i];
        const e = Math.max(Math.abs(a.x - b.x), Math.abs(a.y - b.y), Math.abs(a.vx - b.vx), Math.abs(a.vy - b.vy), Math.abs(a.yaw - b.yaw), Math.abs(a.hull - b.hull), Math.abs(a.shield - b.shield), Math.abs((a.welds?.length ?? 0) - (b.welds?.length ?? 0)));
        if (e > maxErr) maxErr = e;
      }
    }
    totalRipsA += wA.events.filter(e => e.e === 'rip_plate').length;
    totalRipsB += wB.events.filter(e => e.e === 'rip_plate').length;
  }
  return { seeds: seeds.length, totalTicks, maxErr, totalRipsA, totalRipsB, exact: maxErr === 0 && totalRipsA === totalRipsB };
}

// J1: Boss fight with optional human harpoon aim error (wandering cursor ray, misses waste a charge!)
// plus boss tug-of-war telemetry (rewelds, chasing ripped hulls, shield facing fraction).
function runBossCell(seeds, mode, { escorts = 0, live = false, recordSeed = null } = {}) {
  const rows = [];
  let savedTrace = null;
  for (const seed of seeds) {
    const w = createWorld({
      seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', wrecks: 'soft',
      team: { faction: 'shoal', minions: escorts, rivals: 1 },
    });
    const b = scrapWeld('boss', { derelicts: 1, live });
    const h = w.hero;
    const isTyp = mode.startsWith('typical');
    const handCfg = isTyp ? HANDS_TYP : HANDS_B10;
    const basePilot = brush(late(ring26(w, { hands: handCfg })), 5);
    const hr = rng(seed * 7331 + 19);
    const useHarpoon = !mode.endsWith('_guns');
    const isSpinOnly = mode.endsWith('_spin');
    const isHumanHook = mode.endsWith('_human');
    const useRip = useHarpoon && !isSpinOnly;

    // Human cursor tracking state for harpoon casts (matches Opus HANDS delay + OU wander!)
    let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammoShadow = 3, reloadShadow = 0;
    let hooksFired = 0, hookHits = 0, hookMisses = 0, rips = 0, rewelds = 0, chasedRipped = false;
    let shieldTicks = 0, weldAliveTicks = 0, e0 = 0, hits = 0;
    const rippedIds = new Set();
    const traceFrames = seed === recordSeed ? [] : null;
    let boss = null;

    while (w.t < 75 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (!boss) boss = foes(w).find(s => s.rank === 'rival') ?? foes(w)[0];
      if (ammoShadow < 3 && (reloadShadow += 0.02) >= 6) { ammoShadow++; reloadShadow = 0; }

      // Update human cursor lag & OU angle wander on boss
      let curAim = boss ? { x: boss.x, y: boss.y } : { x: 0, y: 0 };
      if (boss?.alive && isHumanHook) {
        seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
        while (seenBoss.length > 1 && w.t - seenBoss[1].t >= handCfg.see) seenBoss.shift();
        const sb = seenBoss[0], age = w.t - sb.t;
        const px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02;
        hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = handCfg.start + (handCfg.wander - handCfg.start) * Math.min(1, hOn / handCfg.tighten);
        const trueAng = Math.atan2(py - h.y, px - h.x);
        const errAng = trueAng + hwx * sigDeg * RAD;
        const dP = Math.hypot(px - h.x, py - h.y) || 20;
        curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
      }

      const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
      if (useHarpoon && boss?.alive) {
        if (myTow) {
          if (w.t - hookT >= 0.45) {
            const bn = nose(boss);
            const throwCur = { x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 };
            if (useRip) {
              b.press(throwCur);
            } else {
              // Spin-only control: use trawlThrow directly (no plate rip)
              trawlThrow(w, myTow, throwCur);
            }
          }
        } else if (ammoShadow > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && (boss.welds?.length || isSpinOnly)) {
          hooksFired++; ammoShadow--; hookT = w.t;
          if (isSpinOnly) {
            trawlHook(w, h, boss); hookHits++;
          } else {
            b.press(isHumanHook ? curAim : { x: boss.x, y: boss.y, pad: 4.5 });
          }
        }
      }

      b.act(w, foes(w));
      if (isSpinOnly) applyTrawlDrag(w);
      step(w);

      // Process events for hits, misses, rips, re-welds
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0 && e.id > 0 && w.ships.some(o => o.id === e.id && o.side === 1)) hits++;
        if (e.e === 'trawl_miss') hookMisses++;
        if (e.e === 'rip_plate') { rips++; const st = b.stats(); const lastH = st.hulls.at(-1); if (lastH) rippedIds.add(lastH.id); }
        if (e.e === 'weld' && boss && e.id === boss.id && w.t > 0.1) rewelds++;
      }

      // Check whether boss turned and roped a ripped plate, and whether a bolted plate faces the player
      if (boss?.alive) {
        if (!chasedRipped && rippedIds.size > 0) {
          if (w.tethers.some(r => r.a === boss && rippedIds.has(r.b.id))) chasedRipped = true;
        }
        if (boss.welds?.length && w.tick % 5 === 0) {
          weldAliveTicks++;
          // Does any bolted plate sit closer to hero than boss center (within front shield arc)?
          const dx = h.x - boss.x, dy = h.y - boss.y, L = Math.hypot(dx, dy) || 1;
          const covered = boss.welds.some(wld => {
            const wp = weldWorldPos(boss, wld);
            const wx = wp.x - boss.x, wy = wp.y - boss.y, wL = Math.hypot(wx, wy) || 1;
            return (wx * dx + wy * dy) / (wL * L) > 0.55;
          });
          if (covered) shieldTicks++;
        }
      }
      if (traceFrames && w.tick % 5 === 0) {
        const st = b.stats();
        traceFrames.push({
          t: +w.t.toFixed(2),
          hero: [h.x, h.y, h.yaw],
          boss: boss?.alive ? [boss.x, boss.y, boss.yaw, (boss.welds ?? []).map(wld => { const wp = weldWorldPos(boss, wld); return [wp.x, wp.y]; })] : null,
          hulls: st.hulls.filter(c => c.alive).map(c => [c.x, c.y, c.armed ? 1 : 0, rippedIds.has(c.id) ? 1 : 0]),
          ropes: w.tethers.map(r => [r.a.x, r.a.y, r.b.x, r.b.y, r.isTrawl ? 1 : 0]),
        });
      }
    }
    hookHits = hooksFired - hookMisses;
    const st = b.stats();
    const k = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked && s.rank !== 'salvage').length;
    rows.push({
      seed,
      won: h.alive && !foes(w).length && st.bankedShips === 0,
      bossDead: !boss?.alive && !boss?.banked,
      alive: h.alive, dmg: +h.taken.toFixed(1), t: +w.t.toFixed(1),
      hooksFired, hookHits, hookMisses, rips, rewelds, chasedRipped,
      shieldFacePct: weldAliveTicks ? +(100 * shieldTicks / weldAliveTicks).toFixed(1) : 0,
      hits, k,
    });
    if (traceFrames && !savedTrace) savedTrace = { seed, mode, rips, rewelds, chasedRipped, won: h.alive && !foes(w).length, frames: traceFrames };
  }
  const n = rows.length, totMin = Math.max(0.05, rows.reduce((a, r) => a + r.t, 0) / 60);
  const totHooks = rows.reduce((a, r) => a + r.hooksFired, 0);
  const totMiss = rows.reduce((a, r) => a + r.hookMisses, 0);
  return {
    summary: {
      n, won: rows.filter(r => r.won).length, wonPct: pct(rows.filter(r => r.won).length, n),
      bossDeadPct: pct(rows.filter(r => r.bossDead).length, n),
      alivePct: pct(rows.filter(r => r.alive).length, n),
      dmg: mean(rows.map(r => r.dmg)), t: mean(rows.map(r => r.t)),
      hooksFired: mean(rows.map(r => r.hooksFired)),
      hookMissPct: totHooks ? +(100 * totMiss / totHooks).toFixed(1) : 0,
      rips: mean(rows.map(r => r.rips)),
      rewelds: mean(rows.map(r => r.rewelds)),
      reweldAnyPct: pct(rows.filter(r => r.rewelds > 0).length, n),
      chasedRippedPct: pct(rows.filter(r => r.chasedRipped).length, n),
      shieldFacePct: mean(rows.map(r => r.shieldFacePct)),
      hm: +(rows.reduce((a, r) => a + r.hits, 0) / totMin).toFixed(1),
      km: +(rows.reduce((a, r) => a + r.k, 0) / totMin).toFixed(2),
    },
    trace: savedTrace,
  };
}

const SEEDS = Array.from({ length: 48 }, (_, i) => 629001 + i);
const liveArg = process.argv[2] ?? 'marg';
const LIVE_MODE = liveArg === 'true' ? true : (liveArg === 'false' ? false : liveArg);

console.log('=== Held-Out Block J0: Tick-for-tick play.html vs direct harness parity (8 seeds 629001..629008) ===');
const parity = runParityCheck(SEEDS.slice(0, 8));
console.log('parity:', JSON.stringify(parity));

console.log('\n=== Held-Out Block J1: Tougher Boss Rip & Tug-of-War (629001..629048, n=48, game+soft) ===');
const results = {};
let bestTrace = null;
for (const [label, mode, cfg] of [
  ['boss0_b10_guns',      'best10_guns',   { escorts: 0, live: false }],
  ['boss0_b10_spin',      'best10_spin',   { escorts: 0, live: false }],
  ['boss0_b10_rip_perf',  'best10_perf',   { escorts: 0, live: false }],
  ['boss0_b10_rip_human', 'best10_human',  { escorts: 0, live: false, recordSeed: 629005 }],
  ['boss0_b10_rip_live',  'best10_human',  { escorts: 0, live: LIVE_MODE }],
  ['boss0_typ_guns',      'typical_guns',  { escorts: 0, live: false }],
  ['boss0_typ_rip_human', 'typical_human', { escorts: 0, live: false, recordSeed: 629003 }],
  ['boss2_b10_guns',      'best10_guns',   { escorts: 2, live: false }],
  ['boss2_b10_rip_human', 'best10_human',  { escorts: 2, live: false }],
  ['boss2_typ_guns',      'typical_guns',  { escorts: 2, live: false }],
  ['boss2_typ_rip_human', 'typical_human', { escorts: 2, live: false }],
]) {
  const { summary: r, trace } = runBossCell(SEEDS, mode, cfg);
  results[label] = r;
  if (trace && (!bestTrace || trace.rewelds > bestTrace.rewelds)) bestTrace = trace;
  console.log(`${label.padEnd(20)} won=${String(r.wonPct).padStart(5)}% (${r.won}/48) alive=${r.alivePct}% dmg=${r.dmg} t=${r.t}s | hooks=${r.hooksFired} miss=${r.hookMissPct}% rips=${r.rips} rewelds=${r.rewelds} (${r.reweldAnyPct}%) chase=${r.chasedRippedPct}% shdFace=${r.shieldFacePct}% h/m=${r.hm} k/m=${r.km}`);
}
console.log('boss0 b10 human_rip vs guns CI:', newcombe(results.boss0_b10_rip_human.won, 48, results.boss0_b10_guns.won, 48));
console.log('boss0 b10 human_rip vs spin CI:', newcombe(results.boss0_b10_rip_human.won, 48, results.boss0_b10_spin.won, 48));
console.log('boss0 typ human_rip vs guns CI:', newcombe(results.boss0_typ_rip_human.won, 48, results.boss0_typ_guns.won, 48));
console.log('boss2 b10 human_rip vs guns CI:', newcombe(results.boss2_b10_rip_human.won, 48, results.boss2_b10_guns.won, 48));
console.log('boss2 typ human_rip vs guns CI:', newcombe(results.boss2_typ_rip_human.won, 48, results.boss2_typ_guns.won, 48));

fs.writeFileSync(new URL('./blockJ_boss.json', import.meta.url), JSON.stringify({ seeds: '629001..629048', parity, results }, null, 2));
if (bestTrace) fs.writeFileSync(new URL('./r6_boss_tug_trace.json', import.meta.url), JSON.stringify(bestTrace));
console.log('Saved blockJ_boss.json');
