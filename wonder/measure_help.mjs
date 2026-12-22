// Help-with-the-job measure. A quiet pilot either helps (tows a wreck / fills the line gap) or parks and watches.
// Usage: node wonder/measure_help.mjs <shoal|bastion> <mind|help> <N> <seed0> [players] [out.json]
// help arm: the intruder counts as a worker inside the business term. mind arm: same reaction, no worker credit.
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, tether, clamp } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';

const segU = (q, A, B) => {
  const dx = B.x - A.x, dy = B.y - A.y, L = dx * dx + dy * dy || 1e-9;
  const u = clamp(((q.x - A.x) * dx + (q.y - A.y) * dy) / L, 0, 1);
  return { u: u * Math.sqrt(L), len: Math.sqrt(L), px: A.x + dx * u, py: A.y + dy * u, d: Math.hypot(q.x - A.x - dx * u, q.y - A.y - dy * u) };
};
function helperBot(faction, brain, C) {
  const plan = makePlanner({ samples: 36 });
  let out = { thrust: 0, strafe: 0 };
  return {
    name: 'helper', deliveries: 0,
    act(w, h) {
      const S = brain.state, rocks = rocksNear(w, h, 40);
      if (faction === 'shoal') {
        const P = S.pile, live = S.wrecks.filter(v => v.alive && dist(v, P) > 7);
        let tow = w.tethers.find(r => r.a === h)?.b ?? null;
        if (tow && dist(tow, P) <= 7) { w.tethers = w.tethers.filter(r => r.a !== h); this.deliveries++; tow = null; }
        if (!tow) {
          const v = live.filter(x => !w.tethers.some(r => r.b === x)).sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (v && dist(h, v) < 6) { tether(w, h, v, { len: Math.max(5, dist(h, v)), min: 5, reel: 1, snap: 14, slip: 6, seconds: 1e9 }); tow = v; }
        }
        if (w.tick % 5 === 0) {
          if (tow) {
            const hx = P.x - tow.x, hy = P.y - tow.y, hm = Math.hypot(hx, hy) || 1;
            const T = { x: P.x + hx / hm * 7, y: P.y + hy / hm * 7 };
            out = plan.solve(w, h, (q, k) => 6 * (Math.hypot(q.x - T.x, q.y - T.y) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
          } else {
            const v = live.filter(x => !w.tethers.some(r => r.b === x)).sort((a, b) => dist(h, a) - dist(h, b))[0];
            const T = v ?? { x: P.x, y: P.y };
            out = plan.solve(w, h, (q, k, t) => 5 * (Math.hypot(q.x - (T.x + (T.vx ?? 0) * t), q.y - (T.y + (T.vy ?? 0) * t)) / 8) ** 2 + safety(q, k, h, rocks, []), q => headingOf(T.x - q.x, T.y - q.y));
          }
        }
      } else {
        const { A, B } = S;
        if (w.tick % 5 === 0) {
          const us = [0, ...foes(w).map(s => segU(s, A, B).u), segU(h, A, B).len].sort((a, b) => a - b);
          let bestGap = -1, bestMid = us[0];
          for (let i = 1; i < us.length; i++) if (us[i] - us[i - 1] > bestGap) { bestGap = us[i] - us[i - 1]; bestMid = (us[i] + us[i - 1]) / 2; }
          const L = segU(h, A, B).len, dx = (B.x - A.x) / L, dy = (B.y - A.y) / L;
          const T = { x: A.x + dx * bestMid, y: A.y + dy * bestMid };
          out = plan.solve(w, h, (q, k) => 5 * (Math.hypot(q.x - T.x, q.y - T.y) / 7) ** 2 + safety(q, k, h, rocks, []), () => headingOf(dx, dy));
        }
      }
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
    },
  };
}
function parkBot(C, ang) {
  const plan = makePlanner({ samples: 36 });
  const station = { x: C.x + Math.cos(ang) * 35, y: C.y + Math.sin(ang) * 35 };
  let out = { thrust: 0, strafe: 0 };
  return {
    name: 'park', deliveries: 0,
    act(w, h) {
      if (w.tick % 5 === 0) out = plan.solve(w, h, (q, k) => 3 * (Math.hypot(q.x - station.x, q.y - station.y) / 8) ** 2 + safety(q, k, h, rocksNear(w, h, 40), []), () => headingOf(C.x - h.x, C.y - h.y));
      h.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(h, headingOf(C.x - h.x, C.y - h.y)), fire: false };
    },
  };
}

const [faction = 'shoal', arm = 'mind', N = 8, seed0 = 37011, playersArg, outFile] = process.argv.slice(2);
const players = (playersArg ?? 'helper,park').split(',');
const result = {};
for (const pname of players) {
  const rows = [];
  for (let i = 0; i < +N; i++) {
    const w = createWorld({ seed: +seed0 + i, density: 0.35, aimLoose: 1.8, team: { faction, minions: 3, rivals: 1 }, range: 20 });
    const brain = ordinary(faction + '-day', { mind: true, help: arm !== 'mind', tolerate: arm === 'tolerate' }), h = w.hero;
    h.hull = 1e6; h.x = 400; h.y = 400;
    w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
    while (w.t < 10) {
      for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; }
      h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      brain.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w);
    }
    for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
    const S = brain.state;
    const C = S.pile ?? { x: (S.A.x + S.B.x) / 2, y: (S.A.y + S.B.y) / 2 };
    const ang = (i * 2.39996) % (2 * Math.PI);
    const bot = pname === 'helper' ? helperBot(faction, brain, C) : parkBot(C, ang);
    h.x = C.x + Math.cos(ang) * 35; h.y = C.y + Math.sin(ang) * 35; h.vx = 0; h.vy = 0; h.taken = 0;
    for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
    const d0 = faction === 'shoal' ? S.wrecks.map(v => dist(v, S.pile)) : null;
    const t0 = w.t;
    let tHit = null, prevTaken = 0, dmgJob = 0, dmgFree = 0, tJob = 0; const lineSamples = [];
    while (w.t < t0 + 40 && foes(w).length) {
      bot.act(w, h); brain.act(w, foes(w)); step(w);
      if (tHit === null && h.taken > 0) tHit = w.t - t0;
      const onJob = faction === 'shoal' ? w.tethers.some(r => r.a === h) : segU(h, S.A, S.B).d < 4;
      if (onJob) { dmgJob += h.taken - prevTaken; tJob += 0.02; } else dmgFree += h.taken - prevTaken;
      prevTaken = h.taken;
      if (faction === 'bastion' && w.tick % 25 === 0) {
        const us = foes(w).map(s => segU(s, S.A, S.B)).sort((a, b) => a.u - b.u);
        let gap = 0; for (let j = 1; j < us.length; j++) gap = Math.max(gap, us[j].u - us[j - 1].u);
        const usH = [...us.map(x => x.u), segU(h, S.A, S.B).u].sort((a, b) => a - b);
        let gapH = 0; for (let j = 1; j < usH.length; j++) gapH = Math.max(gapH, usH[j] - usH[j - 1]);
        lineSamples.push({ meanD: us.reduce((a, x) => a + x.d, 0) / us.length, gap, gapH });
      }
    }
    const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
    rows.push(faction === 'shoal'
      ? { seed: +seed0 + i, closed: +(mean(d0) - mean(S.wrecks.map(v => dist(v, S.pile)))).toFixed(2), sorted: S.wrecks.filter(v => dist(v, S.pile) <= 7).length, deliveries: bot.deliveries, tHit, dmg: +h.taken.toFixed(0), dmgJob: +dmgJob.toFixed(0), dmgFree: +dmgFree.toFixed(0), tJob: +tJob.toFixed(1) }
      : { seed: +seed0 + i, meanD: +mean(lineSamples.map(x => x.meanD)).toFixed(2), gap: +mean(lineSamples.map(x => x.gap)).toFixed(1), gapH: +mean(lineSamples.map(x => x.gapH)).toFixed(1), tHit, dmg: +h.taken.toFixed(0), dmgJob: +dmgJob.toFixed(0), dmgFree: +dmgFree.toFixed(0), tJob: +tJob.toFixed(1) });
  }
  result[pname] = rows;
  const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
  console.log(faction === 'shoal'
    ? `${faction} ${arm} seeds ${seed0}+ ${pname.padEnd(7)} closed ${mean(rows.map(r => r.closed)).toFixed(1)} sorted ${mean(rows.map(r => r.sorted)).toFixed(2)} heroDeliveries ${mean(rows.map(r => r.deliveries)).toFixed(2)} hit ${rows.filter(r => r.tHit !== null).length}/${rows.length} meanDmg ${mean(rows.map(r => r.dmg)).toFixed(0)} dmgOnJob ${mean(rows.map(r => r.dmgJob)).toFixed(0)} dmgOffJob ${mean(rows.map(r => r.dmgFree)).toFixed(0)} tJob ${mean(rows.map(r => r.tJob)).toFixed(1)}s`
    : `${faction} ${arm} seeds ${seed0}+ ${pname.padEnd(7)} meanDistToLine ${mean(rows.map(r => r.meanD)).toFixed(1)} foeGap ${mean(rows.map(r => r.gap)).toFixed(1)} gapWithHero ${mean(rows.map(r => r.gapH)).toFixed(1)} hit ${rows.filter(r => r.tHit !== null).length}/${rows.length} meanDmg ${mean(rows.map(r => r.dmg)).toFixed(0)} dmgOnLine ${mean(rows.map(r => r.dmgJob)).toFixed(0)} dmgOffLine ${mean(rows.map(r => r.dmgFree)).toFixed(0)} tOnLine ${mean(rows.map(r => r.tJob)).toFixed(1)}s`);
}
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify({ faction, arm, seeds: `${seed0}-${+seed0 + +N - 1}`, result }, null, 1));
