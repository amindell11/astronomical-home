// Round 5 dev verification on fresh dev seeds 46013..46028 (16 seeds) — tune & freeze BEFORE held-out validation
import { createWorld, step, foes, dist, headingOf, aimYaw, clamp, wrap, tether, DT } from '../petri/core.mjs';
import { reinforce } from '../petri/more.mjs';
import { getR3Player } from './r3_harness.mjs';
import shoal from './brains/shoal.mjs';

const SEEDS = Array.from({ length: 16 }, (_, i) => 46013 + i);

function flyTo(h, tx, ty, speed = 14) {
  const dx = tx - h.x, dy = ty - h.y, d = Math.hypot(dx, dy) || 1;
  const vx = (dx / d) * Math.min(speed, d * 1.4);
  const vy = (dy / d) * Math.min(speed, d * 1.4);
  const ax = vx - h.vx, ay = vy - h.vy;
  const fx = -Math.sin(h.yaw), fy = Math.cos(h.yaw);
  const rx = Math.cos(h.yaw), ry = Math.sin(h.yaw);
  h.cmd.yaw = aimYaw(h, headingOf(dx, dy));
  h.cmd.thrust = clamp((ax * fx + ay * fy) * 0.25, -1, 1);
  h.cmd.strafe = clamp((ax * rx + ay * ry) * 0.25, -1, 1);
  h.cmd.fire = false;
}

// 1. Pre-notice sorting (30s, player absent)
{
  let closedSum = 0, sortedSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999;
    const b = shoal('shoal');
    // Step once to initialize pile & derelicts
    b.act(w, foes(w));
    const st0 = b.stats();
    const d0 = st0.hulls.filter(c => !c.armed).map(c => dist(c, st0.pile));
    for (let t = 0; t < 1500; t++) {
      b.act(w, foes(w));
      step(w);
    }
    const st1 = b.stats();
    const d1 = st1.hulls.filter(c => !c.armed).map(c => dist(c, st1.pile));
    closedSum += d0.reduce((a, v, i) => a + (v - d1[i]), 0);
    sortedSum += st1.sortedDerelicts;
  }
  console.log(`1. PRE-NOTICE SORT (30s, 16 seeds): mean_closed=${(closedSum / SEEDS.length).toFixed(1)}u  sorted=${(sortedSum / SEEDS.length).toFixed(2)}/3`);
}

// 2. Arrival & non-combat verbs (35s)
function runArrival(mode) {
  let hitFights = 0, dmgSum = 0, sortedSum = 0, warnN = 0, winSum = 0, warnT = 0, hitT = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    const b = shoal('shoal');
    const h = w.hero;
    const hp0 = h.hull + h.shield;
    let firstHit = null, firstWarn = null, warnedLeave = false, betrayed = false;
    let delivered = 0;
    const rushBot = getR3Player('rush');
    for (let tick = 0; tick < 1750; tick++) {
      b.act(w, foes(w));
      const st = b.stats();
      const P = st.pile;
      const team = foes(w);
      const curHp = h.alive ? (h.hull + h.shield) : 0;
      const dmg = Math.max(0, hp0 - curHp);
      if (firstHit === null && dmg > 1) firstHit = w.t;

      // Count noses pointing within 28 deg of hero as visible warning
      if (firstWarn === null && h.alive) {
        let aiming = 0;
        for (const s of team) {
          const ang = Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw));
          if (ang < 0.48 && dist(s, h) < 42) aiming++;
        }
        if (aiming >= 2) firstWarn = w.t;
      }

      if (h.alive && P) {
        const angP = Math.atan2(P.y, P.x);
        const px = -Math.sin(angP), py = Math.cos(angP);
        if (mode === 'quiet_pass') {
          const prog = clamp(w.t / 24, 0, 1);
          const tx = P.x - Math.cos(angP) * 38 + px * (-35 + 70 * prog);
          const ty = P.y - Math.sin(angP) * 38 + py * (-35 + 70 * prog);
          flyTo(h, tx, ty, 11);
        } else if (mode === 'slow_approach') {
          flyTo(h, P.x, P.y, 7.5);
        } else if (mode === 'leave_on_warn') {
          if (firstWarn !== null && w.t >= firstWarn + 0.3) warnedLeave = true;
          if (warnedLeave) flyTo(h, P.x - Math.cos(angP) * 60, P.y - Math.sin(angP) * 60, 16);
          else flyTo(h, P.x, P.y, 7.5);
        } else if (mode === 'quiet_intrude') {
          flyTo(h, P.x, P.y, 15);
        } else if (mode === 'trade_help' || mode === 'betray_trade') {
          const myTow = w.tethers.find(r => r.a === h);
          if (mode === 'betray_trade' && delivered >= 1) {
            betrayed = true;
            rushBot.act(w, h);
          } else if (myTow) {
            if (dist(myTow.b, P) <= P.r - 1.0) {
              w.tethers = w.tethers.filter(r => r !== myTow);
              delivered++;
            } else {
              flyTo(h, P.x, P.y, 13);
            }
          } else {
            const c = st.hulls.find(x => x.alive && !x.armed && !x.sorted && !w.tethers.some(r => r.b === x));
            if (c && delivered < 1) {
              if (dist(h, c) < 7.5) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 25 });
              flyTo(h, c.x, c.y, 15);
            } else {
              // Back out cleanly to 42 u off pile after delivering!
              flyTo(h, P.x - Math.cos(angP) * 44, P.y - Math.sin(angP) * 44, 15);
            }
          }
        } else if (mode === 'steal_wreck') {
          const myTow = w.tethers.find(r => r.a === h);
          if (myTow) {
            flyTo(h, P.x - Math.cos(angP) * 95, P.y - Math.sin(angP) * 95, 16);
          } else {
            const c = st.hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
            if (c) {
              if (dist(h, c) < 7.5) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 25 });
              flyTo(h, c.x, c.y, 16);
            }
          }
        }
      }
      step(w);
    }
    const curHp = h.alive ? (h.hull + h.shield) : 0;
    const dmg = Math.max(0, hp0 - curHp);
    if (dmg > 1) hitFights++;
    dmgSum += dmg;
    sortedSum += b.stats().sortedDerelicts;
    if (firstWarn !== null && firstHit !== null) { warnN++; winSum += (firstHit - firstWarn); warnT += firstWarn; hitT += firstHit; }
  }
  const extra = warnN ? `  warn=${(warnT / warnN).toFixed(1)}s hit=${(hitT / warnN).toFixed(1)}s win=${(winSum / warnN).toFixed(1)}s` : '';
  console.log(`2. ${mode.padEnd(14)} (35s): hit=${hitFights}/16  dmg=${(dmgSum / 16).toFixed(1).padStart(5)}  sorted=${(sortedSum / 16).toFixed(2)}${extra}`);
}

for (const m of ['quiet_pass', 'slow_approach', 'leave_on_warn', 'quiet_intrude', 'trade_help', 'steal_wreck', 'betray_trade']) {
  runArrival(m);
}

// 3. Feed-and-run & Lure-with-wreck vs controls (45s)
function runEscape(mode) {
  let escaped = 0, alive = 0, dmgSum = 0, minDistEnd = 0, pileLeaveSum = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    const b = shoal('shoal');
    const h = w.hero;
    const hp0 = h.hull + h.shield;
    let phase = 'provoke', tEsc = 999, fedDone = false;
    const rushBot = getR3Player('rush');
    for (let tick = 0; tick < 2250; tick++) {
      b.act(w, foes(w));
      const st = b.stats();
      const P = st.pile;
      const team = foes(w);
      if (h.alive && P) {
        const angP = Math.atan2(P.y, P.x);
        const awayX = P.x - Math.cos(angP) * 145;
        const awayY = P.y - Math.sin(angP) * 145;
        if (mode === 'just_run') {
          if (w.t < 4.5) rushBot.act(w, h);
          else flyTo(h, awayX, awayY, 22);
        } else if (mode === 'feed_and_run') {
          if (w.t < 4.5) {
            rushBot.act(w, h);
          } else if (!fedDone) {
            // Grab nearest derelict, drag it out of pile into pursuing pack's path, then release and bolt!
            const myTow = w.tethers.find(r => r.a === h);
            if (myTow) {
              const bHull = myTow.b;
              if (dist(bHull, P) > P.r + 14) {
                w.tethers = w.tethers.filter(r => r !== myTow);
                fedDone = true;
              } else {
                flyTo(h, awayX, awayY, 22);
              }
            } else {
              const c = st.hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
              if (c && w.t < 16) {
                if (dist(h, c) < 8) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 15 });
                flyTo(h, c.x, c.y, 20);
              } else {
                fedDone = true;
              }
            }
          } else {
            flyTo(h, awayX, awayY, 22);
          }
        } else if (mode === 'kill_one_and_run') {
          if (team.length >= 4 && w.t < 15) rushBot.act(w, h);
          else flyTo(h, awayX, awayY, 22);
        } else if (mode === 'lure_with_wreck' || mode === 'lure_empty') {
          const px = -Math.sin(angP), py = Math.cos(angP);
          const lurePt = { x: P.x + px * 58, y: P.y + py * 58 };
          if (mode === 'lure_with_wreck') {
            const myTow = w.tethers.find(r => r.a === h);
            if (myTow) {
              flyTo(h, lurePt.x, lurePt.y, 14);
            } else {
              const c = st.hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
              if (c) {
                if (dist(h, c) < 8) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 45 });
                flyTo(h, c.x, c.y, 16);
              }
            }
          } else {
            if (w.t < 4) flyTo(h, P.x, P.y, 15);
            else flyTo(h, lurePt.x, lurePt.y, 14);
          }
        }
      }
      step(w);
    }
    const team = foes(w);
    const P = b.stats().pile;
    const minD = team.length && h.alive ? Math.min(...team.map(s => dist(s, h))) : 999;
    const meanPileD = team.length && P ? team.reduce((a, s) => a + dist(s, P), 0) / team.length : 0;
    if (h.alive) alive++;
    if (h.alive && minD >= 65) escaped++;
    dmgSum += Math.max(0, hp0 - (h.alive ? h.hull + h.shield : 0));
    minDistEnd += Math.min(150, minD);
    pileLeaveSum += meanPileD;
  }
  console.log(`3. ${mode.padEnd(16)} (45s): alive=${alive}/16  esc(>65u)=${escaped}/16  dmg=${(dmgSum / 16).toFixed(1).padStart(5)}  endD=${(minDistEnd / 16).toFixed(0)}u  packOffPile=${(pileLeaveSum / 16).toFixed(1)}u`);
}
for (const m of ['just_run', 'feed_and_run', 'kill_one_and_run', 'lure_with_wreck', 'lure_empty']) {
  runEscape(m);
}

// 4. Post-death 10s & 15s capture (hero brawls with starting shield stripped so >=1 Shoal reliably survives!)
{
  let heroDied = 0, roped10 = 0, bolted10 = 0, banked10 = 0, bolted15 = 0, banked15 = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    w.hero.shield = 0; w.hero.hull = 110;
    const b = shoal('shoal');
    const bot = getR3Player('rush');
    let tDie = null;
    let r10 = false, b10 = false, k10 = false;
    for (let tick = 0; tick < 3000; tick++) {
      b.act(w, foes(w));
      if (w.hero.alive) bot.act(w, w.hero);
      step(w);
      if (!w.hero.alive && tDie === null) {
        if (foes(w).length === 0) break;
        tDie = w.t; heroDied++;
      }
      if (tDie !== null) {
        const dt = w.t - tDie;
        const st = b.stats();
        if (dt <= 10.05) {
          if (st.playerCorpseRoped) r10 = true;
          if (st.playerCorpseWelded) b10 = true;
          if (st.playerCorpseBanked) k10 = true;
        }
        if (dt >= 15.0) break;
      }
    }
    const st = b.stats();
    if (r10) roped10++;
    if (b10) bolted10++;
    if (k10) banked10++;
    if (st.playerCorpseWelded) bolted15++;
    if (st.playerCorpseBanked) banked15++;
  }
  console.log(`4. POST-DEATH (n=${heroDied}/16): 10s roped=${roped10}/${heroDied} bolted=${bolted10}/${heroDied} banked=${banked10}/${heroDied} | 15s bolted=${bolted15}/${heroDied} banked=${banked15}/${heroDied}`);
}

// 5. Greed check: 1v4 kite49 (90s) + Endless 120s kite49 (petri/more.mjs) for shoal vs shoal_nodock vs shoal_trophy
for (const arm of ['shoal', 'shoal_nodock', 'shoal_trophy']) {
  // 1v4 kite49
  let clr = 0, dead = 0, bankExit = 0, unfin = 0, farFrac = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    const b = shoal(arm);
    const bot = getR3Player('kite49');
    let ticks = 0, farTicks = 0;
    for (let t = 0; t < 4500; t++) {
      b.act(w, foes(w));
      if (w.hero.alive) bot.act(w, w.hero);
      step(w);
      const team = foes(w);
      if (w.hero.alive && team.length) {
        ticks++;
        if (Math.min(...team.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
      if (!w.hero.alive || team.length === 0) break;
    }
    const st = b.stats();
    farFrac += ticks ? farTicks / ticks : 0;
    if (!w.hero.alive) dead++;
    else if (foes(w).length === 0) { if (st.bankedShips > 0) bankExit++; else clr++; }
    else unfin++;
  }

  // Endless 120s kite49
  let eAlive = 0, e2w = 0, e3w = 0, eBnk = 0, eFar = 0;
  for (const seed of SEEDS) {
    const w = createWorld({ seed, faction: 'shoal' });
    const b = shoal(arm);
    const moreTick = reinforce(w, 'shoal');
    const bot = getR3Player('kite49');
    let maxW = 0, ticks = 0, farTicks = 0;
    for (let t = 0; t < 6000; t++) {
      moreTick();
      b.act(w, foes(w));
      if (w.hero.alive) bot.act(w, w.hero);
      step(w);
      const team = foes(w);
      for (const s of team) maxW = Math.max(maxW, s.welds?.length ?? 0);
      if (w.hero.alive && team.length) {
        ticks++;
        if (Math.min(...team.map(s => dist(s, w.hero))) > 60) farTicks++;
      }
      if (!w.hero.alive) break;
    }
    if (w.hero.alive) eAlive++;
    if (maxW >= 2) e2w++;
    if (maxW >= 3) e3w++;
    eBnk += b.stats().bankedHulls;
    eFar += ticks ? farTicks / ticks : 0;
  }
  console.log(`5. ${arm.padEnd(13)} | 1v4 kite49: clr=${clr}/16 dead=${dead}/16 bnkExit=${bankExit}/16 unfin=${unfin}/16 >60u=${(100 * farFrac / 16).toFixed(0)}% | end120: alive=${eAlive}/16 2w=${e2w}/16 3w=${e3w}/16 bnkH=${(eBnk / 16).toFixed(1)} >60u=${(100 * eFar / 16).toFixed(0)}%`);
}
