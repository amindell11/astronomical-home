// Exports Round 2 evolved nose-free champions and Gen-15 live-drift clans into a standalone
// browser-flyable Petri brain: neon/brains/cultural_clans.mjs (built directly on today('shoal', { extra, nose })).
import { readFileSync, writeFileSync } from 'node:fs';

const drift = JSON.parse(readFileSync(new URL('./live_cultural_drift_results.json', import.meta.url), 'utf8'));
const nf = JSON.parse(readFileSync(new URL('./nosefree_results.json', import.meta.url), 'utf8'));

const bestNf = nf.bestEvoSeed === 1337 ? nf.run1337.best.g : nf.run42.best.g;
const bestNfKey = nf.bestEvoSeed === 1337 ? 'noseFree_1337' : 'noseFree_42';
const bestNfStats = nf.valResults[bestNfKey];

const genomes = {
  clan_kite: drift.clans.clan_kite.champion.map(v => +v.toFixed(4)),
  clan_rush: drift.clans.clan_rush.champion.map(v => +v.toFixed(4)),
  clan_circle: drift.clans.clan_circle.champion.map(v => +v.toFixed(4)),
  nosefree_kite: bestNf.map(v => +v.toFixed(4)),
};

const variants = [
  {
    arg: 'clan_kite',
    label: 'Neon R2 · Shoal Clan K (15 Live Gens vs Kite)',
    note: `Descended from shared Gen-0 ancestor after 15 real generations fighting kite (identical Shoal hulls, no harpoons): ${drift.clans.clan_kite.desc}`,
    ships: 'shoal',
  },
  {
    arg: 'clan_rush',
    label: 'Neon R2 · Shoal Clan R (15 Live Gens vs Rush)',
    note: `Descended from exact same Gen-0 ancestor after 15 real generations fighting rush: ${drift.clans.clan_rush.desc}`,
    ships: 'shoal',
  },
  {
    arg: 'clan_circle',
    label: 'Neon R2 · Shoal Clan C (15 Live Gens vs Circle)',
    note: `Descended from exact same Gen-0 ancestor after 15 real generations fighting circle: ${drift.clans.clan_circle.desc}`,
    ships: 'shoal',
  },
  {
    arg: 'nosefree_kite',
    label: 'Neon R2 · Nose-Free Evolved vs Kite (Pure Guns)',
    note: `Best pure-combat nose-free Shoal evolved directly vs kite (20 unseen seeds: kite win ${Math.round(bestNfStats.kite.heroWin * 100)}%, taken ${bestNfStats.kite.taken}).`,
    ships: 'shoal',
  },
];

const code = `// Browser-flyable Round 2 Shoal clans descended from real 15-generation live-fight cultural drift
// plus nose-free pure-combat evolution, built directly on today('shoal', { extra, nose }).
// Press Tab to inspect nose-free sprint waypoints.
import { clamp, wrap, headingOf, rocksNear } from '../../petri/core.mjs';
import today from '../../petri/brains/today.mjs';

const GENOMES = ${JSON.stringify(genomes, null, 2)};

export const variants = ${JSON.stringify(variants, null, 2)};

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
`;

writeFileSync(new URL('./brains/cultural_clans.mjs', import.meta.url), code);
console.log('Exported neon/brains/cultural_clans.mjs with variants:', variants.map(v => v.arg).join(', '));
