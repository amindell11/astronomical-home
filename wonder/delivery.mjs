// The opposite of stealing: bring them the thing they want.
// Shoal: deliver a wreck into the pile, leave empty-handed; stealback pays one and takes another.
// Bastion: park a wreck on the middle hatch (the roofer), settle, then cross the deck behind it.
// node delivery.mjs <n> <base> [arms]  TAG env output. FRAMES=1 dumps camera frames.
import fs from 'node:fs';
import { createWorld, step, foes, dist, rng, makeShip, headingOf, rocksNear, clearLine, tether } from '../petri/core.mjs';
import { late, worker } from '../opus/r3/pilots.mjs';
import bastionBrain from '../astra/r4/shared.mjs';
import fairShoal from '../lead/shoal_blame.mjs';
import today from '../petri/brains/today.mjs';
import { webThrow } from '../astra/r4/trawl.mjs';
import { camera } from '../opus/r4/screen.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'shoal-deliver,shoal-deliver-dull,shoal-empty,shoal-today,shoal-stealback,shoal-steal,bastion-gift,bastion-giftoff,bastion-empty,bastion-today').split(',');
const T = +(process.env.T ?? 240), TAG = process.env.TAG ?? 'x', FRAMES = !!process.env.FRAMES;
fs.mkdirSync('delivery', { recursive: true });
const out = `delivery/${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const H = { x: 0, y: -40 }, MIDHATCH = { x: 0, y: -30 }, HATCHES = [{ x: -12, y: -40 }, MIDHATCH, { x: 12, y: -40 }];

for (let i = 0; i < n; i++) for (const arm of ARMS) {
  const seed = base + i;
  const faction = arm.startsWith('shoal') ? 'shoal' : 'bastion';
  const kind = arm.includes('today') ? 'today' : arm.includes('dull') ? 'dull' : 'new';
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: { faction, minions: 3, rivals: 1 }, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const h = w.hero, r = rng(seed * 3461 + 933), team = foes(w);
  w.hullsStopShots = true; w.goesOn = true; w.briefing = { ...w.briefing, t: -1e4 };
  const free = (s, g = 2) => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + g); s.y = k.y + (s.y - k.y) / L * (k.r + g); } return s; };
  team.forEach((s, j) => { const a = j * 1.7 + r(), R = 12 + r() * 8; s.x = H.x + Math.cos(a) * R; s.y = H.y + Math.sin(a) * R; s.yaw = headingOf(-Math.cos(a), -Math.sin(a)); s.known = null; s.seen.length = 0; free(s); });
  const mkWreck = (x, y, ward = false) => { const s = makeShip(w, w.ships.length, 2, 'salvage', 'Vanguard', 'Lasers', x, y, r() * 6.283); s.d = { ...s.d, hull: 1e6, shield: 0, regenRate: 0 }; s.hull = 1e6; s.shield = 0; s.ward = ward; s.loose = s.fixture = true; free(s); w.ships.push(s); return s; };
  const gift = mkWreck(10, -88), theirs = faction === 'shoal' ? mkWreck(H.x + 14, H.y) : mkWreck(H.x - 6, H.y + 4, true);
  h.x = 0; h.y = -95; h.vx = h.vy = 0; h.yaw = 0; free(h, 4);
  const brain = kind === 'today' ? today(faction)
    : faction === 'bastion' ? bastionBrain({ hatches: HATCHES })
    : fairShoal({ pile: { ...H, r: 10.5 }, hulls: kind === 'dull' ? [] : [theirs, gift], allowBank: false });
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
  const OUTN = { x: 0, y: 85 };
  let stages, cargoOf;
  if (faction === 'shoal') {
    const deliverStages = [{ t: 'fetch', c: 'gift' }, { t: 'towto', c: 'gift', p: { ...H }, hg: { x: H.x, y: H.y + 9 } }, { t: 'letgo' }];
    if (arm === 'shoal-steal') stages = [{ t: 'go', p: { x: 0, y: -55 } }, { t: 'fetch', c: 'theirs' }, { t: 'towto', c: 'theirs', p: OUTN, hg: { x: OUTN.x, y: OUTN.y + 9 }, steal: true }, { t: 'dark' }];
    else if (arm === 'shoal-stealback') stages = [...deliverStages, { t: 'go', p: { x: 0, y: -5 } }, { t: 'waitdrop', s: 10 }, { t: 'fetch', c: 'theirs' }, { t: 'towto', c: 'theirs', p: OUTN, hg: { x: OUTN.x, y: OUTN.y + 9 }, steal: true }, { t: 'dark' }];
    else if (arm === 'shoal-empty') stages = [{ t: 'go', p: { x: 0, y: -60 } }, { t: 'go', p: { x: H.x, y: H.y + 9 } }, { t: 'wait', s: 2 }, { t: 'go', p: OUTN }, { t: 'dark' }];
    else stages = [...deliverStages, { t: 'go', p: OUTN }, { t: 'dark' }];
  } else {
    const PARK = arm === 'bastion-giftoff' ? { x: 45, y: -30 } : MIDHATCH;
    stages = arm === 'bastion-empty'
      ? [{ t: 'go', p: { x: PARK.x, y: PARK.y + 9 } }, { t: 'wait', s: 2 }, { t: 'go', p: { x: 0, y: -85 } }, { t: 'settle', s: 6 }, { t: 'cross' }, { t: 'dark' }]
      : [{ t: 'fetch', c: 'gift' }, { t: 'towto', c: 'gift', p: PARK, hg: { x: PARK.x, y: PARK.y + 9 } }, { t: 'letgo' }, { t: 'go', p: { x: 0, y: -85 } }, { t: 'settle', s: 6 }, { t: 'cross' }, { t: 'dark' }];
    stages.park = PARK;
  }
  cargoOf = st => st?.c === 'theirs' ? theirs : gift;
  let si = 0, stT = 0, cargoDone = false;
  const marks = {}; // stage-name -> {t, taken} at completion
  const snapTaken = {};
  let e0 = 0, exitT = null, crossT = null, firstCrewTetherGift = null, giftInPileAt = {};
  let settleCensus = null, stealWakeSec = 0, stealWakeMax = 0;
  const cam = FRAMES ? camera() : null, frames = [];
  const goalPt = () => { const st = stages[si]; if (!st) return { x: h.x, y: h.y }; if (st.t === 'fetch') { const c = cargoOf(st); return { x: c.x, y: c.y }; } if (st.t === 'towto') return st.hg; if (st.t === 'letgo') { const nx = stages[si + 1]; return nx?.p ?? nx?.hg ?? { x: h.x, y: h.y }; } if (st.t === 'cross') return { x: 0, y: 55 }; return st.p ?? { x: h.x, y: h.y }; };
  const fly = late(worker((_, q) => { const st = stages[si]; const c = st?.c ? cargoOf(st) : null; const back2 = c && !cargoDone && !rope && (st.t === 'towto') && dist(c, q) > 14; return { ...(back2 ? { x: c.x, y: c.y } : goalPt()), stop: st?.t === 'towto' }; }, {}));
  const stageKey = st => st.t + (st.c ? ':' + st.c : '') + (st.steal ? ':steal' : '');

  while (w.t < T && h.alive) {
    const st = stages[si];
    fly.act(w, h); h.cmd.fire = false;
    if (!st || st.t === 'dark' || st.t === 'settle') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
    const cNow = st?.c ? cargoOf(st) : null;
    if (cNow && !cargoDone && w.tick % 5 === 0 && st.t !== 'letgo' && !rope && dist(cNow, h) < 33 && w.t > .6)
      press.at = { x: cNow.x + cNow.vx * .25, y: cNow.y + cNow.vy * .25 };
    if (st?.t === 'letgo' && rope && w.tick % 5 === 0) { const tgt = faction === 'shoal' ? H : (stages.park ?? MIDHATCH); const c = rope.b; press.at = { x: c.x + (tgt.x - c.x) * 9, y: c.y + (tgt.y - c.y) * 9 }; }
    if (st) {
      const age = w.t - stT; let done = false;
      if (st.t === 'go') done = dist(h, st.p) < 10 || age > 35;
      else if (st.t === 'fetch') done = !!rope || age > 35;
      else if (st.t === 'towto') done = dist(cargoOf(st), st.p) < 16 || age > (st.steal ? 60 : 40);
      else if (st.t === 'letgo') { cargoDone = true; done = !rope || age > 9; }
      else if (st.t === 'wait' || st.t === 'settle') done = age > st.s;
      else if (st.t === 'waitdrop') done = marks['letgo'] && w.t > marks['letgo'].t + st.s;
      else if (st.t === 'cross') done = h.y > 50 || age > 40;
      if (done && st.t !== 'dark') {
        marks[si + ':' + stageKey(st)] = { t: +w.t.toFixed(1), taken: Math.round(h.taken ?? 0) };
        if (st.t === 'letgo') marks['letgo'] = marks[si + ':' + stageKey(st)];
        if (st.t === 'letgo') cargoDone = false; // stealback may hook again
        if (stages[si + 1]?.t === 'settle' || st.t === 'settle') { /* census below */ }
        si++; stT = w.t;
        if (stages[si]?.t === 'cross') { crossT = +w.t.toFixed(1); snapTaken.crossStart = Math.round(h.taken ?? 0); }
      }
    }
    if (faction === 'bastion' && stages[si]?.t === 'settle' && !settleCensus && w.t - stT > (stages[si].s - .1)) {
      settleCensus = { perHatch: HATCHES.map(p => team.filter(s => s.alive && dist(s, p) <= 10).length), nearestGuard: HATCHES.map(p => Math.round(Math.min(999, ...team.filter(s => s.alive).map(s => dist(s, p))))), giftDrift: Math.round(dist(gift, stages.park ?? MIDHATCH)), giftPos: { x: Math.round(gift.x), y: Math.round(gift.y) } };
    }
    harpoon(); brain.act(w, foes(w));
    if (rope && rope.b.side !== 2) { rope.b.cmd.thrust *= .5; rope.b.cmd.strafe *= .5; }
    step(w);
    if (cam) cam.look(h, foes(w));
    if (firstCrewTetherGift == null && w.tethers.some(r0 => r0.b === gift && r0.a !== h)) firstCrewTetherGift = +w.t.toFixed(1);
    if (stages[si]?.steal || (stages[si]?.t === 'towto' && stages[si].steal)) { /* wake counted below */ }
    if (w.tick % 5 === 0 && stages[si]?.steal) { const k = team.filter(s => s.alive && dist(s, theirs) <= 40).length; stealWakeSec += k * .1; stealWakeMax = Math.max(stealWakeMax, k); }
    for (const dt of [10, 20]) if (marks['letgo'] && giftInPileAt['p' + dt] == null && w.t >= marks['letgo'].t + dt)
      giftInPileAt['p' + dt] = { inPile: dist(gift, H) <= 10.5, giftHome: Math.round(dist(gift, H)), nearGift: team.filter(s => s.alive && dist(s, gift) <= 25).length };
    if (exitT == null && ((faction === 'shoal' && h.y > 80) || (faction === 'bastion' && crossT != null && h.y > 50))) exitT = +w.t.toFixed(1);
    if (FRAMES && w.tick % 10 === 0) frames.push({ t: +w.t.toFixed(1), cam: { x: +cam.x.toFixed(1), y: +cam.y.toFixed(1), half: +cam.half.toFixed(1), wide: +cam.wide.toFixed(1) }, h: [Math.round(h.x), Math.round(h.y), h.alive ? 1 : 0, +h.yaw.toFixed(2)], s: w.ships.filter(s => s.side > 0).map(s => [s.side, Math.round(s.x), Math.round(s.y), s.alive ? 1 : 0, s.ward ? 1 : 0, +s.yaw.toFixed(2)]), r: w.tethers.map(r0 => [Math.round(r0.a.x), Math.round(r0.a.y), Math.round(r0.b.x), Math.round(r0.b.y)]), g: w.shots.map(q => [Math.round(q.x), Math.round(q.y)]) });
    if (exitT != null && w.t > exitT + 2 && (!marks['letgo'] || giftInPileAt['p20'] != null)) break;
    if (si >= stages.length && (!marks['letgo'] || giftInPileAt['p20'] != null || !h.alive)) break;
  }
  const phaseTaken = {}; let prevK = 0;
  stages.forEach((st, j) => { const m = marks[j + ':' + stageKey(st)]; if (m) { phaseTaken[j + ':' + stageKey(st)] = m.taken - prevK; prevK = m.taken; } });
  const rec = { seed, arm, faction, kind, alive: h.alive, exitT, taken: Math.round(h.taken ?? 0), marks, phaseTaken, crossTaken: crossT != null ? Math.round((h.taken ?? 0) - (snapTaken.crossStart ?? 0)) : null, firstCrewTetherGift, giftInPileAt, giftEnd: { x: Math.round(gift.x), y: Math.round(gift.y), home: Math.round(dist(gift, H)) }, theirsEnd: { x: Math.round(theirs.x), y: Math.round(theirs.y), home: Math.round(dist(theirs, H)) }, settleCensus, stealWakeSec: +stealWakeSec.toFixed(1), stealWakeMax, lost: team.filter(s => !s.alive).length, stage: si, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  if (FRAMES) fs.writeFileSync(`delivery/frames_${TAG}_${seed}_${arm}.json`, JSON.stringify(frames));
  console.log(JSON.stringify(rec));
}
