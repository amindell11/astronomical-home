// Choral round 22: Q1 lock, Q2 conducting, Q3 off-beat pay, Q4 conduct-then-use.
// node choral_fight.mjs <n> <base> [arms]   TAG env output in choral/  SHOTS=1 saves every shot.
// Arms Q1/Q2: <choral|deaf|metronome>-<fight|quiet|random|c14|c17|c20|c23|c26>
// Arms Q3/Q4: <choral|deaf>-<listen|shift|conductuse>-<best10|typical>
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, headingOf, rocksNear, aimYaw } from '../petri/core.mjs';
import { late, worker } from '../opus/r3/pilots.mjs';
import { human } from '../opus/r4/human.mjs';
import { camera } from '../opus/r4/screen.mjs';
import choral from './choral_brain.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'choral-fight').split(',');
const T = +(process.env.T ?? 90), TAG = process.env.TAG ?? 'x', SHOTS = !!process.env.SHOTS, FLOOR = +(process.env.FLOOR ?? 0.3);
fs.mkdirSync('choral', { recursive: true });
const out = `choral/${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const shotsOut = `choral/shots_${TAG}_${base}.jsonl`; if (SHOTS) fs.writeFileSync(shotsOut, '');
const WAY = [{ x: 32, y: 42 }, { x: -32, y: 42 }, { x: -32, y: -18 }, { x: 32, y: -18 }];
const CONDUCT_T0 = 8, CONDUCT_T1 = 28;

for (let i = 0; i < n; i++) for (const arm of ARMS) {
  const seed = base + i, parts = arm.split('-');
  const mode = parts[0], kind = parts[1], level = parts[2] ?? 'typical';
  const Tc = kind?.startsWith('c') && kind.length === 3 ? +kind.slice(1) / 10 : kind === 'conductuse' ? 2.3 : null;
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: { faction: 'shoal', minions: 4, rivals: 1 }, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const h = w.hero, r = rng(seed * 3461 + 717), team0 = w.ships.filter(s => s.side === 1);
  w.goesOn = true; w.briefing = { ...w.briefing, t: -1e4 };
  const free = (s, g = 2) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
  team0.forEach((s, j) => { const a = j * 1.35 + r(), R = 14 + r() * 8; s.x = Math.cos(a) * R; s.y = -5 + Math.sin(a) * R; s.yaw = headingOf(-Math.cos(a), -Math.sin(a)); s.known = null; s.seen.length = 0; free(s); });
  h.x = 0; h.y = -62; h.vx = h.vy = 0; h.yaw = 0; free(h, 4);
  const brain = choral({ mode, floor: FLOOR });
  const cam = camera();

  // patrol goal with waypoint cycling
  let wi = 0;
  const goal = () => { if (dist(h, WAY[wi]) < 9) wi = (wi + 1) % WAY.length; return WAY[wi]; };
  const armed = kind === 'fight' || kind === 'listen' || kind === 'shift' || kind === 'conductuse';
  const basePilot = worker(goal, armed ? { arms: true } : {});

  // beat tracker for Q3/Q4: on-screen enemy flashes only, 0.3 s late
  const shift = kind === 'shift' ? rng(seed * 977 + 13)() : 0;
  const bt = { seen: new Set(), queue: [], onsets: [], period: null, anchor: null, chordN: 0 };
  function beatPhase(w2) {
    for (const q of w2.shots) {
      if (bt.seen.has(q.id)) continue; bt.seen.add(q.id);
      if (q.by?.side === 1 && cam.sees(q)) bt.queue.push(w2.t);
    }
    while (bt.queue.length && w2.t >= bt.queue[0] + 0.3) {
      const t = bt.queue.shift();
      if (!bt.onsets.length || t - bt.onsets[bt.onsets.length - 1] > 0.25) bt.onsets.push(t);
      if (bt.onsets.length > 40) bt.onsets.shift();
      const iv = [];
      for (let k = Math.max(1, bt.onsets.length - 6); k < bt.onsets.length; k++) { const d = bt.onsets[k] - bt.onsets[k - 1]; if (d > 0.8 && d < 4) iv.push(d); }
      if (iv.length >= 2) { iv.sort((a, b) => a - b); bt.period = iv[Math.floor(iv.length / 2)]; bt.anchor = bt.onsets[bt.onsets.length - 1]; }
    }
    if (!bt.period || bt.anchor == null) return null;
    return (((w2.t - bt.anchor) / bt.period) % 1 + 1 + shift) % 1;
  }
  const beatPilot = { act(w2, h2) {
    basePilot.act(w2, h2);
    const ph = beatPhase(w2);
    if (ph == null) return;
    if (ph > 0.88 || ph < 0.12) { // chord: dodge sideways, hold the burn
      const k = Math.floor((w2.t - bt.anchor) / bt.period);
      h2.cmd.strafe = k % 2 ? 1 : -1; h2.cmd.thrust *= 0.35;
    } else if (ph < 0.4) { h2.cmd.thrust *= 0.5; h2.cmd.strafe *= 0.5; } // just after chord: settle
    // trough 0.4..0.88: move at full
  } };

  // conducting schedule
  const fireTimes = [];
  if (Tc) for (let t = CONDUCT_T0; t < CONDUCT_T1; t += Tc) fireTimes.push(+t.toFixed(2));
  if (kind === 'random') { const rr = rng(seed * 613 + 7); let t = CONDUCT_T0; const cnt = Math.round((CONDUCT_T1 - CONDUCT_T0) / 2.0); const ts = []; for (let k = 0; k < cnt; k++) ts.push(t + rr() * (CONDUCT_T1 - CONDUCT_T0)); fireTimes.push(...ts.sort((a, b) => a - b)); }
  let fi = 0, lastConduct = null;
  const conductPilot = { act(w2, h2) {
    basePilot.act(w2, h2); h2.cmd.fire = false;
    if (fi < fireTimes.length && w2.t >= fireTimes[fi]) {
      fi++; lastConduct = w2.t;
      h2.cmd.yaw = aimYaw(h2, headingOf(0, -1)); h2.cmd.fire = true; // at empty sky, south
    }
  } };
  const conductUsePilot = { act(w2, h2) {
    if (w2.t < CONDUCT_T1) { conductPilot.act(w2, h2); return; }
    if (bt.period == null && lastConduct != null) { bt.period = 2.3; bt.anchor = lastConduct; }
    beatPilot.act(w2, h2);
  } };

  let pilot;
  if (kind === 'listen' || kind === 'shift') pilot = late(human(beatPilot, level));
  else if (kind === 'conductuse') pilot = late(human(conductUsePilot, level));
  else if (Tc || kind === 'random') pilot = late(conductPilot);
  else if (kind === 'fight') pilot = late(human(basePilot, 'typical'));
  else pilot = late(basePilot); // quiet: evading, unarmed

  const seenAll = new Set(), enemyShots = [], enemyShotsBy = {}, heroShots = [];
  let rockKills = 0, evSeen = 0;
  while (w.t < T && h.alive && foes(w).length) {
    pilot.act(w, h);
    if (kind === 'quiet' || kind === 'random' || Tc) { /* conductPilot already zeroes stray fire */ }
    if (kind === 'quiet') h.cmd.fire = false;
    brain.act(w, foes(w));
    step(w);
    cam.look(h, foes(w));
    for (const q of w.shots) {
      if (seenAll.has(q.id)) continue; seenAll.add(q.id);
      const byHero = q.by === h;
      if (byHero) heroShots.push(+w.t.toFixed(2));
      else if (q.by?.side === 1) { enemyShots.push(+w.t.toFixed(2)); (enemyShotsBy[q.by.id] ??= []).push(+w.t.toFixed(2)); }
      if (SHOTS) fs.appendFileSync(shotsOut, JSON.stringify({ seed, arm, t: +w.t.toFixed(2), x: +q.x.toFixed(1), y: +q.y.toFixed(1), by: q.by?.id ?? -1, side: q.by?.side ?? -1 }) + '\n');
    }
    for (; evSeen < w.events.length; evSeen++) { const e = w.events[evSeen]; if (e.e === 'kill' && e.by === -1 && team0.some(s => s.id === e.id)) rockKills++; }
  }
  const rec = { seed, arm, mode, kind, level: armed ? level : null, Tc, floor: FLOOR, alive: h.alive, t: +w.t.toFixed(1), taken: Math.round(h.taken ?? 0), kills: team0.filter(s => !s.alive).length - rockKills, lost: team0.filter(s => !s.alive).length, rockKills, enemies: team0.length, nEnemyShots: enemyShots.length, nHeroShots: heroShots.length, enemyShots, enemyShotsBy, heroShots };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  console.log(JSON.stringify({ ...rec, enemyShots: undefined, enemyShotsBy: undefined, heroShots: undefined }));
}
