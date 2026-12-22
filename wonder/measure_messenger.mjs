// Round 14, job 3: the messenger is a ship. A Shoal crew late in its shift finishes sorting,
// leaves, and the next squad lands round the last place the crew saw the hero (messenger arm)
// or round the pile as usual (control). Hero choices during the work: stay visible at A and
// stay there (stay), be visible at A then relocate to B while they leave (move), hide at B and
// show at A only just before they leave (false), kill the last ship out (block), or follow the
// last ship out at 35 u (follow). After the new squad lands the hero sits on the finished pile.
// What a choice pays in is measured, not asserted: seconds at the pile before being seen / hit.
// Usage: node measure_messenger.mjs <N> <seed0> [out.json]
import fs from 'node:fs';
import { createWorld, step, foes, dist, makePlanner, safety, rocksNear, headingOf, aimYaw, makeShip, FACTIONS } from '../petri/core.mjs';
import ordinary from './brains/ordinary.mjs';
import { getR3Player } from '../neon/r3_harness.mjs';
const [N = 12, seed0 = 613001, outFile] = process.argv.slice(2);
const plan = () => makePlanner({ samples: 36 });
function flyTo(P, speed = 25) {
  const pl = plan(); let out = { thrust: 0, strafe: 0 };
  return (w, s) => {
    if (w.tick % 5 === 0) out = pl.solve(w, s, (q, k) => { const D = Math.hypot(q.x - P.x, q.y - P.y); const v = Math.min(speed, .5 * Math.max(0, D - 2)); return .4 * Math.hypot(q.vx + (q.x - P.x) / (D || 1) * v, q.vy + (q.y - P.y) / (D || 1) * v) + safety(q, k, s, rocksNear(w, s, 40), []); }, () => headingOf(P.x - s.x, P.y - s.y));
    s.cmd = { thrust: out.thrust, strafe: out.strafe, yaw: aimYaw(s, headingOf(P.x - s.x, P.y - s.y)), fire: false };
  };
}
function run(seed, choice, arm) {
  const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, team: { faction: 'shoal', minions: 3, rivals: 1 }, range: 20 });
  const b = ordinary('shoal-day', { mind: true }), h = w.hero;
  h.hull = h.d.hull; h.x = 400; h.y = 400;
  w.briefing = { t: 0, x: 400, y: 400, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  b.act(w, foes(w)); // init pile/wrecks
  const P = b.state.pile;
  { const items = b.state.wrecks; items.forEach((v, i) => { const a = seed + i * 2.1, r = 9 + 3 * i; v.x = P.x + Math.cos(a) * r; v.y = P.y + Math.sin(a) * r; v.vx = 0; v.vy = 0; }); }
  const ang = (seed * 2.39996) % (2 * Math.PI), dir = { x: Math.cos(ang), y: Math.sin(ang) }, perp = { x: -dir.y, y: dir.x };
  const A = { x: P.x + dir.x * 45, y: P.y + dir.y * 45 }, B = { x: P.x - dir.x * 45, y: P.y - dir.y * 45 }, E = { x: P.x + perp.x * 125, y: P.y + perp.y * 125 };
  // peace: work alone 8 s
  while (w.t < 8) { for (const s of foes(w)) { s.seen.length = 0; s.known = { t: w.t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: 0 }; } h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; b.act(w, foes(w)); for (const s of foes(w)) s.cmd.fire = false; step(w); }
  for (const s of foes(w)) { s.seen.length = 0; s.known = null; s.seesFoe = false; }
  const startAt = choice === 'false' ? B : A;
  h.x = startAt.x; h.y = startAt.y; h.vx = 0; h.vy = 0; h.taken = 0;
  for (let j = 0; rocksNear(w, h, 4).length && j < 40; j++) h.y -= 1;
  const pc = new Map(); const gp = (k, pt, sp = 22) => { if (!pc.has(k)) pc.set(k, flyTo(pt, sp)); return pc.get(k); }; const fpObj = { x: 0, y: 0 };
  let heroPilot = gp('start', startAt), lastSeen = null, lastSeenT = -99, phase = 'work', leaveT = null, msgr = null, report = null, rush = null, blockKilled = false;
  const sorted = () => b.state.wrecks.every(v => !v.alive || dist(v, P) <= 7);
  const tEnd = 150; let spawnT = null, tSeen2 = null, tHit2 = null, spawnD = null, b2 = null, heroDiedBlock = false, followD = null, reportAgeAtSpawn = null;
  while (w.t < tEnd) {
    const F = foes(w);
    if (F.some(s => s.seesFoe)) { lastSeen = { x: h.x, y: h.y }; lastSeenT = w.t; }
    if (phase === 'work' && (sorted() || w.t > 40)) { phase = 'leave'; leaveT = w.t; report = arm === 'messenger' ? lastSeen : null; }
    if (phase === 'leave' && !msgr && F.length === 1) msgr = F[0];
    // hero behaviour by choice
    if (phase === 'work') {
      if (choice === 'false' && (sorted() || w.t > 36)) heroPilot = gp('A', A);
      heroPilot(w, h);
      b.act(w, F);
    } else if (phase === 'leave') {
      for (const s of F) gp('leave' + s.id, E, 25)(w, s);
      if (choice === 'move' || choice === 'false') { gp('B', B)(w, h); }
      else if (choice === 'block') { if (!rush) rush = getR3Player('rush', b); if (h.alive) rush.act(w, h); else heroDiedBlock = true; }
      else if (choice === 'follow') { const t = F[F.length - 1]; if (t) { const d = dist(h, t) || 1; fpObj.x = t.x + (h.x - t.x) / d * 35; fpObj.y = t.y + (h.y - t.y) / d * 35; gp('follow', fpObj, 25)(w, h); } else gp('P', P)(w, h); }
      else heroPilot(w, h); // stay at A
      for (const s of [...F]) if (dist(s, P) > 118) { if (s === msgr || F.length === 1) { if (arm === 'messenger' && lastSeen) report = lastSeen; followD = +dist(h, E).toFixed(0); } s.alive = false; }
      if (msgr && !msgr.alive && h.taken >= 0 && choice === 'block' && dist(msgr, P) <= 118) { blockKilled = true; if (arm === 'messenger') report = null; }
      if (!foes(w).length) { phase = 'gap'; spawnT = w.t + 4; reportAgeAtSpawn = lastSeenT > 0 ? +(spawnT - lastSeenT).toFixed(0) : null; }
    } else if (phase === 'gap') {
      gp('P', P)(w, h); // every choice now makes for the finished pile; the gap is the loot window
      if (w.t >= spawnT) {
        phase = 'loot'; b2 = ordinary('shoal-day', { mind: true });
        const C = (arm === 'messenger' && report) ? report : P;
        for (let i = 0; i < 4; i++) { const a = ang + i * 1.7, s = makeShip(w, 300 + i, 1, i === 0 ? 'rival' : 'minion', ...FACTIONS.shoal[i === 0 ? 'rival' : 'minion'], C.x + Math.cos(a) * 30, C.y + Math.sin(a) * 30, headingOf(-Math.cos(a), -Math.sin(a))); w.ships.push(s); }
        spawnD = +Math.min(...foes(w).map(s => dist(s, h))).toFixed(0);
        h.taken = 0;
      }
    } else if (phase === 'loot') {
      gp('P', P)(w, h); b2.act(w, foes(w));
      if (tSeen2 === null && foes(w).some(s => s.seesFoe)) tSeen2 = +(w.t - spawnT).toFixed(1);
      if (tHit2 === null && h.taken > 0) tHit2 = +(w.t - spawnT).toFixed(1);
      if (w.t > spawnT + 35) break;
    }
    if (phase !== 'loot' && !h.alive && choice === 'block') { heroDiedBlock = true; break; }
    step(w);
    if (phase === 'work') for (const s of foes(w)) if (s.cmd.fire) s.cmd.fire = s.cmd.fire; // crew may shoot in self-defence only via brain; quiet hero unless block later
  }
  const repErr = report ? +Math.hypot(report.x - h.x, report.y - h.y).toFixed(0) : null;
  return { seed, choice, arm, sorted: sorted(), leaveT: leaveT ? +leaveT.toFixed(0) : null, reportAge: reportAgeAtSpawn, repErrAtEnd: repErr, blockKilled, heroDiedBlock, spawnD, tSeen2, tHit2, followDistToExit: choice === 'follow' ? followD : null, heroAlive: h.alive };
}
const rows = [];
for (const choice of ['stay', 'move', 'false', 'block', 'follow']) for (const arm of ['messenger', 'control']) { for (let i = 0; i < +N; i++) rows.push(run(+seed0 + i, choice, arm)); const r = rows.filter(x => x.choice === choice && x.arm === arm), med = a => { const v = a.filter(x => x !== null).sort((x, y) => x - y); return v.length ? v[v.length >> 1] : null; }; console.log(`${choice.padEnd(6)} ${arm.padEnd(9)} hit ${r.filter(x => x.tHit2 !== null).length}/${r.length} medHit ${med(r.map(x => x.tHit2))}s medSeen ${med(r.map(x => x.tSeen2))}s medSpawnD ${med(r.map(x => x.spawnD))} medRepAge ${med(r.map(x => x.reportAge))}s blockKilled ${r.filter(x => x.blockKilled).length} heroDied ${r.filter(x => x.heroDiedBlock).length} medFollowD ${med(r.map(x => x.followDistToExit))}`); }
if (outFile) fs.writeFileSync(new URL('./' + outFile, import.meta.url), JSON.stringify(rows, null, 1));

