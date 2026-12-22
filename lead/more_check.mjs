import { createWorld, step, foes } from '../petri/core.mjs'; import { reinforce } from '../petri/more.mjs';
import today from '../petri/brains/today.mjs'; import scrap from '../neon/brains/scrap_weld.mjs'; import complete from '../wonder/brains/complete.mjs'; import { getR3Player } from '../neon/r3_harness.mjs';
const N = +(process.argv[2] ?? 8), who = (process.argv[3] ?? 'kite49,flank_behind,circle,corpse_bait').split(',');
const A = { 'today shoal': ['shoal', () => today('shoal')], 'today bastion': ['bastion', () => today('bastion')], 'today veil': ['veil', () => today('veil')], 'weld shoal': ['shoal', () => scrap('weld')], 'own prize shoal': ['shoal', () => complete('shoal')], 'own prize bastion': ['bastion', () => complete('bastion')], 'own prize veil': ['veil', () => complete('veil')] };
for (const [n, [f, mk]] of Object.entries(A)) for (const p of who) {
  let live = 0, kills = 0, T = 0, landed = 0, friend = 0, dmg = 0, about = 0, ticks = 0, maxW = [0, 0, 0, 0], v = {};
  for (let i = 0; i < N; i++) { const w = createWorld({ seed: 24001 + i, team: { faction: f, minions: 2, rivals: 1 } }), b = mk(), bot = getR3Player(p, b), more = reinforce(w, f); let L = 0, mw = 0;
    while (w.t < 90 && w.hero.alive && !w.verdict) { const n0 = foes(w).filter(s => s !== w.cargo).length, k = more().length; if (k > L) { L = k; landed++; if (n0) friend++; } bot.act(w, w.hero); b.act(w, foes(w)); step(w); about += foes(w).filter(s => s !== w.cargo).length; ticks++; if (w.tick % 25 === 0) for (const s of foes(w)) mw = Math.max(mw, s.welds?.length ?? 0); }
    live += w.hero.alive; T += w.t; dmg += w.hero.taken; kills += w.ships.filter(s => s.side === 1 && !s.alive).length; maxW[Math.min(3, mw)]++; if (w.verdict) v[w.verdict] = (v[w.verdict] ?? 0) + 1; }
  console.log(n.padEnd(18), p.padEnd(13), `alive ${Math.round(100 * live / N)}% secs ${(T / N).toFixed(0)} kills/min ${(60 * kills / T).toFixed(1)} damage/min ${(60 * dmg / T).toFixed(0)} about ${(about / ticks).toFixed(1)} squads/fight ${(landed / N).toFixed(1)} friend alive ${Math.round(100 * friend / Math.max(1, landed))}% welds ${maxW} ${JSON.stringify(v)}`);
}
