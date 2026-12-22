// Haul v2 (from lead/haul/haul.mjs): finisher pricing + holder keeps pricing. Keep-flying is the baseline.
// node haul2.mjs <n> <base> [arms]  TAG env output. FRAMES=1 dumps lead film.py-format frames.
// Arms: <kidnap|off>-<fly|bait|baitdull>-<fresh|hurt>
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, makeShip, headingOf, rocksNear, clearLine, tether, hurt } from '../petri/core.mjs';
import { late, worker } from '../opus/r3/pilots.mjs';
import { human } from '../opus/r4/human.mjs';
import kidnapBrain from './shoal_kidnap2.mjs';
import today from '../petri/brains/today.mjs';
import { webThrow } from '../astra/r4/trawl.mjs';
import { camera } from '../opus/r4/screen.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'kidnap-fly-fresh').split(',');
const T = +(process.env.T ?? 150), TAG = process.env.TAG ?? 'x', FRAMES = !!process.env.FRAMES;
fs.mkdirSync('haul2', { recursive: true });
const out = `haul2/${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const H = { x: 0, y: -40 }, PILE_R = 10.5, NORTH = { x: 30, y: 85 };

for (let i = 0; i < n; i++) for (const arm of ARMS) {
  const seed = base + i;
  const parts = arm.split('-'), brainKind = parts[0], health = parts[parts.length - 1], policy0 = parts.slice(1, -1).join('-');
  const dull = policy0 === 'baitdull', policy = dull ? 'bait' : policy0;
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: { faction: 'shoal', minions: 3, rivals: 1 }, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const h = w.hero, r = rng(seed * 3461 + 933), team = foes(w);
  w.hullsStopShots = true; w.goesOn = true; w.briefing = { ...w.briefing, t: -1e4 };
  const free = (s, g = 2) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
  team.forEach((s, j) => { const a = j * 1.7 + r(), R = 12 + r() * 8; s.x = H.x + Math.cos(a) * R; s.y = H.y + Math.sin(a) * R; s.yaw = headingOf(-Math.cos(a), -Math.sin(a)); s.known = null; s.seen.length = 0; free(s); });
  const mkWreck = (x, y) => { const s = makeShip(w, w.ships.length, 2, 'salvage', 'Vanguard', 'Lasers', x, y, r() * 6.283); s.d = { ...s.d, hull: 1e6, shield: 0, regenRate: 0 }; s.hull = 1e6; s.shield = 0; s.loose = s.fixture = true; free(s); w.ships.push(s); return s; };
  const theirs = mkWreck(H.x + 14, H.y), bait = policy === 'bait' ? mkWreck(8, -88) : null;
  h.x = 0; h.y = -95; h.vx = h.vy = 0; h.yaw = 0; free(h, 4);
  if (health === 'hurt') { h.hull = Math.round(h.d.hull * 0.35); h.shield = 0; }
  const hullList = bait && !dull ? [theirs, bait] : [theirs];
  const brain = brainKind === 'hooknowant' ? today('shoal') : kidnapBrain({ pile: { ...H, r: PILE_R }, hulls: hullList, allowBank: false, capture: brainKind === 'kidnap' });
  // hero harpoon (bait tow / throw), same rules as onesky
  let rope = null, rounds = 3, back = 0; const press = { at: null };
  function harpoon() {
    if (rope && !w.tethers.includes(rope)) rope = null;
    if (rounds < 3 && (back += .02) >= 6) { rounds++; back = 0; }
    const at = press.at; press.at = null; if (!at || !h.alive) return;
    if (rope) { const c = rope.b, v = webThrow(c, h, at); c.vx += v.x; c.vy += v.y; w.tethers = w.tethers.filter(q => q !== rope); rope = null; return; }
    if (!rounds) return;
    const c = w.ships.filter(q => q.side > 0 && q.alive && dist(q, h) < 35 && dist(q, at) < 6 && clearLine(w, h, q)).sort((p, q) => dist(p, at) - dist(q, at))[0];
    rounds--; if (c) rope = tether(w, h, c);
  }
  let trawlCd = 0;
  const ropedBy = () => w.tethers.find(r0 => r0.b === h && r0.a !== h) ?? null;
  let outcome = null, firstHook = null, ropeSec = 0, ropeStretch = 0, curStretch = 0, steerSum = 0, steerN = 0, hooks = 0, wasRoped = false, inPileSec = 0;
  let baitThrown = null, baitTakenBy = null, exitT = null, stripT = null, switches = 0, firstSwitch = null, evSeen = 0;
  const cam = FRAMES ? camera() : null, frames = [];
  const rocksList = FRAMES ? [...new Set([...w.cells.values()].flat())].map(k => [k.x, k.y, k.r]) : [];
  const nearestRockPt = () => { const ks = rocksNear(w, h, 45); return ks.length ? { x: ks[0].x, y: ks[0].y } : { x: h.x, y: h.y }; };
  const goalFn = () => {
    const rb = ropedBy();
    if (rb) {
      if (policy === 'rock') return nearestRockPt();
      if (policy === 'drag') return { x: 0, y: -130 };
    }
    return NORTH;
  };
  const flyBase = worker(goalFn, policy === 'shoot' ? { arms: true } : {});
  const fly = late(policy === 'shoot' ? human(flyBase, 'typical') : flyBase);

  while (w.t < T && h.alive && !outcome) {
    const rb0 = ropedBy();
    fly.act(w, h);
    if (policy !== 'shoot') h.cmd.fire = false;
    if (rb0) {
      h.cmd.thrust *= .5; h.cmd.strafe *= .5; // roped live ship, as onesky flies it
      if (policy === 'passive') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
      if (policy === 'bait' && baitThrown == null && rope) { press.at = { x: rb0.a.x, y: rb0.a.y }; baitThrown = +w.t.toFixed(1); }
    }
    if (policy === 'bait' && !rope && baitThrown == null && bait && w.tick % 5 === 0 && dist(bait, h) < 33 && w.t > .6)
      press.at = { x: bait.x + bait.vx * .25, y: bait.y + bait.vy * .25 };
    if (bait && baitTakenBy == null && w.tethers.some(r0 => r0.b === bait && r0.a !== h)) baitTakenBy = +w.t.toFixed(1);
    harpoon();
    brain.act(w, foes(w));
    if (brainKind === 'hooknowant') { // today's trawl: hook without wanting
      trawlCd -= .02;
      if (!ropedBy() && trawlCd <= 0) {
        const c = team.filter(s => s.alive && dist(s, h) < 35 && clearLine(w, s, h)).sort((a, z) => dist(a, h) - dist(z, h))[0];
        if (c) { tether(w, c, h); trawlCd = 4; }
      }
    }
    step(w);
    for (; evSeen < w.events.length; evSeen++) if (w.events[evSeen].e === 'cap_switch') { switches++; firstSwitch ??= +w.t.toFixed(1); }
    if (cam) cam.look(h, foes(w));
    const rb = ropedBy();
    if (rb && !wasRoped) { hooks++; firstHook ??= +w.t.toFixed(1); }
    wasRoped = !!rb;
    if (rb) {
      ropeSec += .02; curStretch += .02; ropeStretch = Math.max(ropeStretch, curStretch);
      const G = goalFn(), gl = Math.hypot(G.x - h.x, G.y - h.y) || 1, vl = Math.hypot(h.vx, h.vy);
      if (vl > 1) { steerSum += ((h.vx * (G.x - h.x) / gl) + (h.vy * (G.y - h.y) / gl)) / vl; steerN++; }
      if (dist(h, H) <= PILE_R) { inPileSec += .02; if (inPileSec >= 1) { outcome = 'stripped'; stripT = +w.t.toFixed(1); hurt(w, h, 9999, rb.a); } } else inPileSec = 0;
    } else { curStretch = 0; inPileSec = 0; }
    if (h.alive && h.y > 80) { outcome = 'exited'; exitT = +w.t.toFixed(1); }
    if (FRAMES && w.tick % 2 === 0) frames.push({ t: +w.t.toFixed(2), a: firstHook, hit: -99, s: [[0, 'you', Math.round(h.x), Math.round(h.y), +h.yaw.toFixed(2), h.cmd.thrust], ...team.filter(s => s.alive).map(s => [s.id, 'them', Math.round(s.x), Math.round(s.y), +s.yaw.toFixed(2), s.cmd.thrust]), ...w.ships.filter(s => s.side === 2).map(s => [s.id, 'hull', Math.round(s.x), Math.round(s.y), +s.yaw.toFixed(2), 0])], r: w.tethers.map(r0 => [Math.round(r0.a.x), Math.round(r0.a.y), Math.round(r0.b.x), Math.round(r0.b.y)]), q: w.shots.map(q => [Math.round(q.x), Math.round(q.y), Math.round(q.vx), Math.round(q.vy), q.by?.side ?? 0]) });
  }
  if (!outcome) outcome = h.alive ? 'timeout' : 'killed';
  const rec = { seed, arm, brain: brainKind, policy: policy0, health, outcome, alive: h.alive, exitT, stripT, taken: Math.round(h.taken ?? 0), firstHook, hooks, ropeSec: +ropeSec.toFixed(1), ropeStretch: +ropeStretch.toFixed(1), steer: steerN ? +(steerSum / steerN).toFixed(2) : null, baitThrown, baitTakenBy, switches, firstSwitch, lost: team.filter(s => !s.alive).length, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  if (FRAMES) fs.writeFileSync(`haul2/frames_${TAG}_${seed}_${arm}.json`, JSON.stringify({ frames, rocks: rocksList }));
  console.log(JSON.stringify(rec));
}
