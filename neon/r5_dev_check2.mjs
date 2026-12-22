// Final Round 5 dev verification on fresh dev seeds 46021..46032 (12 seeds) before FREEZE
import { createWorld, step, foes, dist, headingOf, wrap } from '../petri/core.mjs';
import { reinforce } from '../petri/more.mjs';
import shoal from './brains/shoal.mjs';
import { getR5Player } from './r5_harness.mjs';

const SEEDS = Array.from({ length: 12 }, (_, i) => 46021 + i);
const mkW = (seed) => createWorld({ seed, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'shoal', minions: 3, rivals: 1 } });

// 1. Pre-notice sorting (30s)
{
  let closed = 0, sorted = 0;
  for (const seed of SEEDS) {
    const w = mkW(seed);
    w.hero.alive = false; w.hero.x = 9999; w.hero.y = 9999;
    const b = shoal('shoal');
    b.act(w, foes(w));
    const st0 = b.stats();
    const d0 = st0.hulls.filter(c => !c.armed).map(c => dist(c, st0.pile));
    for (let t = 0; t < 1500; t++) { b.act(w, foes(w)); step(w); }
    const st1 = b.stats();
    const d1 = st1.hulls.filter(c => !c.armed).map(c => dist(c, st1.pile));
    closed += d0.reduce((a, v, i) => a + (v - d1[i]), 0);
    sorted += st1.sortedDerelicts;
  }
  console.log(`1. PRE-NOTICE (30s, 12s): closed=${(closed / 12).toFixed(1)}u  sorted=${(sorted / 12).toFixed(2)}/3`);
}

// 2. Non-wipe & break tests (35-45s)
const POLS = [
  'quiet_pass', 'slow_approach', 'leave_on_warn', 'quiet_intrude',
  'trade_help', 'shove_help', 'steal_wreck', 'betray_trade',
  'just_run', 'feed_and_run', 'kill_one_and_run', 'feed_too_close',
  'lure_with_wreck', 'lure_empty',
];
for (const pol of POLS) {
  let hit = 0, alive = 0, esc = 0, dmg = 0, offP = 0, wN = 0, wSum = 0;
  const dur = (pol.includes('run') || pol.includes('lure')) ? 45 : 35;
  for (const seed of SEEDS) {
    const w = mkW(seed);
    const b = shoal('shoal');
    const p = getR5Player(pol, b);
    let fw = null, fh = null, evIdx = 0, foeShotDmg = 0;
    while (w.t < dur && w.hero.alive) {
      p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      for (; evIdx < w.events.length; evIdx++) {
        const ev = w.events[evIdx];
        if (ev.e === 'hit' && ev.id === 0 && ev.by > 0) foeShotDmg += ev.dmg;
      }
      if (fh === null && foeShotDmg > 1) fh = w.t;
      if (fw === null && w.hero.alive) {
        let aim = 0;
        for (const s of foes(w)) if (Math.abs(wrap(headingOf(w.hero.x - s.x, w.hero.y - s.y) - s.yaw)) < 0.48 && dist(s, w.hero) < 44) aim++;
        if (aim >= 2) fw = w.t;
      }
    }
    const team = foes(w), P = b.stats().pile;
    const minD = team.length && w.hero.alive ? Math.min(...team.map(s => dist(s, w.hero))) : (w.hero.alive ? 150 : 0);
    if (foeShotDmg > 1) hit++;
    if (w.hero.alive) alive++;
    if (w.hero.alive && minD >= 65) esc++;
    dmg += foeShotDmg;
    offP += team.length && P ? team.reduce((a, s) => a + dist(s, P), 0) / team.length : 0;
    if (fw !== null && fh !== null) { wN++; wSum += (fh - fw); }
  }
  const ex = wN ? ` win=${(wSum / wN).toFixed(1)}s` : '';
  console.log(`2. ${pol.padEnd(16)}: hit=${String(hit).padStart(2)}/12 alive=${String(alive).padStart(2)}/12 esc=${String(esc).padStart(2)}/12 dmg=${(dmg / 12).toFixed(1).padStart(5)} offP=${(offP / 12).toFixed(1).padStart(4)}u${ex}`);
}

// 3. Post-death 10s & 15s
{
  let elig = 0, r10 = 0, b10 = 0, k10 = 0, b15 = 0, k15 = 0;
  for (const seed of SEEDS) {
    const w = mkW(seed);
    w.hero.shield = 0; w.hero.hull = 115;
    const b = shoal('shoal');
    const p = getR5Player('rush', b);
    let tDie = null, ar = false, ab = false, ak = false;
    for (let t = 0; t < 3000; t++) {
      if (w.hero.alive) p.act(w, w.hero);
      b.act(w, foes(w));
      step(w);
      if (!w.hero.alive && tDie === null) { if (!foes(w).length) break; tDie = w.t; elig++; }
      if (tDie !== null) {
        const dt = w.t - tDie, st = b.stats();
        if (dt <= 10.05) { if (st.playerCorpseRoped) ar = true; if (st.playerCorpseWelded) ab = true; if (st.playerCorpseBanked) ak = true; }
        if (dt >= 15.0) break;
      }
    }
    if (ar) r10++; if (ab) b10++; if (ak) k10++;
    if (b.stats().playerCorpseWelded) b15++;
    if (b.stats().playerCorpseBanked) k15++;
  }
  console.log(`3. POST-DEATH (n=${elig}/12): 10s rope=${r10}/${elig} bolt=${b10}/${elig} bank=${k10}/${elig} | 15s bolt=${b15}/${elig} bank=${k15}/${elig}`);
}

// 4. Greed & Bosses: 1v4 kite49 (90s) + Endless 120s kite49
for (const arm of ['shoal', 'shoal_nodock', 'shoal_trophy']) {
  let clr = 0, dead = 0, bnk = 0, unf = 0, far = 0;
  for (const seed of SEEDS) {
    const w = mkW(seed); const b = shoal(arm); const p = getR5Player('kite49', b);
    let tks = 0, fks = 0;
    while (w.t < 90 && w.hero.alive && foes(w).length) {
      p.act(w, w.hero); b.act(w, foes(w)); step(w);
      if (w.tick % 10 === 0 && foes(w).length) { tks++; if (Math.min(...foes(w).map(s => dist(s, w.hero))) > 60) fks++; }
    }
    far += tks ? fks / tks : 0;
    if (!w.hero.alive) dead++;
    else if (!foes(w).length) { if (b.stats().bankedShips > 0) bnk++; else clr++; }
    else unf++;
  }
  let ea = 0, e2 = 0, e3 = 0, eb = 0, ef = 0;
  for (const seed of SEEDS) {
    const w = mkW(seed); const more = reinforce(w, 'shoal'); const b = shoal(arm); const p = getR5Player('kite49', b);
    let mw = 0, tks = 0, fks = 0;
    while (w.t < 120 && w.hero.alive) {
      more(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
      for (const s of foes(w)) mw = Math.max(mw, s.welds?.length ?? 0);
      if (w.tick % 10 === 0 && foes(w).length) { tks++; if (Math.min(...foes(w).map(s => dist(s, w.hero))) > 60) fks++; }
    }
    if (w.hero.alive) ea++; if (mw >= 2) e2++; if (mw >= 3) e3++; eb += b.stats().bankedHulls; ef += tks ? fks / tks : 0;
  }
  console.log(`4. ${arm.padEnd(13)} | 1v4 kite49: clr=${clr}/12 dead=${dead}/12 bnk=${bnk}/12 unf=${unf}/12 >60u=${(100 * far / 12).toFixed(0)}% | end120: a=${ea}/12 2w=${e2}/12 3w=${e3}/12 bnkH=${(eb / 12).toFixed(1)} >60u=${(100 * ef / 12).toFixed(0)}%`);
}
