// Pied Piper: tow Bastion's ward on a grand tour through all three patches, then let go and burn away.
// node piper.mjs <n> <base> [arms=piper,piperdull,pipertoday]  TAG env = output. FRAMES=1 dumps frames.
// Wake = enemy ship within 40 u of the stolen hull. Release anchor = first tick the rope is actually gone after the release burn starts.
import fs from 'node:fs';
import { createWorld, step, foes, dist, clearLine, tether } from '../petri/core.mjs';
import make, { variants, setup } from '../lead/brains/onesky.mjs';
import { late, worker } from '../opus/r3/pilots.mjs';
import { wire } from '../astra/r6/crews.mjs';
import today from '../petri/brains/today.mjs';
import { webThrow } from '../astra/r4/trawl.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'piper,piperdull,pipertoday').split(',');
const T = +(process.env.T ?? 300), TAG = process.env.TAG ?? 'x', FRAMES = !!process.env.FRAMES;
fs.mkdirSync('piper', { recursive: true });
const out = `piper/${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const HOME = { bastion: { x: 71.5, y: -49.5 }, shoal: { x: -71.5, y: -49.5 }, veil: { x: 0, y: 77 } };
const TOUR = [{ x: 71.5, y: -80 }, { x: 0, y: -60 }, { x: -40, y: -49.5 }, { x: -100, y: 20 }, { x: 10, y: 35 }, { x: -10, y: 0 }];
const AWAY = { x: -175, y: -35 }, WAKE_R = 40;
const nearHome = p => Object.entries(HOME).sort((a, z) => dist(a[1], p) - dist(z[1], p))[0][0];

function makeToday(w) {
  const S = setup(w, { scrap: 'yours', sharp: true, newest: true });
  for (const c of S.crews) { if (c.name === 'shoal') c.brain = today('shoal'); if (c.name === 'veil') c.brain = today('veil'); }
  const sky = wire({ w, crews: S.crews, hatches: [{ x: 59.5, y: -49.5 }, { x: 71.5, y: -39.5 }, { x: 83.5, y: -49.5 }] }, 'today');
  let rope = null, rounds = 3, back = 0;
  const under = at => w.ships.filter(c => c.side > 0 && c.alive && dist(c, w.hero) < 35 && dist(c, at) < 6 && clearLine(w, w.hero, c)).sort((p, q) => dist(p, at) - dist(q, at))[0];
  return { S, get rope() { return rope; }, act(w2) { sky.act(); if (rope && !w2.tethers.includes(rope)) rope = null; if (rope && rope.b.side !== 2) { rope.b.cmd.thrust *= .5; rope.b.cmd.strafe *= .5; } const h = w2.hero; if (!h.alive) return; if (rounds < 3 && (back += .02) >= 6) { rounds++; back = 0; } const at = S.press; S.press = null; if (!at) return; if (rope) { const c = rope.b, v = webThrow(c, h, at); c.vx += v.x; c.vy += v.y; w2.tethers = w2.tethers.filter(q => q !== rope); rope = null; return; } if (!rounds) return; const c = under(at); rounds--; if (c) rope = tether(w2, h, c); } };
}

for (let i = 0; i < n; i++) for (const arm of ARMS) {
  const seed = base + i;
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: variants[0].team, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const b = arm === 'pipertoday' ? makeToday(w) : make('yours', { sharp: true, newest: true });
  const h = w.hero; h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  if (arm !== 'pipertoday') b.act(w, foes(w));
  const S = b.S, ward = w.ships.find(s => s.ward);
  if (arm === 'piperdull') ward.ward = false;
  const crewOf = nm => S.crews.find(c => c.name === nm).team;
  const stages = [{ t: 'go', p: { x: -40, y: -105 } }, { t: 'go', p: { x: 40, y: -95 } }, { t: 'fetch' }];
  let prev = { x: 71.5, y: -49.5 };
  for (const p of TOUR) { const L = Math.hypot(p.x - prev.x, p.y - prev.y) || 1; stages.push({ t: 'towto', p, hg: { x: p.x + (p.x - prev.x) / L * 9, y: p.y + (p.y - prev.y) / L * 9 } }); prev = p; }
  stages.push({ t: 'release' }, { t: 'dark' });
  let si = 0, stT = 0, cargoDone = false, hooked = null, releaseT = null, wakeAtRelease = null;
  const follow = {}; // +5/+10/+20 snapshots
  let e0 = 0, deadT = null; const bill = {};
  let maxTail = 0, tMaxTail = null, tailSec = 0, stretch6 = 0, stretch9 = 0, cur6 = 0, cur9 = 0;
  const perShip = new Map(); // id -> {crew, sec, joinT, joinPlace, leaveT, leavePlace, inNow}
  const crewOfShip = s => s.side === 1 ? 'veil' : s.side === 3 ? 'bastion' : s.side === 4 ? 'shoal' : 'other';
  let frames = [];
  const goalPt = () => { const st = stages[si]; if (!st) return { x: h.x, y: h.y }; if (st.t === 'fetch') return { x: ward.x, y: ward.y }; if (st.t === 'towto') return st.hg; if (st.t === 'release') return AWAY; return st.p ?? { x: h.x, y: h.y }; };
  const fly = late(worker((_, q) => { const st = stages[si]; const back = !cargoDone && !b.rope && st && (st.t === 'go' || st.t === 'towto') && dist(ward, q) > 14; return { ...(back ? { x: ward.x, y: ward.y } : goalPt()), stop: st?.t === 'towto' }; }, {}));
  const sideName = { 0: 'you', 1: 'veil', 2: 'wreck', 3: 'bastion', 4: 'shoal' };

  while (w.t < T && h.alive && !(releaseT != null && w.t > releaseT + 25)) {
    const st = stages[si];
    if (h.alive) {
      fly.act(w, h); h.cmd.fire = false;
      if (!st || st.t === 'dark') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
      if (!cargoDone && w.tick % 5 === 0 && st?.t !== 'release' && !b.rope && ward.alive && dist(ward, h) < 33 && w.t > .6)
        S.press = { x: ward.x + ward.vx * .25, y: ward.y + ward.vy * .25 };
      if (b.rope && hooked == null) hooked = w.t;
      if (st) {
        const age = w.t - stT; let done = false;
        if (st.t === 'go') done = dist(h, st.p) < 12 || age > 35;
        else if (st.t === 'fetch') done = !!b.rope || age > 35;
        else if (st.t === 'towto') done = dist(ward, st.p) < 14 || age > 32;
        else if (st.t === 'release') { cargoDone = true; done = age > 30; }
        if (done && st.t !== 'dark') { si++; stT = w.t; }
      }
    }
    if (stages[si]?.t === 'release' || stages[si]?.t === 'dark') {
      if (releaseT == null && !b.rope && hooked != null) {
        releaseT = +w.t.toFixed(1);
        wakeAtRelease = w.ships.filter(s => s.alive && s !== h && [1, 3, 4].includes(s.side) && dist(s, h) <= 70).map(s => s.id);
      }
    }
    b.act(w, foes(w)); step(w);
    for (; e0 < w.events.length; e0++) { const e = w.events[e0]; if (e.e !== 'hit') continue; const a = w.ships.find(s => s.id === e.by), q = w.ships.find(s => s.id === e.id); if (q === h) { const z = a ? sideName[a.side] ?? 'wreck' : 'rock'; bill[z] = (bill[z] ?? 0) + e.dmg; if (!h.alive) deadT = w.t; } }
    if (releaseT == null && hooked != null && dist(ward, HOME.bastion) > 45 && w.tick % 5 === 0) {
      let tail = 0;
      for (const s of w.ships) {
        if (s === h || ![1, 3, 4].includes(s.side)) continue;
        let P = perShip.get(s.id); if (!P) perShip.set(s.id, P = { crew: crewOfShip(s), sec: 0, joinT: null, joinPlace: null, leaveT: null, leavePlace: null, inNow: false });
        const inn = s.alive && dist(s, ward) <= WAKE_R;
        if (inn) { tail++; P.sec += .1; if (!P.inNow && P.joinT == null) { P.joinT = +w.t.toFixed(1); P.joinPlace = nearHome(ward); } }
        else if (P.inNow) { P.leaveT = +w.t.toFixed(1); P.leavePlace = nearHome(ward); }
        P.inNow = inn;
      }
      tailSec += tail * .1;
      if (tail > maxTail) { maxTail = tail; tMaxTail = +w.t.toFixed(1); }
      cur6 = tail >= 6 ? cur6 + .1 : 0; stretch6 = Math.max(stretch6, cur6);
      cur9 = tail >= 9 ? cur9 + .1 : 0; stretch9 = Math.max(stretch9, cur9);
    }
    if (releaseT != null) for (const dt of [5, 10, 20]) {
      const k = 'p' + dt;
      if (follow[k] == null && w.t >= releaseT + dt) {
        let hull = 0, you = 0, neither = 0, gone = 0; const byCrew = {};
        for (const id of wakeAtRelease ?? []) { const s = w.ships.find(q => q.id === id); const cn = s ? crewOfShip(s) : 'gone'; byCrew[cn] ??= { hull: 0, you: 0, gone: 0 }; if (!s?.alive) { gone++; byCrew[cn].gone++; continue; } const dh = dist(s, ward), dy = dist(s, h); if (dh <= dy) { hull++; byCrew[cn].hull++; } else { you++; byCrew[cn].you++; } }
        follow[k] = { hull, you, neither, gone, byCrew, heroHullGap: Math.round(dist(h, ward)) };
      }
    }
    if (FRAMES && w.tick % 25 === 0) frames.push({ t: +w.t.toFixed(1), h: [Math.round(h.x), Math.round(h.y), h.alive ? 1 : 0, +h.yaw.toFixed(2)], s: w.ships.filter(s => s.side > 0).map(s => [s.side, Math.round(s.x), Math.round(s.y), s.alive ? 1 : 0, s.ward ? 1 : 0, +s.yaw.toFixed(2)]), r: w.tethers.map(r0 => [Math.round(r0.a.x), Math.round(r0.a.y), Math.round(r0.b.x), Math.round(r0.b.y)]), g: w.shots.map(q => [Math.round(q.x), Math.round(q.y)]) });
  }
  const perCrew = {};
  for (const P of perShip.values()) { perCrew[P.crew] ??= { sec: 0, ships: 0, joins: [] }; perCrew[P.crew].sec = +(perCrew[P.crew].sec + P.sec).toFixed(1); if (P.sec > 0) perCrew[P.crew].ships++; if (P.joinT != null) perCrew[P.crew].joins.push([P.joinT, P.joinPlace, P.leaveT, P.leavePlace, +P.sec.toFixed(1)]); }
  const lost = {}; for (const c of S.crews) lost[c.name] = c.team.filter(s => !s.alive).length;
  const rec = { seed, arm, alive: h.alive, deadT: deadT ? +deadT.toFixed(1) : null, taken: Math.round(h.taken ?? 0), bill, hooked, releaseT, wakeAtRelease: (wakeAtRelease ?? []).length, follow, maxTail, tMaxTail, tailSec: +tailSec.toFixed(1), stretch6: +stretch6.toFixed(1), stretch9: +stretch9.toFixed(1), perCrew, lost, stage: si, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  if (FRAMES) fs.writeFileSync(`piper/frames_${TAG}_${seed}_${arm}.json`, JSON.stringify(frames));
  console.log(JSON.stringify(rec));
}
