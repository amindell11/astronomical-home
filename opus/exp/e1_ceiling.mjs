// E1. The ceiling on any mind: hero flies a recorded path; enemies get straight-line, held-control or TRUE knowledge of it.
import { DT, createWorld, makePlanner, rocksNear, perceive, headingOf, step, foes, fight } from '../../petri/core.mjs';
import { BOTS } from '../../petri/bots/index.mjs';
import today from '../../petri/brains/today.mjs';
import { W, squadCost, holdEstimate, rollHold, lineTrack, gunnerAt, mean, sem } from './lib.mjs';
const seeds = +(process.argv[2] ?? 6), SEC = 50, TS = Array.from({ length: 10 }, (_, k) => (k + 1) * 0.17);
const immortal = w => { for (const s of w.ships) { s.d = { ...s.d, hull: 1e9, shield: 0 }; s.hull = 1e9; s.shield = 0; } return w; };
function record(faction, bot, seed) {
  const w = immortal(createWorld({ seed, team: { faction, minions: 4, rivals: 1 } })), b = BOTS[bot](), br = today(faction), tr = [];
  while (w.t < SEC + 3) { b.act(w, w.hero); br.act(w, foes(w)); step(w); const h = w.hero; tr.push({ x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }); }
  return tr;
}
function replay(faction, seed, tr, move, aim) {
  const w = immortal(createWorld({ seed, team: { faction, minions: 4, rivals: 1 } })), h = w.hero, minds = new Map(), c = W[faction];
  h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; let gunHits = 0, near = 0, n = 0;
  while (w.t < SEC) {
    const team = foes(w), truth = t => tr[Math.min(tr.length - 1, Math.max(0, w.tick - 1 + Math.round(t / DT)))];
    for (const s of team) {
      let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner(), path: null, out: { thrust: 0, strafe: 0 } });
      const know = (kind, ts) => kind === 'oracle' ? ts.map(truth) : kind === 'hold' ? rollHold(holdEstimate(w, s), ts, h.d) : lineTrack(perceive(w, s), ts);
      if ((w.tick + s.id * 2) % 6 === 0) {
        const rocks = rocksNear(w, s, 40), mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path), track = know(move, TS);
        m.out = m.plan.solve(w, s, squadCost(c, w, s, track, mates, rocks), (q, t) => { const e = track[Math.min(9, Math.floor(t / 0.17))]; return headingOf(e.x - q.x, e.y - q.y); }); m.path = m.out.path;
      }
      s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; gunnerAt(w, s, t => know(aim, [t])[0]);
    }
    step(w); Object.assign(h, tr[w.tick - 1]);
  }
  for (const e of w.events) if (e.e === 'hit' && e.id === 0 && e.by > 0) gunHits += e.dmg;
  return gunHits / SEC * 60;
}
const conds = [['line', 'line'], ['hold', 'line'], ['oracle', 'line'], ['line', 'hold'], ['line', 'oracle'], ['hold', 'hold'], ['oracle', 'oracle']];
console.log('damage per minute to an unkillable hero on rails; move belief / aim belief; mean ± sem over', seeds, 'seeds');
for (const f of (process.argv[3] ? [process.argv[3]] : ['shoal', 'bastion', 'veil'])) for (const bot of ['circle', 'slash', 'rush']) {
  const trs = Array.from({ length: seeds }, (_, i) => record(f, bot, 100 + i));
  console.log(f.padEnd(8), bot.padEnd(7), conds.map(([m, a]) => { const r = trs.map((tr, i) => replay(f, 100 + i, tr, m, a)); return `${m}/${a} ${mean(r).toFixed(0)}±${sem(r).toFixed(0)}`; }).join('  '));
}
