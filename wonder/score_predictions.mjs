// Wonder round 4: score the six pre-registered predictions. Read-only wrt petri/lead; writes only wonder/prediction_score.json
import fs from 'node:fs';
import { createWorld, step, foes, over, DT, wrap, headingOf, dist, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import auction from '../lead/brains/auction.mjs';

const N = +(process.argv[2] ?? 12);
const BOTNAMES = (process.argv[3] ?? 'circle,rush,kite,slash').split(',');
const ARGS = ['auction', 'nohooks'];
const sideOf = (h, s) => wrap(headingOf(s.x - h.x, s.y - h.y) - h.yaw - Math.PI);
const circ = a => Math.abs(wrap(a));
const mean = a => a.length ? a.reduce((x, y) => x + y, 0) / a.length : null;
const median = a => { if (!a.length) return null; const s = [...a].sort((x, y) => x - y); return s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2; };
const pearson = pairs => { const p = pairs.filter(([x, y]) => Number.isFinite(x) && Number.isFinite(y)); if (p.length < 3) return null; const mx = mean(p.map(q => q[0])), my = mean(p.map(q => q[1])); let n = 0, dx = 0, dy = 0; for (const [x, y] of p) { n += (x - mx) * (y - my); dx += (x - mx) ** 2; dy += (y - my) ** 2; } return dx && dy ? n / Math.sqrt(dx * dy) : null; };

function newStats() {
  return {
    fights: 0, throws: 0, hooksEv: 0, firstSideAbs: [], orderSide: {}, multiSec: 0, multiSepOk: 0,
    hitsRoped: 0, hitsSold: 0, ropedSec: 0, heroGunDmg: 0, dmgRatePerFight: [], won: 0,
    epochsHeld: 0, epochsHeldDied: 0, epochsFree: 0, epochsFreeDied: 0, hookWindow: 0, hookWindowDied: 0, hookWindowN: 0,
    firstKillRecent: 0, firstKillN: 0, lowDistHeld: [], lowDistFree: [],
    drift: { 0: { d: 0, s: 0 }, 1: { d: 0, s: 0 }, 2: { d: 0, s: 0 } }, heldShipSec: 0, heldHomeSec: 0,
    durations: [], durPairsHull: [], durPairsDmg: [], hullBin: { hi: { enemySec: 0, ropeSec: 0, hooks: 0 }, mid: { enemySec: 0, ropeSec: 0, hooks: 0 }, lo: { enemySec: 0, ropeSec: 0, hooks: 0 } },
    rockDmgHeld: 0, rockSecHeld: 0, rockDmgFree: 0, rockSecFree: 0,
    pre9Snaps: 0, pre9RubStretch: 0, pre9CousinFire: 0,
  };
}

const ALL = new Map();
for (const arg of ARGS) for (const b of BOTNAMES) ALL.set(arg + '|' + b, newStats());
const paired = new Map(); // seed|bot -> {auction,nohooks} damage rates

for (const arg of ARGS) for (const bname of BOTNAMES) {
  const S = ALL.get(arg + '|' + bname);
  for (let seed = 1; seed <= N; seed++) {
    const w = createWorld({ seed, team: { faction: 'shoal', minions: 3, rivals: 1 }, hullsStopShots: true });
    const brain = auction(arg), bot = BOTS[bname]();
    const foes0 = foes(w), cx = foes0.reduce((a, s) => a + s.x, 0), cy = foes0.reduce((a, s) => a + s.y, 0), HL = Math.hypot(cx, cy) || 1, home = { x: cx / HL, y: cy / HL };
    S.fights++;
    let ev = 0, order = 0, firstKillDone = false;
    const active = new Map(), finished = [], hookStartsByShip = new Map(), epochs = [], deathT = new Map();
    let lastHookT = -99, gunDmgFight = 0;
    while (w.t < 90 && !over(w)) {
      bot.act(w, w.hero); brain.act(w, foes(w));
      const h = w.hero, ropes = w.tethers.filter(r => r.b === h), holders = new Set(ropes.map(r => r.a));
      // finalize vanished ropes
      for (const [robj, rec] of [...active]) if (!ropes.includes(robj)) { rec.end = w.t; finished.push(rec); active.delete(robj); }
      for (const r of ropes) {
        if (!active.has(r)) {
          order++;
          const rec = { holder: r.a.id, start: w.t, side: sideOf(h, r.a), order, heroHullFrac: h.hull / h.d.hull, dmgDuring: 0, lastRub: -99, lastStretch: -99, lastCousinFire: -99 };
          active.set(r, rec); lastHookT = w.t;
          if (!hookStartsByShip.has(r.a.id)) hookStartsByShip.set(r.a.id, []);
          hookStartsByShip.get(r.a.id).push(w.t);
          if (order === 1) S.firstSideAbs.push(Math.abs(rec.side));
          (S.orderSide[order] ??= []).push(Math.abs(rec.side));
          const hb = h.hull / h.d.hull > 0.5 ? 'hi' : h.hull / h.d.hull >= 0.25 ? 'mid' : 'lo'; S.hullBin[hb].hooks++;
        }
        const rec = active.get(r);
        if (!clearLine(w, r.a, r.b)) rec.lastRub = w.t;
        if (dist(r.a, r.b) - r.len > 5) rec.lastStretch = w.t;
        for (const o of foes(w)) if (o !== r.a && o.cmd.fire) rec.lastCousinFire = w.t;
      }
      const claimSides = [...active.values()];
      if (ropes.length > 1) { S.multiSec += DT; let mn = 99; const ss = claimSides.map(c => c.side); for (let i = 0; i < ss.length; i++) for (let j = i + 1; j < ss.length; j++) mn = Math.min(mn, circ(ss[i] - ss[j])); if (mn > 0.8) S.multiSepOk += DT; }
      if (ropes.length) S.ropedSec += DT;
      const cat = ropes.length >= 2 ? 2 : ropes.length; S.drift[cat].d += (h.vx * home.x + h.vy * home.y) * DT; S.drift[cat].s += DT;
      for (const r of ropes) { S.heldShipSec += DT; if ((r.a.x - h.x) * home.x + (r.a.y - h.y) * home.y > 0) S.heldHomeSec += DT; }
      const hb2 = h.hull / h.d.hull > 0.5 ? 'hi' : h.hull / h.d.hull >= 0.25 ? 'mid' : 'lo';
      const aliveFoes = foes(w); S.hullBin[hb2].enemySec += aliveFoes.length * DT; S.hullBin[hb2].ropeSec += ropes.length * DT;
      if (ropes.length) S.rockSecHeld += DT; else S.rockSecFree += DT;
      if (w.tick % 150 === 0) for (const s of aliveFoes) epochs.push({ id: s.id, t: w.t, held: holders.has(s) });
      if (w.tick % 25 === 0) for (const s of aliveFoes) if (s.hull < s.d.hull * 0.4) (holders.has(s) ? S.lowDistHeld : S.lowDistFree).push(dist(s, h));
      const snapHeld = ropes.length > 0;
      step(w);
      for (; ev < w.events.length; ev++) {
        const e = w.events[ev];
        if (e.e === 'throw') S.throws++;
        if (e.e === 'hook') S.hooksEv++;
        if (e.e === 'kill' && e.id !== 0) {
          deathT.set(e.id, e.t);
          if (!firstKillDone) { firstKillDone = true; S.firstKillN++; const hs = hookStartsByShip.get(e.id) ?? []; if (hs.some(t => e.t - t <= 9)) S.firstKillRecent++; }
        }
        if (e.e === 'hit' && e.id === 0) {
          if (e.by < 0) { if (snapHeld) S.rockDmgHeld += e.dmg; else S.rockDmgFree += e.dmg; }
          else { gunDmgFight += e.dmg; S.heroGunDmg += e.dmg; for (const rec of claimSides) rec.dmgDuring += e.dmg;
            if (snapHeld && w.t - lastHookT > 0.5) { S.hitsRoped++; const sh = w.ships[e.by]; if (sh) { const ss = sideOf(h, sh); if (claimSides.some(c => c.holder !== e.by && circ(ss - c.side) < 0.8)) S.hitsSold++; } } }
        }
      }
    }
    const endT = w.t;
    for (const rec of active.values()) { rec.end = endT; rec.censored = true; finished.push(rec); }
    for (const rec of finished) { if (rec.censored) continue; const dur = rec.end - rec.start; S.durations.push(dur); S.durPairsHull.push([rec.heroHullFrac, dur]); S.durPairsDmg.push([rec.dmgDuring, dur]); if (dur < 8.9) { S.pre9Snaps++; if (rec.end - rec.lastRub <= 0.5 || rec.end - rec.lastStretch <= 0.5) S.pre9RubStretch++; if (rec.end - rec.lastCousinFire <= 0.3) S.pre9CousinFire++; } }
    for (const [id, starts] of hookStartsByShip) for (const t of starts) { if (endT - t < 9 && !deathT.has(id)) continue; S.hookWindowN++; if (deathT.has(id) && deathT.get(id) - t <= 9) S.hookWindowDied++; }
    for (const ep of epochs) { const died = deathT.has(ep.id) && deathT.get(ep.id) > ep.t && deathT.get(ep.id) - ep.t <= 9; if (!deathT.has(ep.id) && endT - ep.t < 9 && w.ships[ep.id]?.alive) continue; if (ep.held) { S.epochsHeld++; if (died) S.epochsHeldDied++; } else { S.epochsFree++; if (died) S.epochsFreeDied++; } }
    const rate = gunDmgFight / Math.max(endT, 0.01) * 60; S.dmgRatePerFight.push(rate);
    if (w.hero.alive && over(w)) S.won++;
    const pk = seed + '|' + bname; if (!paired.has(pk)) paired.set(pk, {}); paired.get(pk)[arg] = rate;
  }
}

function summarize(S) {
  const durHist = {}; for (const d of S.durations) { const b = Math.round(d * 2) / 2; durHist[b] = (durHist[b] ?? 0) + 1; }
  const modeBin = Object.entries(durHist).sort((a, b) => b[1] - a[1])[0] ?? null;
  const bin = k => { const b = S.hullBin[k]; return { hooksPerEnemyMin: b.enemySec ? b.hooks / b.enemySec * 60 : null, ropesPerEnemy: b.enemySec ? b.ropeSec / b.enemySec : null, enemySec: +b.enemySec.toFixed(1) }; };
  return {
    fights: S.fights, won: S.won, throws: S.throws, hooks: S.hooksEv, hookSuccess: S.throws ? +(S.hooksEv / S.throws).toFixed(3) : null,
    firstTailFrac: S.firstSideAbs.length ? +(S.firstSideAbs.filter(x => x < 0.6).length / S.firstSideAbs.length).toFixed(3) : null,
    meanAbsSideByOrder: Object.fromEntries(Object.entries(S.orderSide).slice(0, 6).map(([k, v]) => [k, +mean(v).toFixed(3)])),
    multiSepOkFrac: S.multiSec ? +(S.multiSepOk / S.multiSec).toFixed(3) : null, multiSec: +S.multiSec.toFixed(1),
    hitsRopedN: S.hitsRoped, soldHitFrac: S.hitsRoped ? +(S.hitsSold / S.hitsRoped).toFixed(3) : null,
    medGunDmgPerMin: S.dmgRatePerFight.length ? +median(S.dmgRatePerFight).toFixed(1) : null,
    hookWindowDeathRate: S.hookWindowN ? +(S.hookWindowDied / S.hookWindowN).toFixed(3) : null, hookWindowN: S.hookWindowN,
    epochDeathHeld: S.epochsHeld ? +(S.epochsHeldDied / S.epochsHeld).toFixed(3) : null, epochDeathFree: S.epochsFree ? +(S.epochsFreeDied / S.epochsFree).toFixed(3) : null, epochsHeld: S.epochsHeld, epochsFree: S.epochsFree,
    firstKillRecentFrac: S.firstKillN ? +(S.firstKillRecent / S.firstKillN).toFixed(3) : null,
    medLowDistHeld: S.lowDistHeld.length ? +median(S.lowDistHeld).toFixed(1) : null, medLowDistFree: S.lowDistFree.length ? +median(S.lowDistFree).toFixed(1) : null,
    driftPerSec: Object.fromEntries([0, 1, 2].map(k => [k, S.drift[k].s ? +(S.drift[k].d / S.drift[k].s).toFixed(3) : null])),
    heldHomeFrac: S.heldShipSec ? +(S.heldHomeSec / S.heldShipSec).toFixed(3) : null,
    durN: S.durations.length, durMedian: S.durations.length ? +median(S.durations).toFixed(2) : null, durModeBin: modeBin ? { bin: +modeBin[0], n: modeBin[1] } : null,
    fracDur85_95: S.durations.length ? +(S.durations.filter(d => d >= 8.5 && d <= 9.5).length / S.durations.length).toFixed(3) : null,
    corrDurHull: (() => { const v = pearson(S.durPairsHull); return v == null ? null : +v.toFixed(3); })(), corrDurDmg: (() => { const v = pearson(S.durPairsDmg); return v == null ? null : +v.toFixed(3); })(),
    hullBins: { hi: bin('hi'), mid: bin('mid'), lo: bin('lo') },
    rockRateHeld: S.rockSecHeld ? +(S.rockDmgHeld / S.rockSecHeld * 60).toFixed(2) : null, rockRateFree: S.rockSecFree ? +(S.rockDmgFree / S.rockSecFree * 60).toFixed(2) : null,
    pre9Snaps: S.pre9Snaps, pre9RubStretchFrac: S.pre9Snaps ? +(S.pre9RubStretch / S.pre9Snaps).toFixed(3) : null, pre9CousinFireFrac: S.pre9Snaps ? +(S.pre9CousinFire / S.pre9Snaps).toFixed(3) : null,
  };
}
const out = { meta: { seedsPerCell: N, bots: BOTNAMES, args: ARGS, hullsStopShots: true, team: 'shoal 1 rival + 3 minions', note: 'rush used as straight-ish proxy for P6; rope sides/start times observed from world state per tick; claim sides approximated by holder side at rope appearance' }, cells: {}, pairedMedGunDmgPerMinRatio: {} };
for (const [k, S] of ALL) out.cells[k] = summarize(S);
for (const b of BOTNAMES) { const rs = []; for (const [pk, v] of paired) if (pk.endsWith('|' + b) && v.auction != null && v.nohooks) rs.push(v.auction / v.nohooks); out.pairedMedGunDmgPerMinRatio[b] = rs.length ? +median(rs).toFixed(3) : null; }
fs.writeFileSync(new URL('./prediction_score.json', import.meta.url), JSON.stringify(out, null, 1));
console.log(JSON.stringify(out, null, 1));
