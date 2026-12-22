// Does it matter WHERE the enemy's prize is? The same two players (back off to 38 u, back off to 49 u) against a prize attached to the player and prizes attached to a place.
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
import { readFileSync } from 'node:fs'; import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import vane from '../wonder/brains/vane.mjs'; import { BOTS } from '../petri/bots/index.mjs'; import today from '../petri/brains/today.mjs'; import photograph from './brains/photograph.mjs'; import pass from '../wonder/brains/pass.mjs'; import relic from '../astra/brains/relic.mjs'; import salvage from '../neon/brains/salvage_marginal.mjs';
// Neon's own long_kite, taken from its script so the player is exactly the one that broke the photograph.
const src = readFileSync(new URL('../neon/attack_photograph.mjs', import.meta.url), 'utf8'), body = src.slice(src.indexOf('function makeLongKite'), src.indexOf('const seeds ='));
const longKite = new Function('foes', 'dist', 'makePlanner', 'lead', 'headingOf', 'rocksNear', 'safety', 'aimYaw', 'wrap', 'clearLine', body + '; return makeLongKite;')(foes, dist, makePlanner, lead, headingOf, rocksNear, safety, aimYaw, wrap, clearLine);
const T = (faction, minions) => ({ faction, rivals: 1, minions });
const ARMS = {
  'veil today': { team: T('veil', 4), make: () => today('veil'), got: () => 0 },
  'on you: photograph': { team: T('veil', 4), make: () => photograph('photo'), got: w => w.verdict ? 1 : 0 },
  'on you: photograph, reach 62': { team: T('veil', 4), make: () => photograph('photo', { reach: 62 }), got: w => w.verdict ? 1 : 0 },
  'on you: pass': { team: T('veil', 4), make: () => pass('pass'), got: w => w.verdict ? 1 : 0 },
  'in a place: captain': { team: T('bastion', 4), make: () => relic('haul'), got: w => w.verdict === 'Bastion took it home' ? 1 : 0 },
  'in a place: vane': { team: T('veil', 4), make: () => vane('vane'), got: w => w.verdict ? 1 : 0 },
  'in a place: dead mates': { team: T('shoal', 3), make: () => salvage('self_feeding'), got: (w, b) => b.stats().extracted > 0 ? 1 : 0 },
};
const [arm, N = 24, S0 = 8001] = process.argv.slice(2), A = ARMS[arm];
for (const [bn, mk] of [['kite 38', () => BOTS.kite()], ['kite 49', () => longKite(49)]]) { let got = 0, died = 0, clear = 0, taken = 0, t = 0;
  for (let i = 0; i < +N; i++) { const w = createWorld({ seed: +S0 + i, team: A.team }), brain = A.make(), bot = mk();
    while (w.t < 90 && w.hero.alive && foes(w).length && !w.verdict) { bot.act(w, w.hero); brain.act(w, foes(w)); step(w); }
    const g = A.got(w, brain); got += g; died += !w.hero.alive; clear += w.hero.alive && !g; taken += w.hero.taken; t += w.t; }
  console.log(`${arm.padEnd(30)} ${bn}  they got what they came for ${(100 * got / N).toFixed(0).padStart(3)}%  player died ${(100 * died / N).toFixed(0).padStart(3)}%  player denied them and lived ${(100 * clear / N).toFixed(0).padStart(3)}%  damage ${(taken / N).toFixed(0)}  ${(t / N).toFixed(0)}s`); }
