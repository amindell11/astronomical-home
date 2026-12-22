// Exports the top validated MAP-Elites champions into a standalone browser-flyable Petri brain: neon/brains/qd_elites.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { describeGenomeMpc } from './common_mpc.mjs';

const val = JSON.parse(readFileSync(new URL('./validation_mpc.json', import.meta.url), 'utf8'));
const byKey42 = Object.fromEntries(val.val42.evaluated.map(c => [c.key, c]));
const byKey1337 = Object.fromEntries(val.val1337.evaluated.map(c => [c.key, c]));
const hl = val.highlights;

const picks = [];
const add = (arg, label, key, seed = 42) => {
  const src = seed === 1337 ? byKey1337 : byKey42;
  if (!key || !src[key]) return;
  const c = src[key];
  picks.push({
    arg, label, key, seed,
    genome: c.genome.map(v => +v.toFixed(4)),
    note: `Seed ${seed} Cell (${key}) CF=${c.testAllCF} R=${c.testAllRange} | vs circle=${Math.round(c.perBot.circle.heroWin*100)}% kite=${Math.round(c.perBot.kite.heroWin*100)}% rush=${Math.round(c.perBot.rush.heroWin*100)}% cover*=${Math.round(c.perBot.cover.heroWin*100)}%`,
    desc: describeGenomeMpc(c.genome),
  });
};

add('kite_hunter', 'Neon · QD Kite-Hunter (2,1 seed 1337)', '2,1', 1337);
add('pincer', 'Neon · QD Crossfire-Pincer (1,0)', '1,0', 42);
add('anvil_hammer', 'Neon · QD Sprint-Cover & Relay (4,0)', '4,0', 42);
add('bait_hook', 'Neon · QD Mate-in-Nose Rock-Dragger (2,2)', '2,2', 42);
add('pure_guns', 'Neon · QD Pure-Guns Standoff (0,3 No Harpoon)', '0,3', 42);

const code = `// Browser-flyable Petri brains exported directly from Neon's validated MAP-Elites archive (evoSeed=42).
// Press Tab in Petri to see each ship's live committed phase (P0/P1) and harpoon state.
import {
  DT, makePlanner, safety, perceive, gunner, tether, rocksNear, dist, headingOf, aimYaw, wrap, clamp, clearLine
} from '../../petri/core.mjs';

const ARCHIVE = ${JSON.stringify(Object.fromEntries(picks.map(p => [p.arg, p.genome])), null, 2)};

export const variants = ${JSON.stringify(picks.map(p => ({ arg: p.arg, label: p.label, note: p.note, ships: 'shoal' })), null, 2)};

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

export default function qdElites(arg = '${picks[0]?.arg ?? 'kite_hunter'}') {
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
        ctx.fillText(\`P\${m.phase}\${m.rope ? '+HOOK' : ''}\`, X(sh.x) + 12, Y(sh.y) + 4);
      }
      ctx.restore();
    },
  };
}
`;

writeFileSync(new URL('./brains/qd_elites.mjs', import.meta.url), code);
console.log('Exported neon/brains/qd_elites.mjs with variants:', picks.map(p => p.arg).join(', '));
