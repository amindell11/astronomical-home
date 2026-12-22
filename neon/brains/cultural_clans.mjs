// Browser-flyable Round 2 Shoal clans descended from real 15-generation live-fight cultural drift
// plus nose-free pure-combat evolution, built directly on today('shoal', { extra, nose }).
// Press Tab to inspect nose-free sprint waypoints.
import { clamp, wrap, headingOf, rocksNear } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';

const GENOMES = {
  "clan_kite": [
    -0.0304,
    -0.2457,
    0.5673,
    1,
    -0.0695,
    0.2247,
    -0.2147,
    -0.5093,
    -0.8484,
    -0.0019,
    -0.0679,
    0.3972,
    0.5697,
    -0.1108,
    -0.9302,
    -0.4184
  ],
  "clan_rush": [
    0.1867,
    0.019,
    -0.084,
    0.0673,
    0.0545,
    -0.5825,
    -0.8416,
    -0.6585,
    -0.7156,
    -0.6054,
    0.3319,
    0.0529,
    -0.3556,
    0.5665,
    0.3622,
    0.6597
  ],
  "clan_circle": [
    0.0826,
    0.6315,
    0.031,
    0.1018,
    -0.2111,
    0.388,
    0.8827,
    -0.9764,
    0.5634,
    -0.8275,
    0.8092,
    0.165,
    0.0848,
    -1,
    -0.6679,
    -0.6066
  ],
  "nosefree_kite": [
    0.2898,
    1,
    0.9337,
    0.1977,
    -0.1294,
    -1,
    0.794,
    -0.5397,
    -0.5416,
    0.3143,
    0.9027,
    0.4223,
    0.4685,
    -0.1973,
    -0.1923,
    -0.3071
  ]
};

export const variants = [
  {
    "arg": "clan_kite",
    "label": "Neon R2 · Shoal Clan K (15 Live Gens vs Kite)",
    "note": "Descended from shared Gen-0 ancestor after 15 real generations fighting kite (identical Shoal hulls, no harpoons): flank(lead=1.6s, lat=13u) | sprint(out>38u, hold>30u, commit=0.30s) | noseEvade=off reloadSprint=ON sync=off | combat(R=15u, cut=-3.0, sp=-0.0, ex=-0.2, vT=10, rock=1.4)",
    "ships": "shoal"
  },
  {
    "arg": "clan_rush",
    "label": "Neon R2 · Shoal Clan R (15 Live Gens vs Rush)",
    "note": "Descended from exact same Gen-0 ancestor after 15 real generations fighting rush: flank(lead=1.9s, lat=17u) | sprint(out>28u, hold>20u, commit=1.17s) | noseEvade=off reloadSprint=off sync=ON | combat(R=13u, cut=-2.5, sp=-2.1, ex=1.2, vT=1, rock=0.3)",
    "ships": "shoal"
  },
  {
    "arg": "clan_circle",
    "label": "Neon R2 · Shoal Clan C (15 Live Gens vs Circle)",
    "note": "Descended from exact same Gen-0 ancestor after 15 real generations fighting circle: flank(lead=1.7s, lat=28u) | sprint(out>29u, hold>20u, commit=0.47s) | noseEvade=off reloadSprint=ON sync=off | combat(R=9u, cut=2.0, sp=-2.9, ex=2.8, vT=4, rock=3.4)",
    "ships": "shoal"
  },
  {
    "arg": "nosefree_kite",
    "label": "Neon R2 · Nose-Free Evolved vs Kite (Pure Guns)",
    "note": "Best pure-combat nose-free Shoal evolved directly vs kite (20 unseen seeds: kite win 100%, taken 33.7).",
    "ships": "shoal"
  }
];

function decode(g) {
  return {
    flankLead:       (g[0] + 1) * 0.5 * 3.2,
    flankLat:        (g[1] + 1) * 0.5 * 34,
    sprintOutR:      14 + (g[2] + 1) * 0.5 * 30,
    sprintHoldR:     8 + (g[3] + 1) * 0.5 * 22,
    evadeNoseSprint: g[4],
    reloadSprint:    g[5],
    rockDuckW:       Math.max(0, (g[6] + 1) * 0.5 * 3.6),
    ringR:           9 + (g[7] + 1) * 0.5 * 23,
    cutAheadW:       g[8] * 3.5,
    spreadW:         g[9] * 3.5,
    exposeW:         g[10] * 3.5,
    orbitV:          g[11] * 24,
    rivalOffset:     g[12],
    syncWait:        g[13],
    commitSec:       0.25 + (g[14] + 1) * 0.5 * 1.35,
    chaseSide:       g[15],
  };
}

export default function culturalClans(arg = 'clan_kite') {
  const g = GENOMES[arg] ?? GENOMES.clan_kite;
  const c = decode(g);
  const state = new Map();
  const getSt = (s) => {
    let st = state.get(s.id);
    if (!st) state.set(s.id, st = { freeUntil: -1, go: null, side: s.id % 2 === 0 ? 1 : -1 });
    return st;
  };

  const noseFn = (w, s, p) => {
    const st = getSt(s);
    const dx = s.x - p.x, dy = s.y - p.y, d = Math.hypot(dx, dy) || 1e-6;
    const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw);
    const inNose = Math.max(0, (dx / d) * pfx + (dy / d) * pfy);
    const sp = Math.hypot(p.vx, p.vy);
    const ux = sp > 1.5 ? p.vx / sp : pfx, uy = sp > 1.5 ? p.vy / sp : pfy;
    const lx = -uy, ly = ux;
    let side = st.side;
    if (c.chaseSide >= 0) side = (dx * pfy - dy * pfx) >= 0 ? 1 : -1;
    const latScale = s.rank === 'rival' ? Math.max(0.2, 1 - 0.6 * c.rivalOffset) : 1.0;

    let closeMates = 0;
    if (c.syncWait > 0.25) {
      for (const o of w.ships) if (o.side === 1 && o.alive && o !== s && Math.hypot(o.x - p.x, o.y - p.y) < 34) closeMates++;
    }
    const waitingForPack = c.syncWait > 0.25 && closeMates < 1 && d > 18 && d < 46;
    const gunDown = s.gun.reloading > 0 || s.gun.locked;
    const wantReloadSprint = c.reloadSprint > 0.1 && gunDown && d < 34;
    const wantEvadeSprint = c.evadeNoseSprint > 0.1 && inNose > 0.80 && d < 44 && d > 12;
    const wantCloseSprint = d > c.sprintOutR || (st.go && d > c.sprintHoldR);

    if (wantCloseSprint || wantEvadeSprint || wantReloadSprint || waitingForPack) {
      let gx, gy;
      if (wantReloadSprint || wantEvadeSprint) {
        const rocks = rocksNear(w, s, 26);
        let bestRock = null, bestScore = 1e9;
        for (const r of rocks) {
          const rdx = r.x - p.x, rdy = r.y - p.y, rL = Math.hypot(rdx, rdy) || 1;
          const sx = r.x + (rdx / rL) * (r.r + 4.5), sy = r.y + (rdy / rL) * (r.r + 4.5);
          const sc = Math.hypot(sx - s.x, sy - s.y);
          if (sc < bestScore) { bestScore = sc; bestRock = { x: sx, y: sy }; }
        }
        if (bestRock && c.rockDuckW > 1.0 && bestScore < 22) { gx = bestRock.x; gy = bestRock.y; }
        else {
          const radSign = wantReloadSprint ? 10 : -8;
          gx = s.x + (dx / d) * radSign + lx * side * 26;
          gy = s.y + (dy / d) * radSign + ly * side * 26;
        }
      } else {
        const extraWide = waitingForPack ? 14 : 0;
        gx = p.x + p.vx * c.flankLead + lx * side * (c.flankLat * latScale + extraWide);
        gy = p.y + p.vy * c.flankLead + ly * side * (c.flankLat * latScale + extraWide);
      }
      st.go = { x: gx, y: gy };
      st.freeUntil = Math.max(st.freeUntil, w.t + c.commitSec);
      return st.go;
    }
    if (w.t < st.freeUntil && st.go && d > 10) return st.go;
    st.go = null;
    return null;
  };

  const extraFn = (w, s, team, p) => {
    const rocks = c.rockDuckW > 0.25 ? rocksNear(w, s, 36) : [];
    const mates = team.filter(o => o !== s);
    const sp = Math.hypot(p.vx, p.vy), esc = Math.atan2(p.vy, p.vx);
    const sign = s.id % 2 === 0 ? 1 : -1;
    const myExpose = c.exposeW + (s.rank === 'rival' ? -1.4 * c.rivalOffset : 0);
    return (q, k, t, ex, ey) => {
      const rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6, a = Math.atan2(ry, rx);
      let J = 1.6 * ((r - c.ringR) / 9) ** 2;
      if (Math.abs(c.orbitV) > 2) { const vt = ((q.vx - p.vx) * -ry + (q.vy - p.vy) * rx) / r; J += 1.4 * ((vt - c.orbitV * sign) / 18) ** 2; }
      if (sp > 1.5 && Math.abs(c.cutAheadW) > 0.15) { const cosEsc = Math.cos(a - esc); J += Math.abs(c.cutAheadW) * 0.5 * (c.cutAheadW > 0 ? (1 - cosEsc) : (1 + cosEsc)); }
      if (Math.abs(c.spreadW) > 0.2 && mates.length > 0) { let sum = 0; for (const o of mates) { const da = wrap(a - Math.atan2(o.y - ey, o.x - ex)) / 0.85; sum += Math.exp(-0.5 * da * da); } J += c.spreadW * sum; }
      if (Math.abs(myExpose) > 0.2) { const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55; J += myExpose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off); }
      if (c.rockDuckW > 0.25 && rocks.length > 0) { let best = 0; for (const o of rocks) { const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1, e = (L - o.r - 5.0) / 4.5, hx = ex - o.x, hy = ey - o.y; best = Math.max(best, Math.exp(-0.5 * e * e) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1)); } J += c.rockDuckW * (1 - best); }
      return J;
    };
  };

  const base = today('shoal', { extra: extraFn, nose: noseFn });
  return {
    name: 'neon:' + arg,
    act(w, team) { base.act(w, team); },
    draw(ctx, w, { X, Y }) {
      ctx.save(); ctx.font = '10px monospace';
      for (const sh of w.ships) {
        const st = state.get(sh.id);
        if (!st || !sh.alive || !st.go) continue;
        ctx.strokeStyle = 'rgba(126,231,135,0.45)';
        ctx.beginPath(); ctx.moveTo(X(sh.x), Y(sh.y)); ctx.lineTo(X(st.go.x), Y(st.go.y)); ctx.stroke();
        ctx.fillStyle = '#7ee787';
        ctx.fillText('FREE', X(sh.x) + 10, Y(sh.y) + 3);
      }
      ctx.restore();
    },
  };
}
