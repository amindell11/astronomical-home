// Generates verified Markdown tables and 95% Newcombe-Wilson intervals directly from held-out Round 5 JSONs
import { readFileSync, existsSync } from 'node:fs';

function wilson(k, n, z = 1.96) {
  if (!n) return [0, 0];
  const p = k / n;
  const d = 1 + (z * z) / n;
  const c = (p + (z * z) / (2 * n)) / d;
  const h = (z * Math.sqrt((p * (1 - p) + (z * z) / (4 * n)) / n)) / d;
  return [Math.max(0, c - h), Math.min(1, c + h)];
}

function diffCI(k1, n1, k2, n2) {
  const p1 = k1 / n1, p2 = k2 / n2;
  const [l1, u1] = wilson(k1, n1);
  const [l2, u2] = wilson(k2, n2);
  const d = p1 - p2;
  const lo = d - Math.sqrt((p1 - l1) ** 2 + (u2 - p2) ** 2);
  const hi = d + Math.sqrt((u1 - p1) ** 2 + (p2 - l2) ** 2);
  return `${d >= 0 ? '+' : ''}${(100 * d).toFixed(1)} [${(100 * lo).toFixed(1)}, ${(100 * hi).toFixed(1)}]`;
}

const kOf = (pct, n) => Math.round((pct / 100) * n);

if (existsSync('neon/r5_block1_endless.json')) {
  const b1 = JSON.parse(readFileSync('neon/r5_block1_endless.json', 'utf8'));
  console.log('\n### TABLE 1: ENDLESS (47001..47024, n=' + b1.n + ')');
  console.log('| Arm | Player | Alive 90/180 s | `>=2w` 90/180 s | **`>=3w` Boss 90/180 s** | Kills/m | Welds/m | Banked/m | Dmg/m | **>60 u** | Med `t3` (`win` from 1w) |');
  console.log('|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|');
  for (const [arm, map] of Object.entries(b1.results)) {
    let first = true;
    for (const [pl, r] of Object.entries(map)) {
      const aCol = r.alive180Pct == null ? `${r.alive90Pct}% / -` : `${r.alive90Pct} / ${r.alive180Pct}%`;
      const b2Col = r.boss2_180Pct == null ? `${r.boss2_90Pct}% / -` : `${r.boss2_90Pct} / ${r.boss2_180Pct}%`;
      const b3Col = r.boss3_180Pct == null ? `${r.boss3_90Pct}% / -` : `**${r.boss3_90Pct} / ${r.boss3_180Pct}%**`;
      const t3Col = r.medBoss3T != null ? `${r.medBoss3T} s (${r.medWinFromW1 ?? '-'} s)` : '-';
      console.log(`| ${first ? `**\`${arm}\`**` : ''} | \`${pl}\` | ${aCol} | ${b2Col} | ${b3Col} | ${r.killsPerMin} | ${r.weldsPerMin} | ${r.bankedPerMin} | ${r.dmgPerMin} | ${r.pctFar60}% | ${t3Col} |`);
      first = false;
    }
  }
  console.log('\n### NON-WIPE ENDLESS 90s EXTRA METRICS:');
  for (const arm of ['shoal', 'r4_weld', 'today']) {
    for (const pl of ['quiet_pass', 'drop_loot_and_run', 'feed_and_run']) {
      const r = b1.results[arm]?.[pl];
      if (r) console.log(`  ${arm.padEnd(8)} ${pl.padEnd(18)} alive90=${r.alive90Pct}% zeroDmg90=${r.zeroDmg90Pct}% esc65=${r.esc65_90Pct}% dmg/m=${r.dmgPerMin} >60u=${r.pctFar60}%`);
    }
  }
}

if (existsSync('neon/r5_block2_nonwipe.json')) {
  const b2 = JSON.parse(readFileSync('neon/r5_block2_nonwipe.json', 'utf8'));
  console.log('\n### TABLE 2: NON-WIPE & BREAK TESTS (48001..48032, n=' + b2.n + ')');
  console.log('| Policy | Shoal hit% / alive% / esc% / dmg / offP | R4 weld hit% / alive% / esc% / dmg | Today hit% / alive% / esc% / dmg | Shoal warn win |');
  console.log('|---|---:|---:|---:|---:|');
  const pols = Object.keys(b2.results.shoal);
  for (const pol of pols) {
    const s = b2.results.shoal[pol], r4 = b2.results.r4_weld[pol], td = b2.results.today[pol];
    console.log(`| \`${pol}\` | ${s.hitPct}% / **${s.alivePct}%** / ${s.esc65Pct}% / **${s.meanDmg}** / ${s.meanPackOffPile} u | ${r4.hitPct}% / ${r4.alivePct}% / ${r4.esc65Pct}% / ${r4.meanDmg} | ${td.hitPct}% / ${td.alivePct}% / ${td.esc65Pct}% / ${td.meanDmg} | ${s.medWarnWin != null ? s.medWarnWin + ' s' : '-'} |`);
  }
}

if (existsSync('neon/r5_block3_wholelife.json')) {
  const b3 = JSON.parse(readFileSync('neon/r5_block3_wholelife.json', 'utf8'));
  console.log('\n### TABLE 3A: PRE-NOTICE SORTING (49001..49048, n=48)');
  console.log(JSON.stringify(b3.preNotice, null, 2));
  console.log('\n### TABLE 3B: 1v4 COMBAT (49001..49032, n=32)');
  console.log('| Arm | Player | Cleared | Died | Bank Exit | Unfinished | **>60 u** | Welds | Banked | Dmg | Mean t |');
  console.log('|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|');
  for (const [arm, map] of Object.entries(b3.combat)) {
    let first = true;
    for (const [pl, r] of Object.entries(map)) {
      console.log(`| ${first ? `**\`${arm}\`**` : ''} | \`${pl}\` | **${r.clearedPct}%** | ${r.diedPct}% | ${r.bankExitPct}% | ${r.unfinPct}% | ${r.pctFar60}% | ${r.meanWelds} | ${r.meanBanked} | ${r.meanDmg} | ${r.meanT} s |`);
      first = false;
    }
  }
  console.log('\n### TABLE 3C: POST-DEATH 10s / 15s (49001..49048)');
  const pd = b3.postDeath;
  const wR10 = wilson(kOf(pd.roped10Pct, pd.nEligible), pd.nEligible).map(x => (100 * x).toFixed(1));
  const wB10 = wilson(kOf(pd.bolted10Pct, pd.nEligible), pd.nEligible).map(x => (100 * x).toFixed(1));
  const wK15 = wilson(kOf(pd.banked15Pct, pd.nEligible), pd.nEligible).map(x => (100 * x).toFixed(1));
  console.log(JSON.stringify({ ...pd, ciRoped10: wR10, ciBolted10: wB10, ciBanked15: wK15 }, null, 2));
}

if (existsSync('neon/r5_block2_nonwipe.json') && existsSync('neon/r5_block3_wholelife.json')) {
  const b1 = existsSync('neon/r5_block1_endless.json') ? JSON.parse(readFileSync('neon/r5_block1_endless.json', 'utf8')) : null;
  const b2 = JSON.parse(readFileSync('neon/r5_block2_nonwipe.json', 'utf8'));
  const b3 = JSON.parse(readFileSync('neon/r5_block3_wholelife.json', 'utf8'));
  const n1 = b1?.n ?? 24, n2 = b2.n, n3 = 32;
  console.log('\n### KEY 95% NEWCOMBE-WILSON INTERVALS');
  const checks = [
    ...(b1 ? [
      ['B1 boss3 180s kite49: shoal vs r4_weld', kOf(b1.results.shoal.kite49.boss3_180Pct, n1), n1, kOf(b1.results.r4_weld.kite49.boss3_180Pct, n1), n1],
      ['B1 boss3 180s kite49: shoal vs shoal_nodock', kOf(b1.results.shoal.kite49.boss3_180Pct, n1), n1, kOf(b1.results.shoal_nodock.kite49.boss3_180Pct, n1), n1],
      ['B1 boss3 180s kite38: shoal vs r4_weld', kOf(b1.results.shoal.kite38.boss3_180Pct, n1), n1, kOf(b1.results.r4_weld.kite38.boss3_180Pct, n1), n1],
      ['B1 boss3 180s kite38: shoal vs shoal_nodock', kOf(b1.results.shoal.kite38.boss3_180Pct, n1), n1, kOf(b1.results.shoal_nodock.kite38.boss3_180Pct, n1), n1],
      ['B1 boss3 180s orbit14lag: shoal vs r4_weld', kOf(b1.results.shoal.orbit14lag.boss3_180Pct, n1), n1, kOf(b1.results.r4_weld.orbit14lag.boss3_180Pct, n1), n1],
      ['B1 boss3 180s kite49: shoal vs R4 weld_home(1/32)', kOf(b1.results.shoal.kite49.boss3_180Pct, n1), n1, 1, 32],
      ['B1 boss3 180s kite38: shoal vs R4 weld_home(3/32)', kOf(b1.results.shoal.kite38.boss3_180Pct, n1), n1, 3, 32],
      ['B1 quiet_pass 0-dmg 90s: shoal vs today', kOf(b1.results.shoal.quiet_pass.zeroDmg90Pct, n1), n1, kOf(b1.results.today.quiet_pass.zeroDmg90Pct, n1), n1],
      ['B1 drop_loot_and_run alive90: shoal vs today', kOf(b1.results.shoal.drop_loot_and_run.alive90Pct, n1), n1, kOf(b1.results.today.drop_loot_and_run.alive90Pct, n1), n1],
    ] : []),
    ['B2 quiet_pass hit%: shoal vs today', kOf(b2.results.shoal.quiet_pass.hitPct, n2), n2, kOf(b2.results.today.quiet_pass.hitPct, n2), n2],
    ['B2 leave_on_warn hit%: shoal vs today', kOf(b2.results.shoal.leave_on_warn.hitPct, n2), n2, kOf(b2.results.today.leave_on_warn.hitPct, n2), n2],
    ['B2 trade_help alive%: shoal vs quiet_intrude', kOf(b2.results.shoal.trade_help.alivePct, n2), n2, kOf(b2.results.shoal.quiet_intrude.alivePct, n2), n2],
    ['B2 shove_help alive%: shoal vs quiet_intrude', kOf(b2.results.shoal.shove_help.alivePct, n2), n2, kOf(b2.results.shoal.quiet_intrude.alivePct, n2), n2],
    ['B2 drop_loot_and_run esc%: shoal vs steal_wreck', kOf(b2.results.shoal.drop_loot_and_run.esc65Pct, n2), n2, kOf(b2.results.shoal.steal_wreck.esc65Pct, n2), n2],
    ['B2 drop_loot_and_run esc%: shoal vs today', kOf(b2.results.shoal.drop_loot_and_run.esc65Pct, n2), n2, kOf(b2.results.today.drop_loot_and_run.esc65Pct, n2), n2],
    ['B2 feed_and_run esc%: shoal vs just_run', kOf(b2.results.shoal.feed_and_run.esc65Pct, n2), n2, kOf(b2.results.shoal.just_run.esc65Pct, n2), n2],
    ['B3 1v4 kite49 cleared%: shoal vs today', kOf(b3.combat.shoal.kite49.clearedPct, n3), n3, kOf(b3.combat.today.kite49.clearedPct, n3), n3],
    ['B3 1v4 kite49 bankExit%: shoal vs shoal_nodock', kOf(b3.combat.shoal.kite49.bankExitPct, n3), n3, kOf(b3.combat.shoal_nodock.kite49.bankExitPct, n3), n3],
    ['B3 1v4 kite49 died%: shoal_trophy vs shoal', kOf(b3.combat.shoal_trophy.kite49.diedPct, n3), n3, kOf(b3.combat.shoal.kite49.diedPct, n3), n3],
    ['B3 1v4 shoal: flank_behind vs kite49 cleared%', kOf(b3.combat.shoal.flank_behind.clearedPct, n3), n3, kOf(b3.combat.shoal.kite49.clearedPct, n3), n3],
    ['B3 1v4 shoal: deny_tow vs kite49 cleared%', kOf(b3.combat.shoal.deny_tow.clearedPct, n3), n3, kOf(b3.combat.shoal.kite49.clearedPct, n3), n3],
  ];
  for (const [lbl, k1, m1, k2, m2] of checks) {
    console.log(`  ${lbl.padEnd(50)}: ${diffCI(k1, m1, k2, m2)}`);
  }
}

if (existsSync('neon/r5_trophy_peace.json')) {
  const tp = JSON.parse(readFileSync('neon/r5_trophy_peace.json', 'utf8'));
  const n = tp.n;
  console.log('\n### BONUS: TROPHY PEACEFUL SURRENDER (49601..49632, n=' + n + ')');
  for (const [k, v] of Object.entries(tp.results)) {
    console.log(`  ${k.padEnd(16)} hit=${v.hitPct}% alive=${v.alivePct}% dmg=${v.meanDmg} bolted=${v.boltedTrophyPct}% banked=${v.bankedTrophyPct}%`);
  }
  console.log('  quiet_pass vs quiet_intrude alive%:', diffCI(kOf(tp.results.quiet_pass.alivePct, n), n, kOf(tp.results.quiet_intrude.alivePct, n), n));
}

if (existsSync('neon/r5_trawl_check.json')) {
  const tr = JSON.parse(readFileSync('neon/r5_trawl_check.json', 'utf8'));
  const n = tr.n;
  console.log('\n### BONUS: REAL HARPOONS.CS TRAWL CHECK (49701..49732, n=' + n + ')');
  for (const [arm, m] of Object.entries(tr.results)) {
    for (const [pol, v] of Object.entries(m)) {
      console.log(`  ${arm.padEnd(6)} ${pol.padEnd(22)} hit=${v.hitPct}% alive=${v.alivePct}% esc=${v.esc65Pct}% dmg=${v.meanDmg} offP=${v.meanPackOffPile} sorted=${v.meanSorted}`);
    }
  }
  const s = tr.results.shoal;
  if (s.trawl_throw_drop_run && s.trawl_hold_steal) {
    console.log('  trawl_throw_drop_run vs trawl_hold_steal esc%:', diffCI(kOf(s.trawl_throw_drop_run.esc65Pct, n), n, kOf(s.trawl_hold_steal.esc65Pct, n), n));
  }
}
