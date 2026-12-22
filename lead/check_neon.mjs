// Independent check of Neon's self-feeding salvage on seeds it never used. Swaps count only changes between hauling, screening and hunting that both sides held for at least 0.5 s.
import { createWorld, step, foes } from '../petri/core.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import salvage from '../neon/brains/salvage_marginal.mjs';
const [arm = 'self_feeding', N = 20] = process.argv.slice(2);
for (const b of ['circle', 'rush', 'kite', 'slash']) { let alive = 0, kills = 0, esc = 0, taken = 0, out = 0, swaps = 0, with1 = 0, t = 0, both = 0;
  for (let i = 0; i < +N; i++) { const w = createWorld({ seed: 7001 + i, team: { faction: 'shoal', rivals: 1, minions: 3 } }), brain = salvage(arm), bot = BOTS[b](), n0 = foes(w).length;
    while (w.t < 45 && w.hero.alive && foes(w).length) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); }
    const s = brain.stats(), by = new Map(); for (const r of s.roleSwaps) (by.get(r.shipId) ?? by.set(r.shipId, []).get(r.shipId)).push(r);
    let k = 0; for (const L of by.values()) for (let j = 0; j < L.length; j++) if (L[j].from !== 'home' && L[j].to !== 'home' && L[j].t - (L[j - 1]?.t ?? 0) >= 0.5 && (L[j + 1]?.t ?? w.t) - L[j].t >= 0.5) k++;
    const e = s.escapedCount; alive += w.hero.alive; esc += e; kills += n0 - foes(w).length - e; taken += w.hero.taken; out += s.extracted; swaps += k; with1 += k > 0; t += w.t; }
  console.log(`${arm.padEnd(13)} ${b.padEnd(7)} alive ${(100 * alive / N).toFixed(0).padStart(3)}%  destroyed ${(kills / N).toFixed(1)}/4  escaped ${(esc / N).toFixed(1)}  hulls taken home ${(out / N).toFixed(2)}  damage ${(taken / N).toFixed(0)}  ${(t / N).toFixed(0)}s  held swaps ${(swaps / N).toFixed(1)} in ${(100 * with1 / N).toFixed(0)}% of fights`); }
