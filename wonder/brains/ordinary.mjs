// Ordinary days, round 14. Each faction is already busy; the player is an interruption.
// Round 14: "being shot" is attributed, not any damage: an HP drop on a tick where nothing was
// touching that ship (no rock, wreck, mate or intruder in contact) counts as shot; contact
// scrapes from the work itself do not. Shoal additionally cannot fire while roped to a wreck
// or moving faster than 5 u/s: to shoot, a ship must drop its rope (released when the intruder
// gets properly inside the work, wider than the fire footprint) and stop. Nose (stare) unchanged.
// One continuous business term on today's flying per faction. With {mind:true}, one more continuous
// term per faction describes not liking the intruder being there, weighted by how close the intruder
// is to the work. No states, no timers, no thresholds: arrival changes the numbers only.
// With {help:true}, the intruder counts as a worker inside the business term itself.
// shoal-day: every wreck covered by somebody, pile-ward (team coverage soft-min per wreck).
// bastion-day: evenly spaced station on a foundation line; minding turns the line to face the intruder.
// veil-day: two-view survey angle on a rock point; minding slips the crew into the rock's shadow.
// shoal-race: lap a rock triangle at racing speed (round 12, for the sheet).
import today from '../../petri/brains/today.mjs';
import { makeShip, rocksNear, dist, clamp, rng, tether, perceive, lead, wrap, headingOf } from '../../petri/core.mjs';
import { subjectOf } from './vane2.mjs';

export const variants = [
  { arg: 'shoal-day', label: 'Ordinary Shoal: sorting the dead', note: 'watch before you shoot: they are ferrying wrecks to a pile', ships: 'shoal' },
  { arg: 'bastion-day', label: 'Ordinary Bastion: laying the breakwater', note: 'watch before you shoot: a foundation line, evenly spaced', ships: 'bastion' },
  { arg: 'veil-day', label: 'Ordinary Veil: the survey', note: 'watch before you shoot: two views of one point on a rock', ships: 'veil' },
  { arg: 'shoal-race', label: 'Ordinary Shoal: tow-rights racing', note: 'lapping a rock triangle against nobody', ships: 'shoal' },
];

const seg = (q, A, B) => {
  const dx = B.x - A.x, dy = B.y - A.y, L = dx * dx + dy * dy || 1e-9;
  const u = clamp(((q.x - A.x) * dx + (q.y - A.y) * dy) / L, 0, 1);
  return { d: Math.hypot(q.x - A.x - dx * u, q.y - A.y - dy * u), u: u * Math.sqrt(L) };
};
const cross = (ax, ay, bx, by) => { const c = ax * by - ay * bx; return c * c / ((ax * ax + ay * ay) * (bx * bx + by * by) || 1); };
const mindW = dSiteHero => Math.exp(-Math.max(0, dSiteHero - 12) / 16);

export default function ordinary(arg = 'shoal-day', { mind = false, help = false, tolerate = false, funeral = false, relay = false, survey = false } = {}) {
  const faction = arg.split('-')[0];
  const state = { init: false, wrecks: [], pile: null, A: null, B: null, S: null, C: null, R: 20 };
  function init(w) {
    state.init = true;
    const rocks = rocksNear(w, { x: 0, y: 0 }, 70);
    if (arg === 'shoal-day') {
      const rock = rocks.reduce((b, r) => !b || Math.hypot(r.x, r.y) - r.r < Math.hypot(b.x, b.y) - b.r ? r : b, null) ?? { x: 20, y: 0, r: 3 };
      const m = Math.hypot(rock.x, rock.y) || 1;
      state.pile = { x: rock.x - rock.x / m * (rock.r + 5), y: rock.y - rock.y / m * (rock.r + 5) };
      const rand = rng(w.seed * 31337 + 5);
      for (let i = 0; i < 3; i++) {
        const a = rand() * Math.PI * 2, r = 14 + rand() * 18;
        const s = makeShip(w, 500 + i, 2, 'salvage', 'ValisMinion', 'LightRippers', Math.cos(a) * r, Math.sin(a) * r, a);
        s.side = 2; s.d = { ...s.d, hull: 1e5, linearDrag: 0.25 }; s.hull = 1e5;
        s.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
        w.ships.push(s); state.wrecks.push(s);
      }
    } else if (arg === 'bastion-day') {
      let best = null;
      for (let i = 0; i < rocks.length; i++) for (let j = i + 1; j < rocks.length; j++) {
        const d = dist(rocks[i], rocks[j]);
        if (d > 28 && d < 58 && (!best || Math.abs(d - 42) < Math.abs(best.d - 42))) best = { A: rocks[i], B: rocks[j], d };
      }
      state.A = best ? { x: best.A.x, y: best.A.y } : { x: -21, y: 0 };
      state.B = best ? { x: best.B.x, y: best.B.y } : { x: 21, y: 0 };
    } else if (arg === 'veil-day') {
      state.S = subjectOf(w);
    } else {
      const picks = [];
      for (const r of rocks.slice().sort((a, b) => Math.hypot(a.x, a.y) - Math.hypot(b.x, b.y))) {
        if (picks.every(p => dist(p, r) > 12)) picks.push(r);
        if (picks.length === 3) break;
      }
      state.C = picks.length === 3 ? { x: picks.reduce((a, r) => a + r.x, 0) / 3, y: picks.reduce((a, r) => a + r.y, 0) / 3 } : { x: 0, y: 0 };
      state.R = picks.length === 3 ? clamp(picks.reduce((a, r) => a + dist(r, state.C), 0) / 3, 12, 30) : 20;
    }
  }
  const sitePoint = () => state.pile ?? (state.A ? { x: (state.A.x + state.B.x) / 2, y: (state.A.y + state.B.y) / 2 } : null) ?? state.S ?? state.C;
  const discount = (w, p) => {
    if (!tolerate) return 1;
    if (arg === 'shoal-day') {
      if (!w.tethers.some(r => r.a === w.hero && state.wrecks.includes(r.b))) return 1;
      const P = state.pile, m = Math.hypot(P.x - p.x, P.y - p.y) || 1;
      return 1 - 0.85 * clamp(((p.vx * (P.x - p.x) + p.vy * (P.y - p.y)) / m) / 8, 0, 1);
    }
    if (arg === 'bastion-day') {
      const d = seg(p, state.A, state.B).d;
      return 1 - 0.85 * Math.exp(-0.5 * (d / 3) ** 2) * (1 - clamp(Math.hypot(p.vx, p.vy) / 10, 0, 1));
    }
    return 1;
  };
  const dmgQ = w => clamp(0.7 * clamp(1 - (w.t - (state.lastShotT ?? -99)) / 3, 0, 1) + 0.8 * clamp(state.shotLost ?? 0, 0, 1), 0, 1);
  const noseFn = mind ? (w, s, p) => {
    const C = sitePoint(); if (!C) return null;
    const hurt = dmgQ(w);
    const mw = clamp(Math.max(clamp((62 - Math.hypot(p.x - s.x, p.y - s.y)) / 17, 0, 1) * clamp(1 - (p.age ?? 0) / 1.5, 0, 1), clamp(hurt * 1.6, 0, 1)), 0, 1) * discount(w, p);
    const wx = C.x - s.x, wy = C.y - s.y, wm = Math.hypot(wx, wy) || 1;
    const Lp = lead(s, p, s.gun.speed);
    const hx = Lp.x - s.x, hy = Lp.y - s.y, hm = Math.hypot(hx, hy) || 1;
    const bx = (1 - mw) * wx / wm + mw * hx / hm, by = (1 - mw) * wy / wm + mw * hy / hm;
    const bm = Math.hypot(bx, by) || 1;
    return { x: s.x + bx / bm * 30, y: s.y + by / bm * 30 };
  } : undefined;
  const base = today(faction, {
    nose: noseFn,
    extra: (w, s, team, p) => {
      if (!state.init) return null;
      const surv = dmgQ(w);
      const pressW = 22 * surv ** 1.5;
      const press = (q, t, ex, ey) => mind ? pressW * Math.min(((Math.hypot(q.x - ex, q.y - ey) - Math.min(s.gun.range * 0.55, 18)) / 20) ** 2, 4) : 0;
      const workScale = mind ? 1 - 0.85 * surv : 1;
      if (arg === 'shoal-day') {
        const P = state.pile;
        const live = state.wrecks.filter(v => v.alive && dist(v, P) > 7);
        const sorted = state.wrecks.filter(v => v.alive && dist(v, P) <= 7);
        const mates = team.filter(o => o !== s);
        const myTow = w.tethers.find(r => r.a === s && state.wrecks.includes(r.b))?.b ?? null;
        const towed = new Set(w.tethers.filter(r => state.wrecks.includes(r.b)).map(r => r.b));
        return (q, k, t, ex, ey) => {
          let J = 0;
          if (myTow) {
            const hx = P.x - myTow.x, hy = P.y - myTow.y, hm = Math.hypot(hx, hy) || 1;
            const Tx = P.x + hx / hm * 7, Ty = P.y + hy / hm * 7;
            J += 6 * (Math.hypot(q.x - Tx, q.y - Ty) / 8) ** 2;
          } else {
            if (!live.length) J += 1.5 * ((Math.hypot(q.x - P.x, q.y - P.y) - 10) / 8) ** 2;
            for (const v of live) {
              if (towed.has(v)) continue;
              const vx = v.x + v.vx * t, vy = v.y + v.vy * t;
              let sum = Math.exp(-Math.hypot(q.x - vx, q.y - vy) / 5);
              for (const o of mates) if (!w.tethers.some(r => r.a === o)) sum += Math.exp(-Math.hypot(o.x + o.vx * t - vx, o.y + o.vy * t - vy) / 5);
              if (help) sum += Math.exp(-Math.hypot(ex - vx, ey - vy) / 5);
              const soft = Math.max(0, -5 * Math.log(sum || 1e-9));
              J += 5 * (soft / 8) ** 2;
            }
          }
          for (const v of sorted) J += 10 * Math.exp(-0.5 * (Math.hypot(q.x - v.x - v.vx * t, q.y - v.y - v.vy * t) / 3) ** 2);
          J += 1.2 * (Math.max(0, Math.hypot(q.x - P.x, q.y - P.y) - 30) / 9) ** 2;
          let screen = 0, fw = 0;
          if (mind) {
            const dSH = Math.hypot(ex - P.x, ey - P.y), mw = mindW(dSH) * discount(w, p);
            const L1 = { x: P.x + (ex - P.x) * 0.25, y: P.y + (ey - P.y) * 0.25 };
            const L2 = { x: P.x + (ex - P.x) * 0.55, y: P.y + (ey - P.y) * 0.55 };
            screen = mw * 7 * (seg(q, L1, L2).d / 9) ** 2;
            if (s.seesFoe) { fw = clamp((30 - dSH) / 10, 0, 1); for (const v of state.wrecks) fw = Math.max(fw, clamp((16 - Math.hypot(ex - v.x, ey - v.y)) / 10, 0, 1)); }
          }
          let funeralTerm = 0;
          if (funeral && mind) { let victim = null, vt = -9; for (const o of team) { const at = state.shotAt?.get(o.id) ?? -99; if (o !== s && at > vt) { vt = at; victim = o; } } if (victim && w.t - vt < 3) { const vx = victim.x + victim.vx * t, vy = victim.y + victim.vy * t; const L1 = { x: ex + (vx - ex) * 0.75, y: ey + (vy - ey) * 0.75 }, L2 = { x: ex + (vx - ex) * 0.95, y: ey + (vy - ey) * 0.95 }; funeralTerm = dmgQ(w) * 8 * (seg(q, L1, L2).d / 8) ** 2; } }
          return (J * (1 - 0.85 * fw) + screen) * workScale + press(q, t, ex, ey) + funeralTerm;
        };
      }
      if (arg === 'bastion-day') {
        const mates = team.filter(o => o !== s);
        return (q, k, t, ex, ey) => {
          const lineCost = (A, B) => {
            const { d, u } = seg(q, A, B);
            let c = 10 * (d / 7) ** 2;
            for (const o of mates) c += 2.5 * Math.exp(-(((u - seg(o, A, B).u) / 7) ** 2));
            if (help) c += 2.5 * Math.exp(-(((u - seg({ x: ex, y: ey }, A, B).u) / 7) ** 2));
            return c;
          };
          let J = lineCost(state.A, state.B);
          if (mind) {
            const C = { x: (state.A.x + state.B.x) / 2, y: (state.A.y + state.B.y) / 2 };
            const hx = ex - C.x, hy = ey - C.y, hm = Math.hypot(hx, hy) || 1, mw = mindW(hm) * discount(w, p);
            const adv = Math.min(12, 0.3 * hm);
            const W = { x: C.x + hx / hm * adv, y: C.y + hy / hm * adv };
            const px = -hy / hm, py = hx / hm;
            J = (1 - mw) * J + mw * lineCost({ x: W.x - px * 21, y: W.y - py * 21 }, { x: W.x + px * 21, y: W.y + py * 21 });
          }
          let lee = 0;
          if (relay && mind) { const dq = dmgQ(w); if (dq > 0) { for (const o of mates) { const dx = q.x - ex, dy = q.y - ey, L = dx * dx + dy * dy || 1e-9, u = ((o.x - ex) * dx + (o.y - ey) * dy) / L; if (u > 0.1 && u < 0.9) { const d = Math.hypot(o.x - ex - dx * u, o.y - ey - dy * u); lee = Math.max(lee, Math.exp(-0.5 * (d / 3) ** 2)); } } lee *= -18 * dq; } }
          return J * workScale + press(q, t, ex, ey) + lee;
        };
      }
      if (arg === 'veil-day') {
        const S = state.S, mates = team.filter(o => o !== s);
        return (q, k, t, ex, ey) => {
          const dq = survey && mind ? dmgQ(w) : 0, Sub = dq ? { x: S.x + dq * (ex - S.x), y: S.y + dq * (ey - S.y) } : S;
          const rx = q.x - Sub.x, ry = q.y - Sub.y, r = Math.hypot(rx, ry) || 1e-6;
          let pay = 0;
          for (const o of mates) if (Math.hypot(o.x - Sub.x, o.y - Sub.y) < 48 && r < 48) pay = Math.max(pay, cross(rx, ry, o.x - Sub.x, o.y - Sub.y));
          let J = (-7 * pay + 2 * ((r - 26) / 9) ** 2) * (survey ? 1 + 2 * dq : 1);
          if (mind && S.rock) {
            const Roc = S.rock, hx = Roc.x - ex, hy = Roc.y - ey, hm = Math.hypot(hx, hy) || 1;
            const mw = mindW(Math.hypot(ex - S.x, ey - S.y)) * (1 - surv) * (1 - dq);
            const bx = Roc.x + hx / hm * (Roc.r + 4), by = Roc.y + hy / hm * (Roc.r + 4);
            const px = -hy / hm, py = hx / hm;
            let sum = 0;
            for (const off of [-7, 0, 7]) sum += Math.exp(-Math.hypot(q.x - bx - px * off, q.y - by - py * off) / 4);
            const soft = Math.max(0, -4 * Math.log(sum || 1e-9));
            J = (1 - mw) * J + mw * 8 * (soft / 7) ** 2;
          }
          return J * workScale + press(q, t, ex, ey);
        };
      }
      const C = state.C, R = state.R;
      return q => {
        const rx = q.x - C.x, ry = q.y - C.y, r = Math.hypot(rx, ry) || 1e-6;
        const vt = (q.vx * -ry + q.vy * rx) / r;
        return 6 * ((r - R) / 7) ** 2 + 3 * ((vt - 19) / 19) ** 2;
      };
    },
  });
  return {
    name: 'wonder:' + arg + (mind ? ':mind' : '') + (help ? ':help' : '') + (funeral ? ':funeral' : '') + (relay ? ':relay' : '') + (survey ? ':survey' : ''), state,
    act(w, team) {
      if (!state.init) init(w);
      if (state.teamHP0 === undefined && team.length) state.teamHP0 = team.reduce((a, o) => a + o.d.hull + o.d.shield, 0);
      { // Attributed being-shot: HP lost on a tick with nothing touching that ship.
        state.prevHP = state.prevHP ?? new Map(); state.lastShotT = state.lastShotT ?? -99; state.shotLost = state.shotLost ?? 0;
        for (const o of team) {
          const hp = Math.max(0, o.hull) + o.shield, prev = state.prevHP.get(o.id);
          if (prev !== undefined && prev - hp > 0.01) {
            const touching = rocksNear(w, o, o.d.radius + 2).some(k => Math.hypot(o.x - k.x, o.y - k.y) < k.r + o.d.radius + 0.6)
              || w.ships.some(x => x !== o && x.alive && Math.hypot(o.x - x.x, o.y - x.y) < o.d.radius + x.d.radius + 0.6);
            if (!touching) { state.lastShotT = w.t; state.shotLost += (prev - hp) / (state.teamHP0 || 1); (state.shotAt ??= new Map()).set(o.id, w.t); }
          }
          state.prevHP.set(o.id, hp);
        }
      }
      if (mind && arg === 'shoal-day') { // Drop the rope when the intruder is properly inside the work (wider than the fire footprint).
        const P = state.pile;
        w.tethers = w.tethers.filter(r => {
          if (!state.wrecks.includes(r.b) || !r.a.seesFoe) return true;
          const p = perceive(w, r.a); if ((p.age ?? 0) > 1.5) return true;
          const rel = Math.max(clamp((34 - Math.hypot(p.x - P.x, p.y - P.y)) / 8, 0, 1), clamp((20 - Math.hypot(p.x - r.b.x, p.y - r.b.y)) / 8, 0, 1), dmgQ(w));
          if (rel > 0.5) { state.cd = state.cd ?? new Map(); state.cd.set(r.a.id, w.t + 1.5); return false; }
          return true;
        });
      }
      for (const v of state.wrecks) v.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      if (arg === 'shoal-day') {
        const P = state.pile;
        w.tethers = w.tethers.filter(r => !(state.wrecks.includes(r.b) && dist(r.b, P) <= 7));
        state.cd = state.cd ?? new Map();
        for (const s of team) {
          if (w.tethers.some(r => r.a === s)) continue;
          if (w.t < (state.cd.get(s.id) ?? 0)) continue;
          const v = state.wrecks.filter(x => x.alive && dist(x, P) > 7 && !w.tethers.some(r => r.b === x)).sort((a, b) => dist(s, a) - dist(s, b))[0];
          if (v && dist(s, v) < 6) { tether(w, s, v, { len: Math.max(5, dist(s, v)), min: 5, reel: 1, snap: 14, slip: 6, seconds: 1e9 }); state.cd.set(s.id, w.t + 1); }
        }
      }
      if (state.teamHP0 === undefined && team.length) state.teamHP0 = team.reduce((a, o) => a + o.d.hull + o.d.shield, 0);
      base.act(w, team);
      if (mind) {
        for (const s of team) {
          const p = perceive(w, s), g = s.gun;
          const L = lead(s, p, g.speed), head = headingOf(L.x - s.x, L.y - s.y);
          const D = Math.hypot(p.x - s.x, p.y - s.y);
          let gFoot = 0;
          if (arg === 'shoal-day') {
            gFoot = clamp((20 - Math.hypot(p.x - state.pile.x, p.y - state.pile.y)) / 8, 0, 1);
            for (const v of state.wrecks) gFoot = Math.max(gFoot, clamp((10 - Math.hypot(p.x - v.x, p.y - v.y)) / 8, 0, 1));
          } else if (arg === 'bastion-day') {
            const C = { x: (state.A.x + state.B.x) / 2, y: (state.A.y + state.B.y) / 2 };
            const hx = p.x - C.x, hy = p.y - C.y, hm = Math.hypot(hx, hy) || 1;
            const W = { x: C.x + hx / hm * Math.min(12, 0.3 * hm), y: C.y + hy / hm * Math.min(12, 0.3 * hm) };
            const side = (p.x - W.x) * hx / hm + (p.y - W.y) * hy / hm;
            const px = -hy / hm, py = hx / hm;
            const along = Math.abs((p.x - W.x) * px + (p.y - W.y) * py);
            gFoot = clamp((8 - side) / 10, 0, 1) * clamp((30 - along) / 10, 0, 1);
            gFoot = Math.max(gFoot, clamp((10 - seg(p, state.A, state.B).d) / 10, 0, 1));
          } else if (arg === 'veil-day' && state.S) {
            gFoot = clamp(((state.S.rock?.r ?? 3) + 16 - Math.hypot(p.x - state.S.x, p.y - state.S.y)) / 12, 0, 1);
            for (const o of team) if (o !== s && seg(p, o, state.S).d < 2) gFoot = 1;
          }
          const dmg = dmgQ(w);
          const gate = tolerate ? clamp(gFoot + dmg, 0, 1) * discount(w, p) + dmg * 0.5 : clamp(gFoot + dmg, 0, 1);
          const handsFree = arg !== 'shoal-day' || (!w.tethers.some(r => r.a === s && state.wrecks.includes(r.b)) && Math.hypot(s.vx, s.vy) < 4 + 25 * dmg);
          s.cmd.fire = s.seesFoe && D < g.range * 0.95 && Math.abs(wrap(head - s.yaw)) < Math.max(3 * Math.PI / 180, Math.atan(1.6 / Math.max(1, D))) && gate > 0.5 && handsFree;
        }
      }
    },
    scene(g, w, { X, Y, s }) {
      g.lineWidth = 2;
      if (state.pile) { g.strokeStyle = '#ffd27f'; g.beginPath(); g.arc(X(state.pile.x), Y(state.pile.y), 3 * s, 0, 7); g.stroke(); }
      if (state.A) { g.strokeStyle = 'rgba(255,159,90,0.7)'; g.setLineDash([6, 5]); g.beginPath(); g.moveTo(X(state.A.x), Y(state.A.y)); g.lineTo(X(state.B.x), Y(state.B.y)); g.stroke(); g.setLineDash([]); }
      if (state.S) { g.strokeStyle = '#7dffa8'; g.beginPath(); g.arc(X(state.S.x), Y(state.S.y), 1.4 * s, 0, 7); g.stroke(); }
      if (state.C && arg === 'shoal-race') { g.strokeStyle = 'rgba(127,212,255,0.6)'; g.setLineDash([4, 6]); g.beginPath(); g.arc(X(state.C.x), Y(state.C.y), state.R * s, 0, 7); g.stroke(); g.setLineDash([]); }
      for (const v of state.wrecks) { g.strokeStyle = '#9fb4c8'; g.beginPath(); g.arc(X(v.x), Y(v.y), (v.d.radius + 0.7) * s, 0, 7); g.stroke(); }
    },
  };
}

