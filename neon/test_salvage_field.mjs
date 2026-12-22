// Round 2 Benchmark for Zero-Menu Single-Quantity Flight Cost + Rim-Graft Cannibalization.
// Tests all 5 arms on fresh seeds (7001+) using the EXACT SAME metrics across every arm:
//   heroWin, heroAlive, enemiesDestroyed, enemiesEscaped, grafts, rimDeliveries, taken, seconds, emergentSwaps.
// Also includes a held-out adversarial 'deny_tow' bot that prioritizes breaking any active tow!
import { writeFileSync } from 'node:fs';
import { createWorld, step, over, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import { ALL_BOTS, getFullBot } from './common.mjs';
import salvageField from './brains/salvage_field.mjs';

// Adversarial bot: fights at mid-range, immediately charges & focuses any ship towing or closing on a dead cousin!
function makeDenyTowBot() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: 'deny_tow',
    act(w, h) {
      const alive = foes(w);
      if (!alive.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const towShip = w.tethers.find(r => r.b.rank === 'salvage' && r.a.alive)?.a ?? null;
      if (towShip) target = towShip;
      else if (w.tick % 20 === 0 || !target?.alive) {
        target = alive.reduce((b, f) => (!b || dist(f, h) < dist(b, h)) ? f : b, null);
      }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      const wantR = towShip ? 11 : 22;
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          return 2.0 * ((Math.hypot(q.x - ex, q.y - ey) - wantR) / 8) ** 2 + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

const getBot = (name) => name === 'deny_tow' ? makeDenyTowBot() : getFullBot(name);

function runFight(arm, botName, seed, { recordTrace = false, seconds = 65 } = {}) {
  const w = createWorld({
    seed, density: 0.35, aimLoose: 1.8, heals: true,
    team: { faction: 'shoal', minions: 3, rivals: 1 },
  });
  const brain = salvageField(arm);
  const bot = getBot(botName);
  const frames = [];

  while (w.t < seconds && !over(w)) {
    bot.act(w, w.hero);
    brain.act(w, foes(w));
    step(w);
    if (recordTrace && w.tick % 5 === 0) {
      const st = brain.stats();
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0, s._grafts ?? 0] : null),
        cousins: st.cousins.map(c => c.alive ? [+c.x.toFixed(2), +c.y.toFixed(2)] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.b.rank === 'salvage' ? 'salvage' : 'hero']),
      });
    }
  }
  const st = brain.stats();
  const escaped = st.escapedCount;
  const destroyed = w.ships.filter(s => s.side === 1 && !s.alive && !s._escaped).length;
  const swaps = st.obsSwaps;
  const towSwaps = swaps.filter(e => e.from === 'tow' || e.to === 'tow').length;
  return {
    arm, botName, seed,
    heroWin: (w.hero.alive && over(w)) ? 1 : 0,
    heroAlive: w.hero.alive ? 1 : 0,
    destroyed,
    escaped,
    grafts: st.graftsCompleted,
    deliveries: st.rimDeliveries,
    taken: +w.hero.taken.toFixed(1),
    t: +w.t.toFixed(2),
    swaps: swaps.length,
    towSwaps,
    swapLog: swaps,
    ...(recordTrace ? { rocks: [...w.cells.values()].flat(), ranks: w.ships.map(s => s.rank), frames } : {}),
  };
}

const args = process.argv.slice(2);
const nSeeds = args.includes('--pilot') ? 6 : 20;
const startSeed = 7001;
const seeds = Array.from({ length: nSeeds }, (_, i) => startSeed + i);
const bots = [...ALL_BOTS, 'deny_tow'];
const arms = ['graft_field', 'control_combat', 'control_nograft_return', 'escape_field', 'graft_freeyaw'];

const results = {};
const exampleSwaps = [];

for (const arm of arms) {
  const armSeeds = (!args.includes('--pilot') && arm === 'graft_freeyaw') ? seeds.slice(0, 10) : seeds;
  results[arm] = {};
  console.log(`\n=== ARM: ${arm} (${armSeeds.length} fresh seeds ${armSeeds[0]}..${armSeeds[armSeeds.length - 1]}) ===`);
  for (const b of bots) {
    const rows = armSeeds.map(sd => runFight(arm, b, sd));
    const avg = k => +(rows.reduce((a, r) => a + r[k], 0) / rows.length).toFixed(2);
    const frac = fn => +(rows.filter(fn).length / rows.length).toFixed(2);
    results[arm][b] = {
      heroWin: avg('heroWin'),
      heroAlive: avg('heroAlive'),
      destroyed: avg('destroyed'),
      escaped: avg('escaped'),
      grafts: avg('grafts'),
      deliveries: avg('deliveries'),
      taken: avg('taken'),
      seconds: avg('t'),
      towSwapsPerFight: avg('towSwaps'),
      fightsWithTowSwap: frac(r => r.towSwaps > 0),
      fightsWithGraft: frac(r => r.grafts > 0),
    };
    const r = results[arm][b];
    console.log(
      `  ${b.padEnd(9)} win=${String(Math.round(r.heroWin * 100)).padStart(3)}%  alive=${String(Math.round(r.heroAlive * 100)).padStart(3)}%  ` +
      `destr=${r.destroyed.toFixed(1)}  esc=${r.escaped.toFixed(1)}  graft=${r.grafts.toFixed(2)}  deliv=${r.deliveries.toFixed(2)}  ` +
      `taken=${r.taken.toFixed(1).padStart(5)}  t=${r.seconds.toFixed(1).padStart(4)}s  towSwaps=${r.towSwapsPerFight.toFixed(2)} (${Math.round(r.fightsWithTowSwap * 100)}%)`
    );
    if (arm === 'graft_field') {
      const rich = rows.find(x => x.grafts > 0 && x.towSwaps >= 2) ?? rows.find(x => x.towSwaps > 0);
      if (rich) exampleSwaps.push({ arm, bot: b, seed: rich.seed, grafts: rich.grafts, heroWin: rich.heroWin, swaps: rich.swapLog.slice(0, 10) });
    }
  }
}

if (!args.includes('--pilot')) {
  // Record key traces for thumbnails & figures (using a seed where a graft actually lands vs kite!)
  let bestKiteSeed = 7001;
  for (const sd of seeds) {
    const tr = runFight('graft_field', 'kite', sd, { recordTrace: true });
    if (tr.grafts >= 1 && !tr.heroWin) {
      writeFileSync(new URL('./trace_r2_graft_kite.json', import.meta.url), JSON.stringify(tr));
      bestKiteSeed = sd;
      break;
    }
  }
  if (!bestKiteSeed) bestKiteSeed = 7001;
  writeFileSync(new URL('./trace_r2_graft_kite_any.json', import.meta.url), JSON.stringify(runFight('graft_field', 'kite', bestKiteSeed, { recordTrace: true })));
  writeFileSync(new URL('./trace_r2_ctrl_kite.json', import.meta.url), JSON.stringify(runFight('control_combat', 'kite', bestKiteSeed, { recordTrace: true })));
  writeFileSync(new URL('./trace_r2_graft_rush.json', import.meta.url), JSON.stringify(runFight('graft_field', 'rush', bestKiteSeed, { recordTrace: true })));
  writeFileSync(new URL('./trace_r2_graft_deny.json', import.meta.url), JSON.stringify(runFight('graft_field', 'deny_tow', bestKiteSeed, { recordTrace: true })));
  writeFileSync(new URL('./salvage_field_results.json', import.meta.url), JSON.stringify({ seeds, results, exampleSwaps, traceSeed: bestKiteSeed }, null, 2));
  console.log('\nSaved neon/salvage_field_results.json and traces (traceSeed=' + bestKiteSeed + ')');
}
