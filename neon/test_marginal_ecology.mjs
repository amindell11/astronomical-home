// Rigorous evaluation of unscripted Marginal-Value Salvage Ecology (`neon/brains/salvage_marginal.mjs`).
// Answers all 4 Lead challenges:
//   (1) One drive, zero roles/flags -> measures actual mid-fight role swaps (screen <-> haul, hunt -> haul);
//   (2) Same questions across ALL arms (heroAlive, enemiesKilled, enemiesEscaped, damageTaken, seconds) including Control B (2 fighters, no salvage);
//   (3) All 4 layouts: enemy_side, behind_hero, one_wreck, and self_feeding (0 initial wrecks, dead mates only!).
import { writeFileSync } from 'node:fs';
import { createWorld, step, foes } from '../petri/core.mjs';
import { ALL_BOTS, getFullBot } from './common.mjs';
import salvageMarginal from './brains/salvage_marginal.mjs';

const SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112];
const BOTS_EVAL = ['circle', 'rush', 'kite', 'cover', 'slash', 'feint'];
const ARMS = [
  ['enemy_side',   { faction: 'shoal', rivals: 1, minions: 3 }],
  ['behind_hero',  { faction: 'shoal', rivals: 1, minions: 3 }],
  ['one_wreck',    { faction: 'shoal', rivals: 1, minions: 3 }],
  ['self_feeding', { faction: 'shoal', rivals: 1, minions: 3 }],
  ['control_4',    { faction: 'shoal', rivals: 1, minions: 3 }],
  ['control_2',    { faction: 'shoal', rivals: 1, minions: 1 }],
];

function runOne(arm, teamSpec, botName, seed, trace = 0) {
  const w = createWorld({ seed, density: 0.35, team: teamSpec });
  const brain = salvageMarginal(arm);
  const bot = getFullBot(botName);
  const frames = [];
  const totalStart = foes(w).length;

  while (w.t < 45 && w.hero.alive && foes(w).length > 0) {
    bot.act(w, w.hero);
    brain.act(w, foes(w));
    step(w);
    if (trace && w.tick % trace === 0) {
      const st = brain.stats();
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0] : null),
        prizes: (st.prizes ?? []).map(k => k.alive ? [+k.x.toFixed(2), +k.y.toFixed(2), k.kind] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.b.rank]),
      });
    }
  }
  const st = brain.stats();
  const aliveEnd = foes(w).length;
  const escaped = st.escapedCount;
  const destroyed = totalStart - aliveEnd - escaped;
  const tacticalSwaps = st.roleSwaps.filter(x =>
    (x.from === 'haul' && x.to === 'screen') ||
    (x.from === 'screen' && x.to === 'haul') ||
    (x.from === 'hunt_hero' && x.to === 'haul')
  );
  return {
    arm, botName, seed,
    heroAlive: w.hero.alive ? 1 : 0,
    destroyed,
    escaped,
    gone: destroyed + escaped,
    taken: +w.hero.taken.toFixed(1),
    t: +w.t.toFixed(2),
    extracted: st.extracted,
    extractedScrap: st.extractedScrap,
    extractedCousins: st.extractedCousins,
    totalSwaps: st.roleSwaps.length,
    tacticalSwaps: tacticalSwaps.length,
    swapLog: st.roleSwaps,
    rocks: trace ? [...w.cells.values()].flat() : undefined,
    ranks: trace ? w.ships.map(s => s.rank) : undefined,
    frames: trace ? frames : undefined,
  };
}

const results = {};
const exampleSwaps = [];

for (const [arm, teamSpec] of ARMS) {
  results[arm] = {};
  console.log(`\n=== ARM: ${arm} (${SEEDS.length} unseen seeds 101..112) ===`);
  for (const botName of BOTS_EVAL) {
    const saveTr = (arm === 'enemy_side' || arm === 'self_feeding' || arm === 'behind_hero') && ['kite', 'circle', 'rush'].includes(botName);
    const runs = SEEDS.map(seed => runOne(arm, teamSpec, botName, seed, (saveTr && seed === 103) ? 5 : 0));
    const n = runs.length;
    const avg = fn => +(runs.reduce((s, r) => s + fn(r), 0) / n).toFixed(2);
    const row = {
      heroAlive: avg(r => r.heroAlive),
      destroyed: avg(r => r.destroyed),
      escaped: avg(r => r.escaped),
      gone: avg(r => r.gone),
      taken: avg(r => r.taken),
      seconds: avg(r => r.t),
      extracted: avg(r => r.extracted),
      extractedScrap: avg(r => r.extractedScrap),
      extractedCousins: avg(r => r.extractedCousins),
      tacticalSwapsPerFight: avg(r => r.tacticalSwaps),
      fightsWithTacticalSwap: avg(r => r.tacticalSwaps > 0 ? 1 : 0),
    };
    results[arm][botName] = row;
    console.log(
      `  ${botName.padEnd(7)} alive=${(row.heroAlive*100).toFixed(0).padStart(3)}%  destr=${row.destroyed.toFixed(1)}  esc=${row.escaped.toFixed(1)}  gone=${row.gone.toFixed(1)}  taken=${row.taken.toFixed(1).padStart(5)}  t=${row.seconds.toFixed(1).padStart(4)}s  ext=${row.extracted.toFixed(2)} (scr=${row.extractedScrap.toFixed(2)},cou=${row.extractedCousins.toFixed(2)})  swaps=${row.tacticalSwapsPerFight.toFixed(2)} (${(row.fightsWithTacticalSwap*100).toFixed(0)}%)`
    );
    const tr = runs.find(r => r.frames);
    if (tr) {
      writeFileSync(new URL(`./trace_marg_${arm}_${botName}.json`, import.meta.url), JSON.stringify(tr));
    }
    const rich = runs.find(r => r.tacticalSwaps >= 2);
    if (rich && exampleSwaps.length < 6) {
      exampleSwaps.push({ arm, botName, seed: rich.seed, swaps: rich.swapLog });
    }
  }
}

console.log('\n=== Concrete Mid-Fight Role-Swap Examples ===');
for (const ex of exampleSwaps) {
  console.log(`  [${ex.arm} vs ${ex.botName}, seed=${ex.seed}]: ` + ex.swaps.map(s => `t=${s.t}s ship#${s.shipId}(${s.rank}) ${s.from}->${s.to}`).join(' | '));
}

writeFileSync(new URL('./marginal_ecology_results.json', import.meta.url), JSON.stringify({ results, exampleSwaps }, null, 2));
console.log('\nSaved marginal_ecology_results.json');
