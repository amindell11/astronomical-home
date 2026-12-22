// Browser-flyable Petri brains exported directly from Neon's validated MAP-Elites archive (evoSeed=42).
// Press Tab in Petri to see each ship's live committed phase (P0/P1) and harpoon state.
import {
  DT, makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, wrap, clamp, clearLine
} from '../../petri/core.mjs';

const ARCHIVE = {
  "kite_hunter": [
    -0.7499,
    -0.5059,
    -0.4207,
    0.9978,
    0.0001,
    0.5681,
    -0.4863,
    0.62,
    0.1515,
    -0.68,
    0.237,
    0.3796,
    -0.6493,
    0.7678,
    -0.7569,
    0.4299,
    -0.8315,
    -0.2757,
    0.3014,
    0.7198,
    0.662,
    0.3756,
    -0.4475,
    -0.0038,
    -0.2475,
    0.9302,
    -0.4057,
    0.4687,
    0.4773,
    -0.7151
  ],
  "pincer": [
    -1,
    -0.1168,
    -0.1275,
    1,
    0.6159,
    0.0507,
    -0.7916,
    0.6943,
    0.4701,
    0.7937,
    0.9526,
    0.6821,
    -0.5238,
    -0.3569,
    -1,
    -1,
    0.3503,
    -0.2464,
    0.0086,
    -0.0401,
    0.2662,
    -0.8651,
    -0.382,
    -0.6519,
    -0.0944,
    -1,
    0.6622,
    0.4843,
    0.8446,
    0.6113
  ],
  "anvil_hammer": [
    -1,
    -0.0226,
    0.0202,
    0.8963,
    0.8708,
    -0.3237,
    -0.7122,
    1,
    0.7468,
    0.8499,
    1,
    0.7541,
    -0.6886,
    -0.4403,
    -1,
    -0.8918,
    0.7276,
    -0.1665,
    0.0181,
    -0.0079,
    0.1901,
    -0.887,
    -0.3973,
    -0.5717,
    0.0795,
    -1,
    0.8262,
    1,
    1,
    0.4809
  ],
  "bait_hook": [
    0.1006,
    -0.9581,
    -0.3028,
    -0.3689,
    -0.3837,
    0.7494,
    -0.0946,
    -0.8868,
    -0.8397,
    -0.4079,
    -0.0722,
    0.7187,
    0.9987,
    -0.9721,
    0.7891,
    0.0682,
    -0.7209,
    0.7616,
    -0.4483,
    0.7712,
    -0.8387,
    0.233,
    -0.2178,
    0.3872,
    0.6255,
    0.8466,
    -0.9089,
    -0.2996,
    0.5615,
    0.7426
  ],
  "pure_guns": [
    0.9792,
    -0.7849,
    0.2891,
    0.3325,
    0.5853,
    0.9492,
    0.7469,
    -0.323,
    0.1108,
    -0.1963,
    0.3916,
    0.2666,
    0.1612,
    0.1128,
    0.5306,
    -0.7837,
    -0.373,
    0.4384,
    0.5477,
    0.1609,
    0.229,
    0.2744,
    0.3802,
    -0.2393,
    -0.0934,
    0.0904,
    -0.4614,
    0.9263,
    -0.5902,
    0.5245
  ]
};

export const variants = [
  {
    "arg": "kite_hunter",
    "label": "Neon · QD Kite-Hunter (2,1 seed 1337)",
    "note": "Seed 1337 Cell (2,1) CF=0.393 R=0.246 | vs circle=25% kite=88% rush=0% cover*=75%",
    "ships": "shoal"
  },
  {
    "arg": "pincer",
    "label": "Neon · QD Crossfire-Pincer (1,0)",
    "note": "Seed 42 Cell (1,0) CF=0.503 R=0.166 | vs circle=25% kite=100% rush=13% cover*=50%",
    "ships": "shoal"
  },
  {
    "arg": "anvil_hammer",
    "label": "Neon · QD Sprint-Cover & Relay (4,0)",
    "note": "Seed 42 Cell (4,0) CF=0.494 R=0.233 | vs circle=38% kite=100% rush=13% cover*=63%",
    "ships": "shoal"
  },
  {
    "arg": "bait_hook",
    "label": "Neon · QD Mate-in-Nose Rock-Dragger (2,2)",
    "note": "Seed 42 Cell (2,2) CF=0.313 R=0.395 | vs circle=38% kite=100% rush=25% cover*=75%",
    "ships": "shoal"
  },
  {
    "arg": "pure_guns",
    "label": "Neon · QD Pure-Guns Standoff (0,3 No Harpoon)",
    "note": "Seed 42 Cell (0,3) CF=0.267 R=0.532 | vs circle=63% kite=100% rush=88% cover*=100%",
    "ships": "shoal"
  }
];

function decodeRole(g, off) {
  const dec = o => ({
    R: 7 + (g[o + 0] + 1) * 0.5 * 27,
    tanV: g[o + 1] * 26,
    spread: g[o + 2] * 4.0,
    expose: g[o + 3] * 3.8,
    rock: g[o + 4] * 3.2,
    fire: g[o + 5],
  });
  return { p0: dec(off), p1: dec(off + 6), holdSec: 0.4 + (g[off + 12] + 1) * 0.5 * 2.2, trAxis: g[off + 13] };
}

export default function qdElites(arg = 'kite_hunter') {
  const g = ARCHIVE[arg] ?? Object.values(ARCHIVE)[0];
  const roles = { rival: decodeRole(g, 0), minion: decodeRole(g, 14) };
  const harpoonGene = g[28], herdGene = g[29];
  const minds = new Map();
  const getMind = s => {
    let m = minds.get(s.id);
    if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 44, steps: 10, dt: 0.17, knots: 3 }), out: { thrust: 0, strafe: 0 }, path: null, phase: 0, holdLeft: 0, rope: null, flying: null, hooks: 2, wait: 0.8 + s.rand() * 0.6, sign: s.id % 2 === 0 ? 1 : -1 });
    return m;
  };
  return {
    name: 'neon:qd_' + arg,
    act(w, team) {
      const h = w.hero, perc = new Map();
      for (const s of team) {
        const p = perceive(w, s), dx = p.x - s.x, dy = p.y - s.y, d = Math.hypot(dx, dy) || 1e-6;
        const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw);
        perc.set(s.id, { p, d, inNose: Math.max(0, (-dx / d) * pfx + (-dy / d) * pfy) });
      }
      for (const s of team) {
        const m = getMind(s), R = roles[s.rank === 'rival' ? 'rival' : 'minion'], me = perc.get(s.id), p = me.p;
        if (m.rope && !w.tethers.includes(m.rope)) m.rope = null;
        m.wait = Math.max(0, m.wait - DT);
        if (m.hooks < 2 && (m.load = (m.load ?? 6) - DT) <= 0) { m.hooks++; m.load = 6; }
        if (m.flying && (m.flying.t -= DT) <= 0) {
          const f = m.flying; m.flying = null;
          if (Math.hypot(h.x - f.x, h.y - f.y) < 3.2 && clearLine(w, s, h)) m.rope = tether(w, s, h, { seconds: 11, reel: 2.0, min: 8, slip: 1.1 });
        }
        const hookReach = 14 + Math.max(0, harpoonGene) * 12;
        if (harpoonGene >= 0 && !m.rope && !m.flying && m.hooks > 0 && m.wait <= 0 && s.seesFoe && me.d < hookReach && me.d > 5) {
          if (Math.abs(wrap(headingOf(p.x - s.x, p.y - s.y) - s.yaw)) < 0.55) {
            const ft = me.d / 55; m.flying = { t: ft, x: p.x + p.vx * ft, y: p.y + p.vy * ft }; m.hooks--; m.wait = 1.6;
            w.events.push({ t: w.t, e: 'throw', id: s.id });
          }
        }
        m.holdLeft -= DT;
        if (m.holdLeft <= 0) {
          let mateInNose = 0; for (const o of team) if (o !== s) mateInNose = Math.max(mateInNose, perc.get(o.id).inNose);
          const gunDown = (s.gun.reloading > 0 || s.gun.locked) || (s.hull < s.d.hull * 0.55);
          m.phase = (R.trAxis < -0.33 ? me.d < 20 : R.trAxis > 0.33 ? gunDown : (mateInNose > 0.72 && me.inNose < 0.55)) ? 1 : 0;
          m.holdLeft = R.holdSec;
        }
        const P = m.phase === 1 ? R.p1 : R.p0;
        const explicitSprint = P.fire < -0.25;
        const sprintMode = explicitSprint || (me.d > Math.max(s.gun.range * 0.98, P.R + 6) && P.R < 26);
        if ((w.tick + s.id * 2) % 6 === 0) {
          const rocks = rocksNear(w, s, 38), mates = team.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
          const pRocks = P.rock < -0.3 ? rocksNear(w, p, 26) : [];
          const sp = Math.hypot(p.vx, p.vy), esc = Math.atan2(p.vy, p.vx);
          const closingSprint = me.d > P.R + 5;
          const faceFn = sprintMode
            ? (q, t) => closingSprint ? headingOf((p.x + p.vx * (t + Math.min(1.4, Math.hypot(p.x - q.x, p.y - q.y) / 30))) - q.x, (p.y + p.vy * (t + Math.min(1.4, Math.hypot(p.x - q.x, p.y - q.y) / 30))) - q.y)
              : ((q.vx * q.vx + q.vy * q.vy > 9) ? headingOf(q.vx, q.vy) : headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y))
            : (q, t) => headingOf((p.x + p.vx * t) - q.x, (p.y + p.vy * t) - q.y);
          const targetR = (s.gun.reloading > 0 || s.gun.locked) ? Math.min(34, P.R + 7) : P.R;
          m.out = m.plan.solve(w, s, (q, k, t) => {
            const ex = p.x + p.vx * t, ey = p.y + p.vy * t, rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6, a = Math.atan2(ry, rx);
            let J = 2.0 * ((r - targetR) / 9) ** 2;
            if (Math.abs(P.tanV) > 2) { const vt = ((q.vx - p.vx) * -ry + (q.vy - p.vy) * rx) / r; J += 1.8 * ((vt - P.tanV * m.sign) / 18) ** 2; }
            if (Math.abs(P.spread) > 0.2 && mates.length > 0) { let spSum = 0; for (const o of mates) { const gp = o.path[Math.min(k, o.path.length - 1)]; const d = wrap(a - Math.atan2(gp.y - ey, gp.x - ex)) / 0.85; spSum += Math.exp(-0.5 * d * d); } J += P.spread * spSum; }
            if (Math.abs(P.expose) > 0.2) { const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.58; J += P.expose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off); }
            if (sp > 1.5 && Math.abs(herdGene) > 0.2) { const cosEsc = Math.cos(a - esc); J += Math.abs(herdGene) * 2.2 * 0.5 * (herdGene < 0 ? (1 - cosEsc) : (1 + cosEsc)); }
            if (P.rock > 0.25 && rocks.length > 0) { let best = 0; for (const o of rocks) { const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1, e = (L - o.r - 4.5) / 4.5, hx = ex - o.x, hy = ey - o.y; best = Math.max(best, Math.exp(-0.5 * e * e) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1)); } J += P.rock * (1 - best); }
            else if (P.rock < -0.25 && pRocks.length > 0) { let bestPin = 0; for (const o of pRocks) { const hx = ex - o.x, hy = ey - o.y, hL = Math.hypot(hx, hy) || 1; if (hL - o.r > 20) continue; bestPin = Math.max(bestPin, Math.max(0, (rx * hx + ry * hy) / (r * hL))); } J += (-P.rock) * (1 - bestPin); }
            if (m.rope) { if (herdGene > 0.33 && rocks.length > 0) { let dmin = 50; for (const o of rocks) dmin = Math.min(dmin, Math.hypot(q.x - o.x, q.y - o.y) - o.r); J += 0.15 * dmin; } else { J += 1.5 * ((r - 13) / 6) ** 2; } }
            return J + safety(q, k, s, rocks, mates);
          }, faceFn);
          m.path = m.out.path;
        }
        s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
        if (sprintMode) {
          s.aim.tracked = s.seesFoe ? s.aim.tracked + DT : 0;
          const head = (s.vx * s.vx + s.vy * s.vy > 9) ? headingOf(s.vx, s.vy) : headingOf(p.x - s.x, p.y - s.y);
          s.cmd.yaw = aimYaw(s, head); s.cmd.fire = false;
        } else {
          const maxFireDist = s.gun.range * (0.45 + 0.55 * clamp((P.fire + 0.25) / 1.25, 0, 1));
          gunner(w, s, { hold: explicitSprint || (me.d > maxFireDist) });
        }
      }
    },
    draw(ctx, w, { X, Y }) {
      ctx.save(); ctx.font = '11px monospace';
      for (const sh of w.ships) {
        const m = minds.get(sh.id); if (!m || !sh.alive) continue;
        ctx.fillStyle = m.phase === 1 ? '#ff7b72' : '#7fd4ff';
        ctx.fillText(`P${m.phase}${m.rope ? '+HOOK' : ''}`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
