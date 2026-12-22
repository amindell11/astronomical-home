// Round 18: matchmaker. Set Bastion on Shoal / Veil using only what they already want.
// node match18.mjs <n> <base> [arms]   TAG env picks output name. T env = seconds (150).
// Arms: sit, deckdinner, deckempty, blanketshoal, blanketshoalempty, blanketveil,
//       blanketveilempty, flaredeck, flareempty, borrowguard, borrowveil
import fs from 'node:fs';
import { createWorld, step, foes, dist, headingOf, aimYaw, wrap } from '../../petri/core.mjs';
import make, { variants } from '../brains/onesky.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'sit').split(',');
const T = +(process.env.T ?? 150), TAG = process.env.TAG ?? 'x', FRAMES = !!process.env.FRAMES;
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
const out = `${TAG}_${base}.jsonl`; if (fs.existsSync(out)) throw Error('exists ' + out); fs.writeFileSync(out, '');

const CB = { x: 71.5, y: -49.5 }, CS = { x: -71.5, y: -49.5 }, CV = { x: 0, y: 77 };
const HATCH = { x: 71.5, y: -39.5 };                       // middle hatch (bastion + (0,10))
const PILEEDGE = { x: -55, y: -49.5 };                     // 16 u east of pile centre, just outside r=10.5
const VEILEDGE = { x: 22, y: 38 };                         // inside Veil patch (44 u from its centre)
const AIM = { x: 15, y: 45 };
const ad = (p, dx, dy) => ({ x: p.x + dx, y: p.y + dy });

function stagesFor(arm, cargoKind) {
  const tow = cargoKind != null;
  const baseArm = { deckempty: 'deckdinner', blanketshoalempty: 'blanketshoal', blanketveilempty: 'blanketveil', flareempty: 'flaredeck', blanketshoaldull: 'blanketshoal', blanketveildull: 'blanketveil' }[arm] ?? arm;
  switch (baseArm) {
    case 'deckdinner': return [
      { t: 'go', p: { x: -60, y: -105 } }, { t: 'go', p: { x: 10, y: -100 } },
      { t: 'towto', p: HATCH, hg: ad(HATCH, 0, 9) },
      tow ? { t: 'letgo' } : { t: 'wait', s: 2 },
      { t: 'go', p: { x: 135, y: -105 } }, { t: 'dark' }];
    case 'blanketshoal': return [
      { t: 'go', p: { x: -40, y: -105 } }, { t: 'go', p: { x: 40, y: -95 } },
      { t: 'fetch' },
      { t: 'go', p: { x: 0, y: -95 } },
      { t: 'towto', p: PILEEDGE, hg: ad(PILEEDGE, -9, 0) },
      tow ? { t: 'letgo' } : { t: 'wait', s: 2 },
      { t: 'go', p: { x: -135, y: -105 } }, { t: 'dark' }];
    case 'blanketveil': return [
      { t: 'go', p: { x: -40, y: -105 } }, { t: 'go', p: { x: 40, y: -95 } },
      { t: 'fetch' },
      { t: 'towto', p: VEILEDGE, hg: ad(VEILEDGE, -6, 7) },
      tow ? { t: 'letgo' } : { t: 'wait', s: 2 },
      { t: 'go', p: { x: -95, y: 25 } }, { t: 'dark' }];
    case 'flaredeck': return [
      { t: 'go', p: { x: 0, y: -105 } }, { t: 'go', p: { x: 80, y: -100 } },
      { t: 'flare', n: arm === 'flaredeck' ? 2 : 0 }, { t: 'dark' }];
    case 'borrowguard': return [
      { t: 'go', p: { x: -40, y: -105 } }, { t: 'go', p: { x: 40, y: -95 } },
      { t: 'fetch' },
      { t: 'towto', p: ad(PILEEDGE, 10, 0), hg: ad(PILEEDGE, 1, 0) },
      { t: 'throw', p: CS },
      { t: 'go', p: { x: -135, y: -105 } }, { t: 'dark' }];
    case 'borrowveil': return [
      { t: 'go', p: { x: -70, y: 0 } },
      { t: 'fetch' },
      { t: 'towto', p: ad(HATCH, -10, 6), hg: ad(HATCH, -1, -1) },
      { t: 'throw', p: HATCH },
      { t: 'go', p: { x: 135, y: -105 } }, { t: 'dark' }];
    default: return [{ t: 'dark' }];
  }
}

for (let i = 0; i < n; i++) for (const arm of ARMS) {
  const seed = base + i;
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: variants[0].team, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft' });
  const b = make('yours', { sharp: true, newest: true }), h = w.hero;
  h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  b.act(w, foes(w));
  const S = b.S, ward = w.ships.find(s => s.ward), mine = S.mine[0];
  const crewOf = nm => S.crews.find(c => c.name === nm).team;
  let cargo = null, cargoKind = null;
  if (arm === 'deckdinner') { cargo = mine; cargoKind = 'mine'; }
  if (arm.endsWith('dull')) ward.ward = false; // the same hull, and Bastion don't care about it
  if (/^blanket(shoal|veil)(dull)?$/.test(arm)) { cargo = ward; cargoKind = 'ward'; }
  if (arm === 'borrowguard') cargoKind = 'guard';
  if (arm === 'borrowveil') cargoKind = 'veil';
  const stages = stagesFor(arm, cargoKind);
  let si = 0, stT = 0, cargoDone = false, hooked = null, flares = 0, flareNext = 0, landed = null, droppedAt = null;
  const pair = { bs: 0, sb: 0, bv: 0, vb: 0, sv: 0, vs: 0 }, first = {};
  let e0 = 0, deadT = null; const bill = {};
  let bExc = 0, sAtB = 999, vAtB = 999, frames = [];
  const goalPt = () => {
    const st = stages[si]; if (!st) return { x: h.x, y: h.y };
    if (st.t === 'fetch') return cargo ?? { x: (cargoKind === 'ward' || arm.includes('blanket')) ? ward.x : h.x, y: ward?.y ?? h.y };
    if (st.t === 'towto') return st.hg;
    if (st.t === 'go') return st.p;
    if (st.t === 'flare') return { x: 80, y: -100 };
    return st.p ?? { x: h.x, y: h.y };
  };
  const fly = late(worker((_, q) => {
    const st = stages[si];
    const back = cargo && !cargoDone && !b.rope && st && (st.t === 'go' || st.t === 'towto') && dist(cargo, q) > 14;
    return { ...(back ? { x: cargo.x, y: cargo.y } : goalPt()), stop: st?.t === 'towto' || st?.t === 'flare' };
  }, {}));
  const sideName = { 0: 'you', 1: 'veil', 2: 'wreck', 3: 'bastion', 4: 'shoal' };

  while (w.t < T) {
    const st = stages[si];
    if (h.alive) {
    // live cargo selection at fetch stage
    if (st?.t === 'fetch' && !cargo && (cargoKind === 'guard' || cargoKind === 'veil')) {
      const team = crewOf(cargoKind === 'guard' ? 'bastion' : 'veil').filter(s => s.alive);
      cargo = team.sort((a, z) => dist(a, h) - dist(z, h))[0] ?? null;
    }
    fly.act(w, h); h.cmd.fire = false;
    if (!st || st.t === 'dark' || arm === 'sit') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
    if (st?.t === 'flare') {
      h.cmd.thrust = 0; h.cmd.strafe = 0;
      const hd = headingOf(AIM.x - h.x, AIM.y - h.y);
      h.cmd.yaw = aimYaw(h, hd);
      if (st.n > flares && w.t >= flareNext && Math.abs(wrap(hd - h.yaw)) < 0.15) { S.shoo = true; flares++; flareNext = w.t + 3.5; }
    }
    // harpoon logic
    if (cargo && !cargoDone && w.tick % 5 === 0) {
      if (st?.t === 'throw') { if (b.rope) S.press = { x: cargo.x + (st.p.x - cargo.x) * 9, y: cargo.y + (st.p.y - cargo.y) * 9 }; }
      else if (st?.t !== 'letgo' && !b.rope && cargo.alive && dist(cargo, h) < 33 && w.t > .6)
        S.press = { x: cargo.x + cargo.vx * .25, y: cargo.y + cargo.vy * .25 };
    }
    if (b.rope && hooked == null) hooked = w.t;
    // stage advance
    if (st) {
      const age = w.t - stT; let done = false;
      if (st.t === 'go') done = dist(h, st.p) < 12 || age > 35;
      else if (st.t === 'fetch') done = (cargo ? !!b.rope : dist(h, ward) < 12) || age > 35;
      else if (st.t === 'towto') done = (cargo && !cargoDone ? dist(cargo, st.p) < 10 : dist(h, st.hg) < 9) || age > 35;
      else if (st.t === 'letgo') { cargoDone = true; done = !b.rope || age > 9; }
      else if (st.t === 'throw') { done = age > 1 && !b.rope || age > 6; if (done) cargoDone = true; }
      else if (st.t === 'wait') done = age > st.s;
      else if (st.t === 'flare') done = (st.n === 0 ? age > 8 : flares >= st.n && age > 1);
      if (done && st.t !== 'dark') {
        if ((st.t === 'letgo' || st.t === 'throw') && cargo) { landed = { x: Math.round(cargo.x), y: Math.round(cargo.y) }; droppedAt = +w.t.toFixed(1); }
        si++; stT = w.t;
      }
    }
    } // h.alive pilot logic
    b.act(w, foes(w)); step(w);
    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0]; if (e.e !== 'hit') continue;
      const a = w.ships.find(s => s.id === e.by), q = w.ships.find(s => s.id === e.id);
      if (q === h) { const z = a ? sideName[a.side] ?? 'wreck' : 'rock'; bill[z] = (bill[z] ?? 0) + e.dmg; if (!h.alive) deadT = w.t; continue; }
      if (!a || !q || a.side === q.side || a.side === 2 || q.side === 2 || a === h || a.side === 0) continue;
      const key = (a.side === 3 && q.side === 4) ? 'bs' : (a.side === 4 && q.side === 3) ? 'sb'
        : (a.side === 3 && q.side === 1) ? 'bv' : (a.side === 1 && q.side === 3) ? 'vb'
        : (a.side === 4 && q.side === 1) ? 'sv' : (a.side === 1 && q.side === 4) ? 'vs' : null;
      if (key) { pair[key]++; const pk = key[0] + key[1] === 'bs' || key === 'sb' ? 'BS' : (key === 'bv' || key === 'vb') ? 'BV' : 'SV'; first[pk] ??= +w.t.toFixed(1); }
    }
    for (const s of crewOf('bastion')) if (s.alive) bExc = Math.max(bExc, dist(s, CB));
    for (const s of crewOf('shoal')) if (s.alive) sAtB = Math.min(sAtB, dist(s, CB));
    for (const s of crewOf('veil')) if (s.alive) vAtB = Math.min(vAtB, dist(s, CB));
    if (FRAMES && w.tick % 25 === 0) frames.push({ t: +w.t.toFixed(1), h: [Math.round(h.x), Math.round(h.y), h.alive ? 1 : 0], s: w.ships.filter(s => s.side > 0).map(s => [s.side, Math.round(s.x), Math.round(s.y), s.alive ? 1 : 0, s.ward ? 1 : 0]) });
  }
  if (cargo && !landed) landed = { x: Math.round(cargo.x), y: Math.round(cargo.y) };
  const lost = {}; for (const c of S.crews) lost[c.name] = c.team.filter(s => !s.alive).length;
  const rec = { seed, arm, alive: h.alive, deadT: deadT ? +deadT.toFixed(1) : null, taken: Math.round(h.taken ?? 0), bill, hooked, flares, droppedAt, landed, wardEnd: { x: Math.round(ward.x), y: Math.round(ward.y) }, pair, first, lost, bExc: Math.round(bExc), sAtB: Math.round(sAtB), vAtB: Math.round(vAtB), stage: si, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  if (FRAMES) fs.writeFileSync(`match18/frames_${TAG}_${seed}_${arm}.json`, JSON.stringify(frames));
  console.log(JSON.stringify(rec));
}
