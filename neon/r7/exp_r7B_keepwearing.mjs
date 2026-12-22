// Round 7 Held-Out Block R7-B (fresh untouched seeds 632001..632048, n=48, friends=game, bump=game, heals=all, soft):
// Question 2: "What would make them keep wearing instead of leaving? Whatever you try, the 49 u stalemate mustn't come back."
// Runs the frozen pure-want frontier (selected strictly on dev 630001..630016, guesses recorded in neon/r7/guesses.md BEFORE running):
//   - p1    : baseline + primary pure-want candidate (home_and_greed)
//   - p2    : secondary frontier arm (hag_bank035 / bank025) + no_bank upper bound + clock5s & quiet_pass regression guard
//   - merge : merges p1 & p2 into blockR7B_keepwearing.json with exact Newcombe-Wilson 95% CIs
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, wrap } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoalDev from './shoal_r7_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { camera } from '../../opus/r4/screen.mjs';
import { getR5Player } from '../r5_harness.mjs';
import { newcombe, pct, mean, median } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 632001 + i);
const HANDS = { best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 } };
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

const ARMS = {
  baseline:       { stayMode: 'baseline' },
  home_and_greed: { stayMode: 'home_and_greed', rHome: 48 },
  hag_58:         { stayMode: 'home_and_greed', rHome: 58 },
  no_bank:        { allowBank: false },
};

function run1v4Kite(seeds, cfg) {
  let clr = 0, bank = 0, unf = 0, alive = 0, farN = 0, totN = 0, onN = 0;
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b = shoalDev('shoal', cfg), h = w.hero, cam = camera();
    const p = brush(late(getR5Player('kite49', b)), 5);
    while (w.t < 90 && h.alive && foes(w).length) {
      p.act(w, h); b.act(w, foes(w)); step(w);
      const F = foes(w), near = F.reduce((a, s) => !a || dist(s, h) < dist(a, h) ? s : a, null);
      cam.look(h, F, near);
      if (w.tick % 5 === 0 && F.length) {
        totN++;
        if (F.every(s => dist(s, h) > 60)) farN++;
        if (near && cam.sees(near)) onN++;
      }
    }
    const st = b.stats();
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) { if (st.bankedShips > 0) bank++; else clr++; } else if (h.alive) unf++;
  }
  const n = seeds.length;
  return { n, clr, clrPct: pct(clr, n), bank, bankPct: pct(bank, n), unf, unfPct: pct(unf, n), alive, alivePct: pct(alive, n), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1), onScreenPct: +(100 * onN / Math.max(1, totN)).toFixed(1) };
}

function runEndless(seeds, cfg, pilName, maxT = 180) {
  let w1_90 = 0, w2_90 = 0, w3_90 = 0, w1_180 = 0, w2_180 = 0, w3_180 = 0, a90 = 0, a180 = 0, totBank = 0, farN = 0, totN = 0;
  const t1s = [], t2s = [], t3s = [];
  for (const seed of seeds) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal');
    const b = shoalDev('shoal', cfg), h = w.hero;
    const p = pilName === 'kite49'
      ? brush(late(getR5Player('kite49', b)), 5)
      : brush(late(ring26(w, { hands: HANDS.best10, side: 'plain', pull: 0 })), 5);
    let m90 = 0, m180 = 0, ok90 = false, t1 = null, t2 = null, t3 = null;
    while (w.t < maxT && h.alive) {
      more(); p.act(w, h); b.act(w, foes(w)); step(w);
      for (const s of foes(w)) {
        const nw = s.welds?.length ?? 0;
        if (nw >= 1 && t1 === null) t1 = w.t;
        if (nw >= 2 && t2 === null) t2 = w.t;
        if (nw >= 3 && t3 === null) t3 = w.t;
        if (w.t <= 90 && nw > m90) m90 = nw;
        if (nw > m180) m180 = nw;
      }
      if (!ok90 && w.t >= 90) ok90 = true;
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
    }
    if (m90 >= 1) w1_90++; if (m90 >= 2) w2_90++; if (m90 >= 3) w3_90++;
    if (m180 >= 1) w1_180++; if (m180 >= 2) w2_180++; if (m180 >= 3) w3_180++;
    if (t1 != null) t1s.push(t1); if (t2 != null) t2s.push(t2); if (t3 != null) t3s.push(t3);
    if (ok90 || (h.alive && w.t >= 90)) a90++;
    if (h.alive) a180++;
    totBank += b.stats().bankedHulls;
  }
  const n = seeds.length;
  return {
    n, w1_90, w2_90, w3_90, w1_180, w2_180, w3_180, a90, a180,
    w1_90Pct: pct(w1_90, n), w2_90Pct: pct(w2_90, n), w3_90Pct: pct(w3_90, n),
    w1_180Pct: pct(w1_180, n), w2_180Pct: pct(w2_180, n), w3_180Pct: pct(w3_180, n),
    a90Pct: pct(a90, n), a180Pct: pct(a180, n),
    medT1: median(t1s), medT2: median(t2s), medT3: median(t3s),
    bankedHulls: +(totBank / n).toFixed(2), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1),
  };
}

function runClock5sAndQuiet(seeds, cfg) {
  let cHit = 0, cShot = 0, qHit = 0;
  const nose30 = [];
  for (let i = 0; i < seeds.length; i++) {
    const seed = seeds[i];
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
    const b = shoalDev('shoal', cfg), h = w.hero;
    h.x = 400; h.y = 400; h.vx = 0; h.vy = 0;
    w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const C = b.stats().pile;
    const ang = (i * 2.39996) % (2 * Math.PI), ux = Math.cos(ang), uy = Math.sin(ang);
    h.x = C.x + ux * 65; h.y = C.y + uy * 65; h.vx = 0; h.vy = 0; h.yaw = headingOf(-ux, -uy);
    for (const k of rocksNear(w, h, 4)) { const L = dist(h, k) || 1; h.x = k.x + (h.x - k.x) / L * (k.r + 4); h.y = k.y + (h.y - k.y) / L * (k.r + 4); }
    h.taken = 0;
    const plan = makePlanner({ samples: 32 }); let out = { thrust: 0, strafe: 0 };
    const t0 = w.t; let got30 = false, e0 = w.events.length, tookShot = false;
    while (w.t - t0 < 30 && h.alive) {
      const leaving = (w.t - t0) >= 5.0;
      const dx = C.x - h.x, dy = C.y - h.y, m = Math.hypot(dx, dy) || 1;
      const want = leaving ? { x: ux * 20, y: uy * 20 } : (m > 3 ? { x: dx / m * 8, y: dy / m * 8 } : { x: 0, y: 0 });
      if (w.tick % 5 === 0) {
        const R = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k) => ((q.vx - want.x) ** 2 + (q.vy - want.y) ** 2) / 60 + safety(q, k, h, R, []), () => headingOf(want.x || ux, want.y || uy));
      }
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
      b.act(w, foes(w)); step(w);
      if (!got30 && dist(h, C) <= 32) {
        got30 = true;
        const F = foes(w);
        if (F.length) nose30.push(mean(F.map(s => Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw)) * 180 / Math.PI)));
      }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.id === 0 && e.by > 0) tookShot = true;
      }
    }
    if (h.taken > 0) cHit++;
    if (tookShot) cShot++;

    const w2 = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const b2 = shoalDev('shoal', cfg), p2 = getR5Player('quiet_pass', b2);
    while (w2.t < 35 && w2.hero.alive) { p2.act(w2, w2.hero); b2.act(w2, foes(w2)); step(w2); }
    if (w2.hero.taken > 0) qHit++;
  }
  return { n: seeds.length, clockHit: cHit, clockShot: cShot, medNose30Deg: median(nose30), quietHit: qHit };
}

function evalArm(name) {
  const cfg = ARMS[name];
  const k4 = run1v4Kite(SEEDS, cfg);
  const eP = runEndless(SEEDS, cfg, 'plain26_best10', 180);
  const eK = runEndless(SEEDS, cfg, 'kite49', 180);
  const guard = (name === 'baseline' || name === 'home_and_greed' || name === 'hag_58') ? runClock5sAndQuiet(SEEDS, cfg) : null;
  console.log(`${name.padEnd(15)} | 1v4_k49 unf=${k4.unfPct}% (${k4.unf}/48) bnk=${k4.bankPct}% >60u=${k4.farPct}% scr=${k4.onScreenPct}% | end_b10 1/2/3@90=${eP.w1_90Pct}/${eP.w2_90Pct}/${eP.w3_90Pct}% 2/3@180=${eP.w2_180Pct}/${eP.w3_180Pct}% (t3=${eP.medT3}s a90=${eP.a90Pct}% bnk=${eP.bankedHulls}) | end_k49 1/2/3@90=${eK.w1_90Pct}/${eK.w2_90Pct}/${eK.w3_90Pct}% 2/3@180=${eK.w2_180Pct}/${eK.w3_180Pct}% (t3=${eK.medT3}s bnk=${eK.bankedHulls} >60u=${eK.farPct}%)`);
  if (guard) console.log(`  guard[${name}]: clockHit=${guard.clockHit}/48 clockShot=${guard.clockShot}/48 nose30=${guard.medNose30Deg}deg quietHit=${guard.quietHit}/48`);
  return { k4, end_plain_best10: eP, end_kite49: eK, guard };
}

const part = process.argv[2] ?? 'p1';
if (part === 'p1') {
  console.log('=== Held-Out Block R7-B p1 (632001..632048, n=48, friends+bump+heals+soft) ===');
  const out = { baseline: evalArm('baseline'), home_and_greed: evalArm('home_and_greed') };
  fs.writeFileSync(new URL('./blockR7B_p1.json', import.meta.url), JSON.stringify(out, null, 2));
  console.log('Saved blockR7B_p1.json');
} else if (part === 'p2') {
  console.log('=== Held-Out Block R7-B p2 (632001..632048, n=48, friends+bump+heals+soft) ===');
  const out = { hag_58: evalArm('hag_58'), no_bank: evalArm('no_bank') };
  fs.writeFileSync(new URL('./blockR7B_p2.json', import.meta.url), JSON.stringify(out, null, 2));
  console.log('Saved blockR7B_p2.json');
} else if (part === 'merge') {
  const p1 = JSON.parse(fs.readFileSync(new URL('./blockR7B_p1.json', import.meta.url), 'utf8'));
  const p2 = JSON.parse(fs.readFileSync(new URL('./blockR7B_p2.json', import.meta.url), 'utf8'));
  const arms = { ...p1, ...p2 };
  const base = arms.baseline;
  const comparisons = {};
  for (const name of Object.keys(arms)) {
    if (name === 'baseline') continue;
    const a = arms[name];
    comparisons[name] = {
      v4_unf_vs_base: newcombe(a.k4.unf, 48, base.k4.unf, 48),
      b10_a90_vs_base: newcombe(a.end_plain_best10.a90, 48, base.end_plain_best10.a90, 48),
      b10_w2_90_vs_base: newcombe(a.end_plain_best10.w2_90, 48, base.end_plain_best10.w2_90, 48),
      b10_w3_90_vs_base: newcombe(a.end_plain_best10.w3_90, 48, base.end_plain_best10.w3_90, 48),
      b10_w3_180_vs_base: newcombe(a.end_plain_best10.w3_180, 48, base.end_plain_best10.w3_180, 48),
      k49_w2_180_vs_base: newcombe(a.end_kite49.w2_180, 48, base.end_kite49.w2_180, 48),
      k49_w3_180_vs_base: newcombe(a.end_kite49.w3_180, 48, base.end_kite49.w3_180, 48),
    };
    console.log(`CI [${name} vs baseline]:`, JSON.stringify(comparisons[name]));
  }
  fs.writeFileSync(new URL('./blockR7B_keepwearing.json', import.meta.url), JSON.stringify({ seeds: '632001..632048', arms, comparisons }, null, 2));
  console.log('Saved blockR7B_keepwearing.json');
}
