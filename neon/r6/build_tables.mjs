// Aggregates all Round 6 held-out JSON blocks and prints exact tables + Newcombe-Wilson 95% CIs.
import fs from 'node:fs';
import { newcombe, pct } from './stats.mjs';

const load = (name) => {
  const p = new URL('./' + name, import.meta.url);
  return fs.existsSync(p) ? JSON.parse(fs.readFileSync(p, 'utf8')) : null;
};

console.log('=== BLOCK A: Deletion / Simplification Table ===');
const aParts = ['blockA_p1.json', 'blockA_p2.json', 'blockA_p3.json', 'blockA_all.json', 'blockA_ablation.json']
  .map(load).filter(Boolean);
const aRows = aParts.flatMap(x => x.results ?? []);
for (const r of aRows) {
  console.log(`${r.label.padEnd(26)} | L=${String(r.lines).padStart(3)} | k49 clr=${r.kite49.clrPct}% bank=${r.kite49.bankPct}% unf=${r.kite49.unfPct}% | flk=${r.flank.clrPct}% | qp hit=${r.quiet.hitPct}% | shv=${r.shove.alivePct}% | stl dmg=${r.steal.dmg} alive=${r.steal.alivePct}% | trwEsc=${r.trawlDrop.escPct}% dmg=${r.trawlDrop.dmg}`);
}

console.log('\n=== BLOCK B: Noses & Trigger Pass Mark (622001..622048, n=48) ===');
const bMerged = Object.assign({}, ...['blockB_shoal_r6,sheet.json', 'blockB_shoal_r5,wonder_r13,today.json', 'blockB_shoal_r6.json', 'blockB_shoal_r5.json', 'blockB_wonder_r13.json', 'blockB_today.json', 'blockB_all.json'].map(load).filter(Boolean));
for (const k of ['shoal_r6', 'shoal_r5', 'wonder_r13', 'today']) {
  if (!bMerged[k]) continue;
  const x = bMerged[k];
  console.log(`${k.padEnd(11)} | clock=${x.clock.hit}/${x.clock.n} (foe=${x.clock.foeHit}, shot=${x.clock.shot}, ${x.clock.hitPct}%) | pass=${x.passby.hit}/${x.passby.n} (shot=${x.passby.shot}) | park=${x.park.hit}/${x.park.n} | slow=${x.slow.hit}/${x.slow.n} medT=${x.slow.medShotT}s | nose30=${x.slow.medNose30Deg} deg (decoy ${x.slow.medDecoy30Deg} deg)`);
}
if (bMerged.shoal_r6 && bMerged.wonder_r13) {
  console.log('  clock r6 vs wonder CI:', newcombe(bMerged.shoal_r6.clock.hit, 48, bMerged.wonder_r13.clock.hit, 48));
}
if (bMerged.shoal_r6 && bMerged.today) {
  console.log('  clock r6 vs today  CI:', newcombe(bMerged.shoal_r6.clock.hit, 48, bMerged.today.clock.hit, 48));
}

console.log('\n=== BLOCK C: 1v4 Stalemate & No-Harpoon + Endless 180s ===');
const c1 = {}, c2 = {};
for (const f of ['blockC_c1_shoal_r6.json', 'blockC_c1_shoal_r5_nohelp,c1_today.json', 'blockC_c1_shoal_r5_nohelp.json', 'blockC_c1_today.json', 'blockC_c2_endless.json', 'blockC_all.json']) {
  const d = load(f);
  if (!d) continue;
  Object.assign(c1, d.c1_1v4 ?? {});
  Object.assign(c2, d.c2_endless ?? {});
}
for (const arm of Object.keys(c1)) {
  console.log(`-- C1 ${arm} --`);
  for (const [pil, r] of Object.entries(c1[arm])) {
    console.log(`  ${pil.padEnd(14)} clr=${r.clrPct}% bank=${r.bankPct}% unf=${r.unfPct}% died=${r.diedPct}% dmg=${r.dmg} >60u=${r.farPct}% t=${r.sec}s${r.hitsPerMin != null ? ` h/m=${r.hitsPerMin} k/m=${r.killsPerMin}` : ''}`);
  }
}
if (c1.shoal_r6?.kite49 && c1.shoal_r5_nohelp?.kite49) {
  console.log('  kite49 unf r6 vs r5 CI:', newcombe(c1.shoal_r6.kite49.unf, 48, c1.shoal_r5_nohelp.kite49.unf, 48));
  console.log('  kite49 bank r6 vs r5 CI:', newcombe(c1.shoal_r6.kite49.bank, 48, c1.shoal_r5_nohelp.kite49.bank, 48));
}
if (c1.shoal_r6?.kite49 && c1.today?.kite49) {
  console.log('  kite49 clr r6 vs today CI:', newcombe(c1.shoal_r6.kite49.clr, 48, c1.today.kite49.clr, 48));
}
if (c1.shoal_r6?.shove_help && c1.shoal_r6?.quiet_intrude) {
  console.log('  shove_help vs quiet_intrude alive CI:', newcombe(48 - c1.shoal_r6.shove_help.died, 48, 48 - c1.shoal_r6.quiet_intrude.died, 48));
}
if (c1.shoal_r6?.flank_behind && c1.shoal_r6?.flank_best10) {
  console.log('  flank_best10 vs flank_behind clr CI:', newcombe(c1.shoal_r6.flank_best10.clr, 48, c1.shoal_r6.flank_behind.clr, 48));
}
for (const arm of Object.keys(c2)) {
  console.log(`-- C2 endless ${arm} --`);
  for (const [pil, r] of Object.entries(c2[arm])) {
    console.log(`  ${pil.padEnd(12)} boss90=${r.boss90}% boss180=${r.boss180}% alive180=${r.alive180}% bank/m=${r.bpm} >60u=${r.farPct}%`);
  }
}

console.log('\n=== BLOCK D: Real Harpoons.cs Trawl Q1 & Q3 (624001..624032, n=32) ===');
const dq1 = load('blockD_q1.json') ?? load('blockD_all.json');
const dq3 = load('blockD_q3.json') ?? load('blockD_all.json');
if (dq1?.q1) for (const [k, r] of Object.entries(dq1.q1)) console.log(`  Q1 ${k.padEnd(16)} esc=${r.escPct}% alive=${r.alivePct}% dmg=${r.dmg} meanTurned=${r.meanTurned} hist=${JSON.stringify(r.turnHist)}`);
if (dq3?.q3) for (const [k, r] of Object.entries(dq3.q3)) console.log(`  Q3 ${k.padEnd(24)} won=${r.wonPct}% bossDead=${r.bossDeadPct}% alive=${r.alivePct}% dmg=${r.dmg} t=${r.t}s blk=${r.shieldBlk}/${r.wreckBlk} rips=${r.rips} h/m=${r.hitsPerMin} k/m=${r.killsPerMin}`);

console.log('\n=== BLOCK E: Astra sector.mjs One-Hull Two-Crew ===');
const eMain = load('blockE_sector.json'), eSupp = load('blockE_supp.json');
if (eMain?.empty) for (const [k, r] of Object.entries(eMain.empty)) console.log(`  E1 ${k.padEnd(20)} firstP=${r.firstPile}/${r.n} firstS=${r.firstShade}/${r.n} endP=${r.endPile} endS=${r.endShade} lost=${r.endLost} pull=${r.meanPullS}s push=${r.meanPushS}s ovl=${r.meanOverlapS}s Bdead=${r.meanBDead} Sdead=${r.meanSDead}`);
if (eSupp) for (const k of ['both_quiet_freeCable', 'both_live_freeCable', 'ctrl_war_today']) if (eSupp[k]) {
  const r = eSupp[k];
  console.log(`  E1 ${k.padEnd(20)} firstP=${r.firstPile}/${r.n} firstS=${r.firstShade}/${r.n} endP=${r.endPile} endS=${r.endShade} lost=${r.endLost} pull=${r.meanPullS}s push=${r.meanPushS}s ovl=${r.meanOverlapS}s Bdead=${r.meanBDead} Sdead=${r.meanSDead}`);
}
if (eMain?.trawl) for (const [k, r] of Object.entries(eMain.trawl)) console.log(`  E2 ${k.padEnd(20)} firstP=${r.firstPile}/${r.n} firstS=${r.firstShade}/${r.n} swaps=${r.meanSwaps} endP=${r.endPile} endS=${r.endShade} lost=${r.endLost} hurt=${r.meanHurt}`);

console.log('\n=== BLOCK F: Lead 3-Stop & Sit Jobs (626001..626048, n=48) ===');
const fMerged = {};
for (const fn of ['blockF_all.json', 'blockF_shoal_r6.json', 'blockF_shoal_r5_nohelp,today.json', 'blockF_shoal_r5_nohelp.json', 'blockF_today.json']) {
  const d = load(fn);
  if (d?.rows) Object.assign(fMerged, d.rows);
}
for (const [arm, jobs] of Object.entries(fMerged)) {
  for (const [job, pils] of Object.entries(jobs)) {
    for (const [pil, r] of Object.entries(pils)) {
      console.log(`  ${arm.padEnd(16)} ${job.padEnd(6)} ${pil.padEnd(13)} ok=${r.okPct}% (${r.ok}/${r.n}) hull=${r.hullLeft} dmg=${r.dmg} thr=${r.thrown} h/m=${r.hitsPerMin ?? '-'} k/m=${r.killsPerMin ?? '-'}`);
    }
  }
}
if (fMerged.shoal_r6) {
  const r6 = fMerged.shoal_r6;
  if (r6['3stop']?.throw && r6['3stop']?.burn) console.log('  3stop throw vs burn CI       :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].burn.ok, 48));
  if (r6['3stop']?.throw && r6['3stop']?.throw_rock) console.log('  3stop throw vs throw_rock CI :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].throw_rock.ok, 48));
  if (r6['3stop']?.throw && r6['3stop']?.noseaway) console.log('  3stop throw vs noseaway CI   :', newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].noseaway.ok, 48));
  if (r6.sit?.throw && r6.sit?.burn) console.log('  sit   throw vs burn CI       :', newcombe(r6.sit.throw.ok, 48, r6.sit.burn.ok, 48));
  if (r6.sit?.throw && r6.sit?.throw_rock) console.log('  sit   throw vs throw_rock CI :', newcombe(r6.sit.throw.ok, 48, r6.sit.throw_rock.ok, 48));
}

console.log('\n=== BLOCK G: Real-Game Bumps (bump=game, heals=all, soft & rock) ===');
for (const [tag, fn] of [['G1 soft', 'blockG_g1_soft.json'], ['G1 rock', 'blockG_g1_rock.json']]) {
  const g = load(fn);
  if (!g?.results) continue;
  console.log(`-- ${tag} (627001..627048, n=48) --`);
  for (const [arm, jobs] of Object.entries(g.results)) {
    for (const [job, pils] of Object.entries(jobs)) {
      for (const [pil, r] of Object.entries(pils)) {
        console.log(`  ${arm.padEnd(16)} ${job.padEnd(6)} ${pil.padEnd(13)} ok=${r.okPct}% (${r.ok}/${r.n}) hull=${r.hullLeft} dmg=${r.dmg} [g:${r.dmgBy.gun} r:${r.dmgBy.rock} w:${r.dmgBy.wreck} h:${r.dmgBy.hull}] hDead=${JSON.stringify(r.heroDeathsBy)} fDead=${JSON.stringify(r.foeDeathsBy)} h/m=${r.hitsPerMin} k/m=${r.killsPerMin}`);
      }
    }
  }
  const r6 = g.results.shoal_r6;
  if (r6?.['3stop']) {
    console.log(`  ${tag} 3stop throw vs burn CI      :`, newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].burn.ok, 48));
    console.log(`  ${tag} 3stop throw vs throw_rock CI:`, newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].throw_rock.ok, 48));
    console.log(`  ${tag} 3stop throw vs noseaway CI  :`, newcombe(r6['3stop'].throw.ok, 48, r6['3stop'].noseaway.ok, 48));
    console.log(`  ${tag} sit   throw vs burn CI      :`, newcombe(r6.sit.throw.ok, 48, r6.sit.burn.ok, 48));
    console.log(`  ${tag} sit   throw vs throw_rock CI:`, newcombe(r6.sit.throw.ok, 48, r6.sit.throw_rock.ok, 48));
  }
}
const g2 = load('blockG_g2_1v4.json');
if (g2?.results) {
  for (const wm of ['soft', 'rock']) {
    const x = g2.results[wm];
    if (!x) continue;
    console.log(`-- G2 1v4 & Q1 (${wm}) --`);
    if (x.clock5s) console.log('  clock5s:', JSON.stringify(x.clock5s));
    for (const [pil, r] of Object.entries(x.v4 ?? {})) {
      console.log(`  1v4 ${pil.padEnd(14)} clr=${r.clrPct}% bank=${r.bankPct}% unf=${r.unfPct}% alive=${r.alivePct}% dmg=${r.dmg} [g:${r.dmgBy.gun} r:${r.dmgBy.rock} w:${r.dmgBy.wreck} h:${r.dmgBy.hull}] >60u=${r.farPct}% h/m=${r.hitsPerMin} k/m=${r.killsPerMin} fDead=${JSON.stringify(r.foeDeathsBy)}`);
    }
    for (const [mode, r] of Object.entries(x.q1 ?? {})) {
      console.log(`  Q1  ${mode.padEnd(14)} esc=${r.escPct}% alive=${r.alivePct}% dmg=${r.dmg} hDead=${JSON.stringify(r.heroDeathsBy)} fDead=${JSON.stringify(r.foeDeathsBy)}`);
    }
  }
}

const bh = load('blockH_blame.json');
if (bh?.h1) {
  console.log('\n=== BLOCK H: Per-Attacker Blame (628101..628132 shared sky; 628201..628224 solo) ===');
  for (const [k, r] of Object.entries(bh.h1)) {
    console.log(`  H1 ${k.padEnd(18)} wars=${r.wars}/${r.n} (${r.warsPct}%) alive=${r.alive}/${r.n} (${r.alivePct}%) warAlive=${r.warAlive} dead S/V/R=${r.deadByShoal}/${r.deadByVeil}/${r.deadByRock} dmg S=${r.shoalDmg} V=${r.veilDmg}`);
  }
  if (bh.h2) for (const [k, r] of Object.entries(bh.h2)) console.log('  H2', k, JSON.stringify(r));
}

const biParts = ['blockI_p1.json', 'blockI_p2.json', 'blockI_all.json', 'blockI_live.json'].map(load).filter(Boolean);
if (biParts.length) {
  const biRes = Object.assign({}, ...biParts.map(x => x.results ?? {}));
  const biV4 = Object.assign({}, ...biParts.map(x => x.v4 ?? {}));
  console.log('\n=== BLOCK I: Live-to-Bring-Home vs As-Is & Backward Nose (628501..628548, n=48, game+soft) ===');
  for (const arm of ['as_is', 'live', 'wrong']) {
    if (!biRes[arm]) continue;
    for (const [pil, r] of Object.entries(biRes[arm])) {
      console.log(`  ${arm.padEnd(7)} ${pil.padEnd(10)} ok=${r.okPct}% (${r.ok}/${r.n}) dead=${r.dead} to=${r.timeout} hull=${r.hull} off=${r.offDeg}deg >60u=${r.farPct}% h/m=${r.hm} k/m=${r.km} hDead=${JSON.stringify(r.heroDeathsBy)}`);
    }
  }
  if (biRes.live && biRes.as_is && biRes.wrong) {
    for (const pil of ['best10+', 'typical+', 'throw', 'burn', 'noseaway']) {
      if (!biRes.live[pil] || !biRes.as_is[pil] || !biRes.wrong[pil]) continue;
      console.log(`  CI ${pil.padEnd(9)} live vs as_is:`, newcombe(biRes.live[pil].ok, 48, biRes.as_is[pil].ok, 48), '| live vs wrong:', newcombe(biRes.live[pil].ok, 48, biRes.wrong[pil].ok, 48));
    }
    console.log('  CI live throw vs best10+:', newcombe(biRes.live.throw.ok, 48, biRes.live['best10+'].ok, 48));
    console.log('  CI live throw vs burn   :', newcombe(biRes.live.throw.ok, 48, biRes.live.burn.ok, 48));
  }
  if (Object.keys(biV4).length) {
    console.log('  -- Block I 1v4 & clock5s (628601..628648, n=48) --');
    for (const [k, v] of Object.entries(biV4)) console.log(`  ${k.padEnd(18)}`, JSON.stringify(v));
  }
}

const bj = load('blockJ_boss.json');
if (bj?.results) {
  console.log('\n=== BLOCK J: Flyable Boss Parity & Tougher Boss Rip (629001..629048, n=48, game+soft) ===');
  console.log('  J0 parity:', JSON.stringify(bj.parity));
  for (const [k, r] of Object.entries(bj.results)) {
    console.log(`  ${k.padEnd(20)} won=${r.wonPct}% (${r.won}/${r.n}) alive=${r.alivePct}% dmg=${r.dmg} t=${r.t}s hooks=${r.hooksFired} miss=${r.hookMissPct}% rips=${r.rips} rewelds=${r.rewelds} (${r.reweldAnyPct}%) chase=${r.chasedRippedPct}% shdFace=${r.shieldFacePct}% h/m=${r.hm} k/m=${r.km}`);
  }
  const R = bj.results;
  if (R.boss0_b10_rip_human && R.boss0_b10_guns) console.log('  CI boss0 b10 human_rip vs guns:', newcombe(R.boss0_b10_rip_human.won, 48, R.boss0_b10_guns.won, 48));
  if (R.boss0_b10_rip_human && R.boss0_b10_spin) console.log('  CI boss0 b10 human_rip vs spin:', newcombe(R.boss0_b10_rip_human.won, 48, R.boss0_b10_spin.won, 48));
  if (R.boss0_typ_rip_human && R.boss0_typ_guns) console.log('  CI boss0 typ human_rip vs guns:', newcombe(R.boss0_typ_rip_human.won, 48, R.boss0_typ_guns.won, 48));
  if (R.boss2_b10_rip_human && R.boss2_b10_guns) console.log('  CI boss2 b10 human_rip vs guns:', newcombe(R.boss2_b10_rip_human.won, 48, R.boss2_b10_guns.won, 48));
  if (R.boss2_typ_rip_human && R.boss2_typ_guns) console.log('  CI boss2 typ human_rip vs guns:', newcombe(R.boss2_typ_rip_human.won, 48, R.boss2_typ_guns.won, 48));
}

const bk = load('blockK_friends.json');
if (bk?.rows) {
  console.log('\n=== BLOCK K: Friendly Fire (friends=game vs off, 629501..629548, n=48, bump=game, heals=all, soft) ===');
  console.log('  K0 unit:', JSON.stringify(bk.unit));
  for (const [k, r] of Object.entries(bk.rows)) {
    console.log(`  ${k.padEnd(17)} hero=${r.okPct != null ? r.okPct + '% ok' : r.clrPct + '% clr/' + r.bankPct + '% bnk'} alive=${r.alivePct}% hDmg=${r.heroDmg} | shoalDmg=${r.shoalDmgTot} (hero=${r.shoalDmgHero} ff=${r.shoalDmgFF} rock=${r.shoalDmgRock}, ffShare=${r.ffSharePct}%) ffHits=${r.ffHits} blkH/F=${r.blkHero}/${r.blkFF} dead=${JSON.stringify(r.dead)} maxFFHarm=${r.maxFriendHarm}`);
  }
}
