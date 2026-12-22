// Veil with neighbours-you've-got-used-to (wonder round 17 copy of opus/brains/veil.mjs; original untouched).
// One addition: habituation inside note(). Each track, and each behaviour key (speed band x heading octant x towing),
// grows a habit while watched doing the same thing; unexplained motion is scaled down by both habits.
// A deviation large against the track's own typical deviation, or firing a shot, breaks the habit.
// Habits are forgotten over ~a minute unseen. calm/memory/stale defaults unchanged from Opus's.
// Veil: they watch whatever isn't drifting.
// The network keeps a picture of its patch. A thing it isn't looking at is expected to drift on like a rock. For everything it asks one question: how many metres out could my picture of this be in two seconds, if nobody looks?
// A rock, a wreck, a ship with its engines off: next to nothing. An engine burning, a hard turn, a shot: a lot. Each ship goes and looks at whatever is worst and least looked at by its friends, best from an angle nobody has.
// That number is the whole mind. It picks what the nose points at, how hard they fly, whether the gun is worth firing, and where the next squad comes down. There is no alert state: a patrol is what it looks like when nothing is surprising.
import today from '../petri/brains/today.mjs';
import { makePlanner, makeShip, safety, rocksNear, perceive, headingOf, gunner, aimYaw, wrap, clearLine, clamp, dist, foes, rng, FACTIONS } from '../petri/core.mjs';
export const DRAG = 0.3, AHEAD = 2, MEMORY = 2, WORST = 60, CONE = Math.PI / 3, FAR = 70;
const near = (r, R = 24) => 1 / (1 + (r / R) ** 2), SHADOW = 11, CROWD = [1, 0.6, 0.3, 0.12, 0.05];
export const inCone = (s, p, close = 10) => { const d = Math.hypot(p.x - s.x, p.y - s.y); return d < close || (d < FAR && Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw)) < CONE); };
const drift = (k, a) => { const f = (1 - Math.exp(-DRAG * a)) / DRAG; return { x: k.x + k.vx * f, y: k.y + k.vy * f, vx: k.vx * Math.exp(-DRAG * a), vy: k.vy * Math.exp(-DRAG * a) }; };
/** memory: seconds an oddity takes to fade. calm: metres of doubt below which a thing isn't worth a shot. deaf: things that never count as odd, for controls ('wreck', 'flare', 'ship', 'you', 'shots'). patch: radius they look after. stale: metres a second an unwatched place gets worse. */
export function crew(arg = 'veil', { calm = 4, memory = MEMORY, deaf = [], patch = 52, stale = 1, centre = { x: 0, y: 0 }, habitTau = 8, habitMax = .92, habitKeyMax = .8, habitForget = 60, habit = true } = {}) {
  const minds = new Map(), places = [], things = new Map(), net = { places, things, you: null, ghosts: [], looks: new Map(), eyes: 0, habits: new Map() }; let ready = false, shotId = 0, ev = 0, rnd = null;
  const bkey = (k, tow) => `${Math.hypot(k.vx, k.vy) < 8 ? 0 : Math.hypot(k.vx, k.vy) < 20 ? 1 : 2}|${tow ? 1 : 0}`; // behaviour = how fast + towing-or-not; heading is the road's business, not the behaviour's
  const mind = s => { let m = minds.get(s.id); if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44 }), out: { thrust: 0, strafe: 0 }, path: null, on: null }); return m; };
  const jolt = (T, dv) => { T.odd = Math.min(WORST / (AHEAD * AHEAD / 2), T.odd + dv / memory); };
  /** Folds a sighting into a track. What drifting doesn't explain is what makes a thing odd. */
  const note = (T, k, quiet, tow = false) => { const L = T.k, a = L ? k.t - L.t : 9; T.hab ??= 0;
    if (L && a > 0.05) { const d = drift(L, a); const raw = a < 0.35 ? Math.max(0, Math.hypot(k.vx - d.vx, k.vy - d.vy) - 0.05) : Math.min(40, 2 * Math.hypot(k.x - d.x, k.y - d.y) / a);
      if (!quiet) { if (!habit) jolt(T, raw); else {
        if (T.typ == null) T.typ = raw;
        const bk = bkey(k, tow); let B = net.habits.get(bk); if (!B) { B = { hab: 0, typ: raw, t: k.t }; net.habits.set(bk, B); }
        if (raw > 6 + 3 * T.typ) T.hab *= Math.exp(-raw / 10);
        if (raw > 6 + 3 * B.typ) B.hab *= Math.exp(-raw / 10);
        // What this ship (and this behaviour generally) usually does is explained, not odd: subtract the usual, scaled by how used to it we are.
        const eff = Math.max(0, raw - habitMax * T.hab * T.typ - habitKeyMax * B.hab * B.typ);
        jolt(T, eff);
        T.typ += 0.1 * (raw - T.typ); B.typ += 0.1 * (raw - B.typ); B.t = k.t;
        if (raw < 3 + T.typ) { const g = 1 - Math.exp(-Math.min(a, 0.35) / habitTau); T.hab += (1 - T.hab) * g; B.hab += (1 - B.hab) * g; }
      } } }
    if (!L || a > 0.05) T.k = k; };
  const doubt = (T, t) => Math.min(WORST, 0.5 * T.odd * (AHEAD + Math.min(6, t - T.k.t)) ** 2) * (habit ? 1 - .96 * (T.hab ?? 0) : 1);
  const state = h => t => ({ t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate });
  const haunt = (w, T, wide) => { const a = w.t - T.k.t, odd = Math.max(T.odd, wide), n = 18; net.ghosts = []; for (let i = 0; i < n; i++) { const th = rnd() * 6.283, A = odd * 1.2 * Math.sqrt(rnd()), g = { ...drift(T.k, a), ax: Math.cos(th) * A, ay: Math.sin(th) * A, left: 2.5 }; g.x += g.ax * a * Math.min(a, 2.5) / 2; g.y += g.ay * a * Math.min(a, 2.5) / 2; net.ghosts.push(g); } };
  return { name: 'veil:' + arg, net, minds, doubt: w => net.you ? doubt(net.you, w.t) : 0,
    /** Where the picture is worst right now: that is where new eyes are sent. */
    worst(w) { let b = null; const put = (x, y, v, what) => { if (!b || v > b.v) b = { x, y, v, what }; }; for (const p of places) put(p.x, p.y, p.err, 'place'); for (const T of things.values()) { const d = drift(T.k, w.t - T.k.t); put(d.x, d.y, doubt(T, w.t), 'wreck'); } if (net.you) { const d = drift(net.you.k, w.t - net.you.k.t); put(d.x, d.y, doubt(net.you, w.t), 'you'); } return b ?? { ...centre, v: 0, what: 'place' }; },
    act(w, team) { const h = w.hero; if (w.flew !== w.tick) flyFlares(w);
      if (!ready) { ready = true; rnd = rng(w.seed * 9029 + 31); for (let i = -4; i <= 4; i++) for (let j = -4; j <= 4; j++) { const x = centre.x + (i + (j & 1) / 2) * 20, y = centre.y + j * 17.5; if (Math.hypot(x - centre.x, y - centre.y) < patch && !rocksNear(w, { x, y }, 0.5).length) places.push({ x, y, err: 4 + 14 * rnd() }); } }
      const wrecks = [...w.ships.filter(s => s.side > 1 && s.alive), ...(w.flares ?? []).filter(f => f.alive)], shots = w.shots.filter(q => q.by === h && q.id >= shotId);
      if (w.shots.length) shotId = Math.max(shotId, ...w.shots.map(q => q.id + 1));
      const st = state(h);
      // Eyes point ahead. Core sight is all round, so anything outside the cone is unseen.
      for (const s of team) { if (s.seesFoe && !inCone(s, h)) { s.seesFoe = false; if (s.seen.at(-1)?.t > w.t - 0.03) s.seen.pop(); } }
      for (; ev < w.events.length; ev++) { const e = w.events[ev]; if (e.e === 'hit' && e.by === 0) { const s = team.find(o => o.id === e.id); if (s) s.seen.push(st(e.t)); } }
      let fresh = null; for (const s of team) { while (s.seen.length && w.t - s.seen[0].t >= s.aim.delay - 1e-9) s.known = s.seen.shift(); if (s.known && (!fresh || s.known.t > fresh.t)) fresh = s.known; }
      if (fresh && (!net.you || fresh.t > net.you.k.t + 0.08)) { net.you ??= { odd: 0, k: null }; note(net.you, fresh, deaf.includes('you'), (w.tethers ?? []).some(r => r.a === h)); net.ghosts = []; }
      if (habit) for (const q of w.shots) if (q.id >= shotId - 1) { const T = things.get(q.by?.id); if (T) T.hab = (T.hab ?? 0) * .5; }
      if (net.you && shots.length && !deaf.includes('shots') && w.t - net.you.k.t < 1) { net.you.hab = (net.you.hab ?? 0) * .5; for (const q of shots) jolt(net.you, 65); }
      net.eyes = team.filter(s => s.seesFoe).length;
      if (w.tick % 5 === 0) { const dt = 0.1, fade = Math.exp(-dt / memory);
        for (const T of [net.you, ...things.values()]) if (T) { T.odd *= fade; if (habit && T.k && w.t - T.k.t > 2) T.hab = (T.hab ?? 0) * Math.exp(-dt / habitForget); }
        if (habit) for (const [bk, B] of net.habits) { if (w.t - B.t > 5) B.hab *= Math.exp(-dt / habitForget); if (w.t - B.t > 300) net.habits.delete(bk); }
        for (const p of places) { p.err = Math.min(25, p.err + stale * dt); let g = 0; for (const s of team) if (inCone(s, p, 4)) { const r = dist(s, p); if (near(r, SHADOW) > g && clearLine(w, s, p)) g = near(r, SHADOW); } p.err *= 1 - 0.4 * g; }
        for (const v of wrecks) { let seen = false; for (const s of team) if (inCone(s, v) && clearLine(w, s, v)) { seen = true; break; } if (!seen) continue; let T = things.get(v.id); if (!T) things.set(v.id, T = { odd: 0, k: null, id: v.id }); note(T, state(v)(w.t), deaf.includes(v.flare ? 'flare' : v.side === 3 ? 'ship' : 'wreck'), (w.tethers ?? []).some(r => r.a.id === v.id || r.b.id === v.id)); }
        for (const [id, T] of things) if (T.k && !wrecks.some(v => v.id === id) && w.t - T.k.t > 3) things.delete(id);
        // You are out of sight: the places you could be, thinned out by every look that doesn't find you.
        const Y = net.you; if (Y && w.t - Y.k.t > 0.8 && !net.eyes) { if (!net.ghosts.length) haunt(w, Y, 0); for (const g of net.ghosts) { if (g.left > 0) { g.vx += g.ax * dt; g.vy += g.ay * dt; g.left -= dt; } g.vx *= 1 - DRAG * dt; g.vy *= 1 - DRAG * dt; const v = Math.hypot(g.vx, g.vy); if (v > 25) { g.vx *= 25 / v; g.vy *= 25 / v; } g.x += g.vx * dt; g.y += g.vy * dt; }
          const n = net.ghosts.length; for (const g of net.ghosts) if (team.some(s => dist(s, g) < 45 && inCone(s, g, 6) && clearLine(w, s, g))) g.miss = (g.miss ?? 0) + dt; net.ghosts = net.ghosts.filter(g => !(g.miss > 0.7)); if (n && !net.ghosts.length) { jolt(Y, Y.odd < 6 ? 14 : 0); haunt(w, Y, 10); } if (w.t - Y.k.t > 25) { net.you = null; net.ghosts = []; } } }
      // Everything worth a look, in metres of doubt.
      const list = places.map(p => ({ key: p, x: p.x, y: p.y, vx: 0, vy: 0, v: p.err, kind: 'place' }));
      for (const T of things.values()) { const d = drift(T.k, w.t - T.k.t); list.push({ key: T, ...d, v: doubt(T, w.t), kind: 'wreck', T }); }
      if (net.you) { if (net.ghosts.length) { const V = doubt(net.you, w.t), G = net.ghosts; for (let i = 0; i < G.length; i += 2) { let c = 0; for (const o of G) if (dist(o, G[i]) < 15) c++; list.push({ key: G[i], x: G[i].x, y: G[i].y, vx: G[i].vx, vy: G[i].vy, v: V * c / 18, kind: 'ghost' }); } } else { const d = drift(net.you.k, w.t - net.you.k.t); list.push({ key: net.you, ...d, v: doubt(net.you, w.t), kind: 'you', T: net.you }); } }
      for (const s of team) { const m = mind(s); if ((w.tick + s.id * 2) % 6 !== 0) continue;
        const mates = team.filter(o => o !== s).map(mind).filter(o => o.on && o.path);
        let best = null, top = -1; for (const o of list) { let n = 0; for (const q of mates) if (q.on.key === o.key || Math.hypot(q.on.x - o.x, q.on.y - o.y) < 12) n++; const d = dist(s, o), turn = Math.abs(wrap(headingOf(o.x - s.x, o.y - s.y) - s.yaw)), v = o.v * CROWD[Math.min(n, 4)] * Math.exp(-d / 60) * (1 - 0.12 * turn) * (m.on?.key === o.key ? 1.25 : 1); if (v > top) { top = v; best = o; } }
        m.on = best; if (!best) continue;
        const rocks = rocksNear(w, s, 40), T = best, others = mates.filter(o => o.on.key === T.key), hard = T.v / (T.v + 8), reach = T.kind === 'place' ? 5 : 9, size = T.kind === 'place' ? SHADOW : 24 + (habit ? 46 * (T.T?.hab ?? 0) : 0); // a familiar thing can be watched from farther off
        m.out = m.plan.solve(w, s, (q, k, t, u) => { const f = (1 - Math.exp(-DRAG * t)) / DRAG, ex = T.x + T.vx * f, ey = T.y + T.vy * f, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6; let clear = 1; for (const o of rocks) { const L = r * r, a = clamp(((o.x - ex) * rx + (o.y - ey) * ry) / L, 0, 1); if ((ex + rx * a - o.x) ** 2 + (ey + ry * a - o.y) ** 2 < o.r * o.r) { clear = 0; break; } }
          let same = 0; for (const o of others) { const g = o.path[k], gx = g.x - ex, gy = g.y - ey, c = (rx * gx + ry * gy) / (r * (Math.hypot(gx, gy) || 1)); same = Math.max(same, c * c); }
          return hard * (-7 * near(r, size) * clear * (1 - 0.7 * same) + 0.05 * Math.max(0, r - size)) + 3 * Math.max(0, reach - r) / reach + (1 - hard) * (0.7 * (Math.abs(u.thrust) + Math.abs(u.strafe)) + 0.02 * Math.hypot(q.vx, q.vy)) + safety(q, k, s, rocks, mates); }, q => headingOf(T.x - q.x, T.y - q.y));
        m.path = m.out.path; }
      for (const s of team) { const m = mind(s); s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe; const T = m.on; if (!T) { s.cmd.yaw = 0; s.cmd.fire = false; continue; }
        if (T.kind === 'you' || T.kind === 'wreck') { const live = T.kind === 'you' ? net.you : T.T, keep = [s.known, s.seesFoe]; if (!live) { s.cmd.fire = false; continue; } if (T.kind === 'wreck') { const v = wrecks.find(o => o.id === live.id); s.known = live.k; s.seesFoe = !!v && inCone(s, v) && w.t - live.k.t < 0.3; } else s.known = live.k; gunner(w, s, { hold: doubt(live, w.t) < calm }); if (T.kind === 'wreck') [s.known, s.seesFoe] = keep; }
        else { const j = T.kind === 'ghost' && net.ghosts.includes(T.key) ? T.key : T; s.cmd.yaw = aimYaw(s, headingOf(j.x - s.x, j.y - s.y)); s.cmd.fire = s.gun.kind === 'rail' && s.gun.charging > 0; } }
    },
    draw(g, w, { X, Y, s: z }) { g.save(); for (const p of places) { g.fillStyle = `rgba(125,255,168,${0.05 + 0.02 * p.err})`; g.beginPath(); g.arc(X(p.x), Y(p.y), 0.12 * p.err * z, 0, 7); g.fill(); } for (const o of net.ghosts) { g.fillStyle = 'rgba(255,180,84,0.8)'; g.fillRect(X(o.x) - 2, Y(o.y) - 2, 4, 4); } g.strokeStyle = 'rgba(125,255,168,0.5)'; for (const s of foes(w)) { const T = minds.get(s.id)?.on; if (T) { g.beginPath(); g.moveTo(X(s.x), Y(s.y)); g.lineTo(X(T.x), Y(T.y)); g.stroke(); } } if (net.you) { const v = doubt(net.you, w.t); g.strokeStyle = v < calm ? '#8a97a8' : '#ff7a5d'; g.lineWidth = 2; g.beginPath(); g.arc(X(w.hero.x), Y(w.hero.y), (1.8 + v / 6) * z, 0, 7); g.stroke(); } g.restore(); },
  };
}
/** Squads that keep coming, landing on the ring round wherever the network's picture is worst. where: 'worst' | 'you' (today's rule, your true position). every: land on a clock as the game does, up to `cap` alive, instead of waiting for deaths. */
export function eyes(w, brain, { where = 'worst', keep = 2, gap = 2, size = 2, ring = 55, rivalEach = 3, max = Infinity, faction = 'veil', every = 0, cap = 5 } = {}) { const rand = rng(w.seed * 6101 + 77), landed = []; let due = null, n = 0;
  return () => { if (n >= max) return landed; if (every) { due ??= every; if (w.t >= due && foes(w).length > cap - size) { due = w.t + 1; return landed; } } else if (due === null) { if (foes(w).length <= keep) due = w.t + gap; return landed; } if (w.t < due) return landed; const h = w.hero, C = where === 'you' ? { x: h.x, y: h.y, what: 'today' } : brain.worst(w), a0 = rand() * 6.283; due = every ? w.t + every : null; n++;
    for (let i = 0; i < size; i++) { const rank = i === 0 && n % rivalEach === 0 ? 'rival' : 'minion', a = a0 + (i - (size - 1) / 2) * 8 / ring, x = C.x + Math.cos(a) * ring, y = C.y + Math.sin(a) * ring, s = makeShip(w, Math.max(...w.ships.map(q => q.id)) + 1, 1, rank, ...FACTIONS[faction][rank], x, y, headingOf(C.x - x, C.y - y)); for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); } if (where === 'you') s.known = { t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }; w.ships.push(s); }
    landed.push({ t: w.t, what: C.what, off: dist(C, h) }); w.events.push({ t: w.t, e: 'land', squad: n }); return landed; }; }
/** The player's own missile fired at nobody: the game's numbers (1 u/s off the rail plus your speed along the nose, 26 u/s2, tops out at 37, 3 s; two rounds, one back every 10 s). It burns, so they look. The crew flies these itself unless your harness already has this tick. */
export function fireFlare(w, s) { w.flares ??= []; const n = { x: -Math.sin(s.yaw), y: Math.cos(s.yaw) }, v = 1 + Math.max(0, s.vx * n.x + s.vy * n.y); w.flares.push({ flare: true, id: 5000 + w.flares.length, x: s.x + n.x * 2, y: s.y + n.y * 2, vx: n.x * v, vy: n.y * v, nx: n.x, ny: n.y, yaw: s.yaw, yawRate: 0, d: { radius: 0.4 }, left: 3, alive: true }); }
export function flyFlares(w, dt = 0.02) { w.flew = w.tick; for (const f of w.flares ?? []) { if (!f.alive) continue; f.vx += f.nx * 26 * dt; f.vy += f.ny * 26 * dt; const v = Math.hypot(f.vx, f.vy); if (v > 37) { f.vx *= 37 / v; f.vy *= 37 / v; } f.x += f.vx * dt; f.y += f.vy * dt; f.left -= dt; if (f.left <= 0 || rocksNear(w, f, 0.4).length) { f.alive = false; w.events.push({ t: w.t, e: 'burst', id: f.id, x: f.x, y: f.y }); } } }
/** Puts the crew to work in their patch, nobody looking at anything in particular, and you outside it. */
export function atWork(w, { from = 85, bearing = null } = {}) { const r = rng(w.seed * 4099 + 5), a = bearing ?? r() * 6.283, h = w.hero; h.x = -Math.cos(a) * from; h.y = -Math.sin(a) * from; h.yaw = headingOf(Math.cos(a), Math.sin(a)); const free = s => { for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); } }; free(h); w.ships.filter(s => s.side === 1).forEach((s, i, S) => { const b = r() * 6.283, R = 8 + 30 * r(); s.x = Math.cos(b) * R; s.y = Math.sin(b) * R; s.yaw = r() * 6.283; s.known = null; s.seen.length = 0; free(s); }); return { x: Math.cos(a), y: Math.sin(a) }; }

/** Three things to fix inside their patch, 3 s within 7 u of each, then get out. */
export function job(w, u, { hold = 3, near = 7, R = 30, out = 85 } = {}) { const a0 = Math.atan2(-u.y, -u.x), stops = [0.9, 3.14, -0.9].map((d, i) => { const p = { x: Math.cos(a0 + d) * R * (i === 1 ? 0.7 : 1), y: Math.sin(a0 + d) * R * (i === 1 ? 0.7 : 1), got: 0 }; for (const k of rocksNear(w, p, 3)) { const L = dist(p, k) || 1; p.x = k.x + (p.x - k.x) / L * (k.r + 5); p.y = k.y + (p.y - k.y) / L * (k.r + 5); } return p; }), J = { stops, i: 0, done: null, t3: null, hold, near, out };
  J.tick = h => { const s = stops[J.i]; if (s) { if (dist(s, h) < near) s.got += 0.02; if (s.got >= hold) { J.i++; if (J.i === 3) J.t3 = w.t; } } else if (Math.hypot(h.x, h.y) > out) J.done ??= w.t; return J.done !== null; }; J.goal = (_, h) => { const s = stops[J.i]; if (s) return { x: s.x, y: s.y, stop: true }; const L = Math.hypot(h.x, h.y) || 1; return { x: h.x / L * (out + 25), y: h.y / L * (out + 25), stop: false }; }; return J; }
/** A Shoal squad on your tail, side 3 so they and the Veil can hit each other. They fly today's Shoal and want only you. Call act before step and look after it. */
export function chasers(w, u, { minions = 2, back = 42 } = {}) { const h = w.hero, S = [], b = today('shoal'); for (let i = 0; i <= minions; i++) { const rank = i ? 'minion' : 'rival', o = (i - minions / 2) * 7, s = makeShip(w, w.ships.length, 3, rank, ...FACTIONS.shoal[rank], h.x - u.x * back - u.y * o, h.y - u.y * back + u.x * o, h.yaw); for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); } s.known = { t: 0, x: h.x, y: h.y, vx: 0, vy: 0, yaw: h.yaw, yawRate: 0 }; w.ships.push(s); S.push(s); }
  return { ships: S, act() { b.act(w, S.filter(s => s.alive)); }, look() { for (const s of S) if (s.alive) { if ((w.tick + s.id) % 5 === 0) s.seesFoe = dist(s, h) < FAR && clearLine(w, s, h); if (s.seesFoe) s.seen.push({ t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }); } } }; }
/** What you fly. mode: 'job' | 'fight' | 'chase' | 'today'. F fires a missile at nobody. */
function flown(mode) { let b, J, more, C, ready = false, want = false, ammo = 2, load = 0; const bursts = []; let ev = 0; if (typeof addEventListener === 'function') addEventListener('keydown', e => { if (e.code === 'KeyF') want = true; });
  return { name: 'veil:' + mode, get net() { return b?.net; }, act(w, team) { const h = w.hero; if (!ready) { ready = true; const u = atWork(w, { from: mode === 'fight' ? 60 : 85 }); b = mode === 'today' ? today('veil') : crew('veil'); if (mode === 'job' || mode === 'today') J = job(w, u); if (mode === 'chase') C = chasers(w, u); more = eyes(w, b, mode === 'fight' ? {} : { every: 16, where: mode === 'today' ? 'you' : 'worst', max: mode === 'chase' ? 0 : Infinity }); }
      if (C) { C.look(); C.act(); if (!C.ships.some(s => s.alive) && h.alive) w.verdict = 'Nobody is chasing you any more.'; } more(); if (ammo < 2 && (load += 0.02) >= 10) { ammo++; load = 0; } if (want && ammo > 0 && h.alive) { fireFlare(w, h); ammo--; } want = false; flyFlares(w); for (; ev < w.events.length; ev++) if (w.events[ev].e === 'burst') bursts.push({ ...w.events[ev], left: 0.6 }); for (const f of bursts) f.left -= 0.02;
      b.act(w, foes(w)); if (J && h.alive && J.tick(h)) w.verdict = 'All three fixed, and you got out.'; },
    draw(g, w, v) { b?.draw?.(g, w, v); },
    scene(g, w, { X, Y, s: z }) { const h = w.hero; g.save(); g.font = '13px system-ui'; g.textAlign = 'center'; g.lineWidth = 2;
      const point = (x, y, t) => { const D = Math.hypot(x - h.x, y - h.y); if (D < 20) return; const ux = (x - h.x) / D, uy = (y - h.y) / D; g.fillStyle = '#ffd166'; g.beginPath(); g.moveTo(X(h.x + ux * 17), Y(h.y + uy * 17)); g.lineTo(X(h.x + ux * 15 - uy), Y(h.y + uy * 15 + ux)); g.lineTo(X(h.x + ux * 15 + uy), Y(h.y + uy * 15 - ux)); g.closePath(); g.fill(); g.fillText(t, X(h.x + ux * 19.5), Y(h.y + uy * 19.5) + 4); };
      if (J) { J.stops.forEach((p, i) => { g.strokeStyle = i < J.i ? '#3d5a4a' : i === J.i ? '#ffd166' : '#6b5f3c'; g.setLineDash([5, 6]); g.beginPath(); g.arc(X(p.x), Y(p.y), J.near * z, 0, 7); g.stroke(); g.setLineDash([]); if (i === J.i && p.got > 0) { g.lineWidth = 4; g.beginPath(); g.arc(X(p.x), Y(p.y), J.near * z, -1.57, -1.57 + 6.283 * p.got / J.hold); g.stroke(); g.lineWidth = 2; } }); const p = J.stops[J.i]; if (p) point(p.x, p.y, `${J.i + 1} of 3`); else { const L = Math.hypot(h.x, h.y) || 1; point(h.x * (J.out + 30) / L, h.y * (J.out + 30) / L, 'out'); } }
      for (const f of w.flares ?? []) if (f.alive) { const v = Math.hypot(f.vx, f.vy) || 1; g.strokeStyle = '#ffb454'; g.lineWidth = 3; g.beginPath(); g.moveTo(X(f.x), Y(f.y)); g.lineTo(X(f.x - f.vx / v * 3), Y(f.y - f.vy / v * 3)); g.stroke(); g.fillStyle = '#fff'; g.beginPath(); g.arc(X(f.x), Y(f.y), 0.35 * z, 0, 7); g.fill(); }
      for (const f of bursts) if (f.left > 0) { g.strokeStyle = `rgba(255,180,84,${f.left * 1.6})`; g.beginPath(); g.arc(X(f.x), Y(f.y), (0.6 - f.left) * 8 * z + 2, 0, 7); g.stroke(); }
      g.fillStyle = '#8a97a8'; g.fillText(`missiles ${'|'.repeat(ammo) || '-'}`, X(h.x), Y(h.y) + 3.4 * z); g.restore(); } }; }
export default (arg = 'veil', o = {}) => arg.startsWith('fly-') ? flown(arg.slice(4)) : crew(arg, o);
const CREW = { team: { faction: 'veil', minions: 2, rivals: 1 }, density: 0.5 };
export const variants = [
  { ...CREW, arg: 'fly-job', label: 'Veil: they watch whatever isn\'t drifting', note: 'Hold 3 s at each of the three yellow rings, then get out. Let go of the keys and you are junk to them. Press F to send off a missile: it burns, so they go and look.' },
  { ...CREW, arg: 'fly-today', label: 'Veil: the same job, with the Veil you have today', note: 'The comparison. Drifting and missiles mean nothing to them.' },
  { ...CREW, arg: 'fly-fight', label: 'Veil: the same crew, just fight them', note: 'The harder you fly, the more of them look at you.' },
  { ...CREW, arg: 'fly-chase', label: 'Veil: bring them someone louder', note: 'Three Shoal are chasing you. The Veil\'s patch is straight ahead. They don\'t care whose engine is burning.' }];
