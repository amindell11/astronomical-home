// Surgical adversarial test of Veil "The Photograph" (`lead/brains/photograph.mjs`) and Wonder's "Pass" (`wonder/brains/pass.mjs`).
// Hypothesis: Vanguard Lasers reach 58 u (one-shotting 20-HP NightshadeMinions at 24 dmg) and Vanguard maxSpeed=25 > Nightshade 22-24,
// while Photograph's camera REACH=46 u. So a player who simply backs to R=49 u (`long_kite`) — still well inside Laser range,
// outside camera reach — should break both Photograph and Pass with zero fancy eclipse footwork!
// Paired control: stock `kite` (R=38 u, inside REACH=46 u) and `eclipse` on the exact same 20 fresh seeds (7201..7220).
import { writeFileSync } from 'node:fs';
import { createWorld, fight, makePlanner, safety, rocksNear, foes, dist, lead, headingOf, aimYaw, wrap, clearLine } from '../petri/core.mjs';
import { BOTS } from '../petri/bots/index.mjs';
import photograph from '../lead/brains/photograph.mjs';

let passBrain = null;
try { passBrain = (await import('../wonder/brains/pass.mjs')).default; } catch {}

function makeLongKite(targetR = 49) {
  const nearest = (w, h) => foes(w).reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: `long_kite_${targetR}`,
    act(w, h) {
      if (w.tick % 20 === 0 || !target?.alive) target = nearest(w, h);
      if (!target) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      const T = target, g = h.gun, L = lead(h, T, g.speed), head = headingOf(L.x - h.x, L.y - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40), all = foes(w);
        out = plan.solve(w, h, (q, k, t) => {
          const ex = T.x + T.vx * t, ey = T.y + T.vy * t;
          let c = 1.6 * ((Math.hypot(q.x - ex, q.y - ey) - targetR) / 8) ** 2;
          for (const f of all) {
            const d = Math.hypot(q.x - f.x - f.vx * t, q.y - f.y - f.vy * t);
            c += 2.2 * Math.max(0, 47 - d) / 47;
          }
          return c + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      const cool = g.kind !== 'heat' || g.heatNow < 80;
      h.cmd.fire = cool && dist(h, T) < g.range * 0.96 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

const seeds = Array.from({ length: 20 }, (_, i) => 7201 + i);
const arms = [
  ['lead:photograph', () => photograph('photo')],
  ...(passBrain ? [['wonder:pass', () => passBrain('pass')]] : []),
];
const bots = [
  ['kite (R=38u)', () => BOTS.kite()],
  ['eclipse', () => BOTS.eclipse()],
  ['rush', () => BOTS.rush()],
  ['long_kite (R=49u)', () => makeLongKite(49)],
];

const out = {};
for (const [aname, makeB] of arms) {
  out[aname] = {};
  console.log(`\n=== ATTACK TARGET: ${aname} (20 fresh seeds 7201..7220) ===`);
  for (const [bname, makeBot] of bots) {
    let win = 0, photo = 0, died = 0, taken = 0, tSum = 0;
    for (const sd of seeds) {
      const w = createWorld({ seed: sd, density: 0.35, aimLoose: 1.8, heals: true, team: { faction: 'veil', minions: 4, rivals: 1 } });
      const r = fight({ world: w, brain: makeB(), bot: makeBot(), seconds: 90 });
      if (r.won) win++;
      if (r.verdict) photo++;
      if (r.died) died++;
      taken += r.taken; tSum += r.t;
    }
    const n = seeds.length;
    out[aname][bname] = { heroWin: +(win / n).toFixed(3), photographed: +(photo / n).toFixed(3), died: +(died / n).toFixed(3), taken: +(taken / n).toFixed(1), t: +(tSum / n).toFixed(1) };
    console.log(`  ${bname.padEnd(20)} win=${String(Math.round(win / n * 100)).padStart(3)}%  photographed=${String(Math.round(photo / n * 100)).padStart(3)}%  died=${String(Math.round(died / n * 100)).padStart(3)}%  taken=${(taken / n).toFixed(1).padStart(5)}  t=${(tSum / n).toFixed(1)}s`);
  }
}
writeFileSync(new URL('./attack_photograph_results.json', import.meta.url), JSON.stringify({ seeds, out }, null, 2));
console.log('\nSaved neon/attack_photograph_results.json');
