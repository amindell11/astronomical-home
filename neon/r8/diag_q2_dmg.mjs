// Quick dev diagnostic (640001..640008, n=8): breakdown of damage taken by typical hands
// from bare unwelded Shoal vs welded Shoal carriers, explaining why cutting hook misses 60->26%
// lifts median survival (+9-18 s) without producing a big 90 s survival jump on ordinary R6 squads.
import { createWorld, step, foes, dist } from '../../petri/core.mjs';
import { reinforce } from '../../petri/more.mjs';
import shoal from '../brains/shoal.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';

const HANDS = {
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
  best10:  { see: 0.3, wander: 4,  start: 8,  tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

const handList = process.argv[2] ? [process.argv[2]] : ['typical', 'best10'];
for (const hn of handList) for (const homeSafe of [false, true]) {
  let dmgBare = 0, dmgWeld = 0, dmgOther = 0, nWeldsSpawn = 0, nBlk = 0;
  for (let seed = 640001; seed <= 640008; seed++) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 3, rivals: 1 } });
    const more = reinforce(w, 'shoal'), b = shoal('shoal', { homeSafe, allowRip: false });
    const p = brush(late(ring26(w, { hands: HANDS[hn], side: 'plain', pull: 0 })), 5);
    let e0 = 0;
    while (w.t < 90 && w.hero.alive) {
      more(); p.act(w, w.hero); b.act(w, foes(w)); step(w);
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.id === 0) {
          const sh = w.ships.find(q => q.id === e.by);
          if (!sh || sh.side !== 1) dmgOther += e.dmg;
          else if ((sh.welds?.length ?? 0) > 0) dmgWeld += e.dmg;
          else dmgBare += e.dmg;
        }
      }
    }
    nWeldsSpawn += b.stats().weldsCompleted;
    nBlk += b.stats().shieldBlocks;
  }
  const tot = Math.max(1, dmgBare + dmgWeld + dmgOther);
  console.log(`${hn.padEnd(7)} homeSafe=${String(homeSafe).padEnd(5)} | totalDmg=${(tot/8).toFixed(1)}/fight | bare=${(100*dmgBare/tot).toFixed(1)}% welded=${(100*dmgWeld/tot).toFixed(1)}% rocks=${(100*dmgOther/tot).toFixed(1)}% | welds=${(nWeldsSpawn/8).toFixed(2)} blk=${(nBlk/8).toFixed(1)}`);
}
