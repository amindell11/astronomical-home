// Round 19: what is a war good for? The rings job, with and without a blanket-to-Veil war first.
// node job19.mjs <n> <base> [arms]   TAG env = output name. HANDS env = best10,typical. T env = cap seconds (300).
import fs from 'node:fs';
import { createWorld, step, foes, dist } from '../../petri/core.mjs';
import make, { variants } from '../brains/onesky.mjs';
import { late, worker } from '../../opus/r3/pilots.mjs';
import { human } from '../../opus/r4/human.mjs';

const [n, base] = process.argv.slice(2, 4).map(Number);
const ARMS = (process.argv[4] ?? 'job,warfirst,tripwait').split(',');
const HANDS = (process.env.HANDS ?? 'best10,typical').split(',');
const T = +(process.env.T ?? 300), TAG = process.env.TAG ?? 'x';
import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}
const out = `${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');
const VEILEDGE = { x: 22, y: 38 }, HIDE = { x: -95, y: 25 }, HOME = { bastion: { x: 71.5, y: -49.5 }, shoal: { x: -71.5, y: -49.5 }, veil: { x: 0, y: 77 } };

for (let i = 0; i < n; i++) for (const hands of HANDS) for (const arm of ARMS) {
  const seed = base + i;
  const w = createWorld({ seed, density: .4, heroGun: 'Lasers', team: variants[0].team, bump: 'game', heals: 'all', wrecks: 'soft', friends: 'game' });
  const b = make('yours', { sharp: true }), h = w.hero;
  h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
  b.act(w, foes(w));
  const S = b.S, ward = w.ships.find(s => s.ward);
  const dark = arm.startsWith('dark'), glide = arm.startsWith('glide'), tow = ['warfirst', 'dark', 'darkdull', 'glide', 'glidedull'].includes(arm); if (arm.endsWith('dull')) ward.ward = false;
  const stages = arm === 'job'
    ? [{ t: 'go', p: { x: -120, y: 30 } }, { t: 'rings' }, { t: 'out' }]
    : [{ t: 'go', p: { x: -40, y: -105 } }, { t: 'go', p: { x: 40, y: -95 } }, { t: 'fetch' },
       { t: 'towto', p: VEILEDGE, hg: { x: VEILEDGE.x - 6, y: VEILEDGE.y + 7 } },
       tow ? { t: 'letgo' } : { t: 'wait', s: 2 }, ...(dark ? [] : [{ t: 'go', p: HIDE }]), { t: 'hide' }, { t: 'rings' }, { t: 'out' }];
  // glide: tow past the edge of the patch without stopping, throw the hull in, engine off, drift on west.
  if (glide) stages.splice(3, stages.length - 3, { t: 'go', p: { x: 66, y: 14 } }, { t: 'pass', p: { x: 24, y: 24 } }, { t: 'throw', p: { x: 0, y: 77 } }, { t: 'hide' }, { t: 'rings' }, { t: 'out' });
  let si = 0, stT = 0, cargoDone = false, droppedAt = null, lastBV = null;
  if (stages[0]?.t === 'rings') { /* stamped in-loop on first tick */ }
  const pair = { bv: 0, vb: 0 }; let e0 = 0, hits = 0, ringsAt = null, takenAtRings = null;
  const ringTaken = {}; let prevTakenMark = null, doneT = null, passPt = null, passSide = 1, atRings = null;
  let atJob = null; const left = () => Object.fromEntries(S.crews.map(c => [c.name, [c.team.filter(s => s.alive).length, c.team.filter(s => s.alive && Math.hypot(s.x, s.y - 77) < 55).length]]));
  const doneRings = () => S.rings.filter(r => r.got >= 3).length;
  const veilDone = () => (S.rings.find(r => r.n === 'veil')?.got ?? 0) >= 3;
  const goalPt = () => {
    const st = stages[si]; if (!st) return { x: h.x, y: h.y };
    if (st.t === 'fetch') return { x: ward.x, y: ward.y };
    if (st.t === 'towto') return st.hg; if (st.t === 'pass') return { x: -60, y: 26 };
    if (st.t === 'rings') { const r = S.rings.find(r => r.n === 'veil'); if (!r || r.got >= 3) return { x: h.x, y: h.y }; if (dist(h, passPt ?? r) < 5 || passPt == null) passPt = { x: r.x + (passSide = -passSide) * 15, y: r.y }; return passPt; }
    if (st.t === 'out') { const L = Math.hypot(h.x, h.y) || 1; return { x: h.x / L * 195, y: h.y / L * 195 }; }
    return st.p ?? { x: h.x, y: h.y };
  };
  const goalFn = (_, q) => {
    const st = stages[si];
    const back = tow && !cargoDone && !b.rope && st && (st.t === 'go' || st.t === 'towto' || (st.t === 'pass' && h.x > 40)) && dist(ward, q) > 14;
    return { ...(back ? { x: ward.x, y: ward.y } : goalPt()), stop: st?.t === 'towto' };
  };
  const flyTravel = late(worker(goalFn, {})), flyJob = late(human(worker(goalFn, { hush: 6, arms: true }), hands));
  const fly = { act(w2, h2) { const st = stages[si]; ((st?.t === 'rings' || st?.t === 'out') ? flyJob : flyTravel).act(w2, h2); } };
  // worker/human aim at foes() (side 1). Point them at the nearest crew by swapping sides for the pilot tick only (lead's clear2 trick).
  const origSide = new Map(S.crews.map(c => [c.name, c.team[0]?.side]));
  function gunned() {
    let bc = null, bd = 60;
    for (const c of S.crews) for (const s of c.team) if (s.alive) { const d = dist(s, h); if (d < bd) { bd = d; bc = c; } }
    if (!bc || bc.name === 'veil') { fly.act(w, h); return; }
    const vc = S.crews.find(c => c.name === 'veil');
    for (const s of vc.team) s.side = 9;
    for (const s of bc.team) s.side = 1;
    try { fly.act(w, h); } finally { for (const s of vc.team) s.side = origSide.get('veil'); for (const s of bc.team) s.side = origSide.get(bc.name); }
  }

  while (w.t < T && h.alive && doneT == null) {
    const st = stages[si];
    if (st?.t === 'rings' && ringsAt == null) { ringsAt = +w.t.toFixed(1); atJob = left(); takenAtRings = Math.round(h.taken ?? 0); prevTakenMark = takenAtRings; }
    gunned();
    if (!st || st.t === 'hide' || st.t === 'throw') h.cmd = { thrust: 0, strafe: 0, yaw: h.cmd.yaw, fire: false };
    if (st && st.t !== 'rings' && st.t !== 'out') h.cmd.fire = false; // the tow is flown unarmed, as in round 18; the gun is for the job itself
    if (tow && !cargoDone && w.tick % 5 === 0 && st?.t !== 'letgo' && st?.t !== 'throw' && !b.rope && ward.alive && dist(ward, h) < 33 && w.t > .6)
      S.press = { x: ward.x + ward.vx * .25, y: ward.y + ward.vy * .25 };
    if (st) {
      const age = w.t - stT; let done = false;
      if (st.t === 'go') done = dist(h, st.p) < 12 || age > 35;
      else if (st.t === 'fetch') done = (tow ? !!b.rope : dist(h, ward) < 12) || age > 35;
      else if (st.t === 'towto') done = (tow && !cargoDone ? dist(ward, st.p) < 10 : dist(h, st.hg) < 9) || age > 35;
      else if (st.t === 'pass') done = h.x < st.p.x || age > 25;
      else if (st.t === 'throw') { cargoDone = true; if (b.rope && w.tick % 5 === 0) S.press = st.p; done = !b.rope || age > 1.5; }
      else if (st.t === 'letgo') { cargoDone = true; done = !b.rope || age > 9; }
      else if (st.t === 'wait') done = age > st.s;
      else if (st.t === 'hide') done = droppedAt != null && ((lastBV != null && w.t > lastBV + 6 && w.t > droppedAt + 8) || w.t > droppedAt + 25) || age > 40;
      else if (st.t === 'rings') done = veilDone();
      if (done && st.t !== 'out') {
        if (st.t === 'letgo' || st.t === 'wait' || st.t === 'throw') droppedAt = +w.t.toFixed(1);
        si++; stT = w.t;
        if (stages[si]?.t === 'rings' && ringsAt == null) { ringsAt = +w.t.toFixed(1); atJob = left(); takenAtRings = Math.round(h.taken ?? 0); prevTakenMark = takenAtRings; }
      }
    }
    for (const r of S.rings) if (r.got >= 3 && ringTaken[r.n] == null && prevTakenMark != null) { ringTaken[r.n] = Math.round((h.taken ?? 0) - prevTakenMark); prevTakenMark = Math.round(h.taken ?? 0); }
    if (veilDone() && Math.hypot(h.x, h.y) > 175) doneT = +w.t.toFixed(1);
    b.act(w, foes(w)); step(w);
    for (; e0 < w.events.length; e0++) {
      const e = w.events[e0]; if (e.e !== 'hit') continue;
      const a = w.ships.find(s => s.id === e.by), q = w.ships.find(s => s.id === e.id);
      if (!a || !q) continue;
      if (a === h) { hits++; continue; }
      if (a.side === 3 && q.side === 1) { pair.bv++; lastBV = w.t; }
      if (a.side === 1 && q.side === 3) { pair.vb++; lastBV = w.t; }
    }
  }
  const lost = {}; for (const c of S.crews) lost[c.name] = c.team.filter(s => !s.alive).length;
  const rec = { seed, hands, arm, ok: doneT != null, doneT, alive: h.alive, rings: doneRings(), ringGot: Object.fromEntries(S.rings.map(r => [r.n, +r.got.toFixed(1)])), taken: Math.round(h.taken ?? 0), takenAtRings, ringTaken, hits, warBV: pair.bv > 0 && pair.vb > 0, pairBV: pair, droppedAt, ringsAt, atJob, stage: stages[si]?.t, lost, t: +w.t.toFixed(1) };
  fs.appendFileSync(out, JSON.stringify(rec) + '\n');
  console.log(JSON.stringify(rec));
}
