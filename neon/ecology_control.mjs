// Experiment 3B: Paired Control + Hybrid MPC-Screened Salvage Ecology + Wrong-But-Winning Check.
// Tests: (1) salvage_pure vs control_no_salvage (Lead's control rule);
//        (2) salvage_hybrid (2 haulers + 2 lethal MPC screeners/harpooners);
//        (3) Wrong theory (`kite`, `circle`: fight whoever is closest) vs Right theory (`cut_tow`: dive past screeners onto active hauler).
import { writeFileSync } from 'node:fs';
import {
  DT, createWorld, step, foes, makePlanner, safety, perceive, gunner, tether,
  rocksNear, dist, headingOf, aimYaw, clamp, nose, wrap, clearLine
} from '../petri/core.mjs';
import { ALL_BOTS, getFullBot } from './common.mjs';

const TEST_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112];
const EXTRACT_R = 66;

// Right-theory player bot: ignores screeners, dives straight onto any enemy towing salvage (or nearest to a wreck)!
function makeCutTowBot() {
  const plan = makePlanner({ samples: 40 });
  let out = { thrust: 0, strafe: 0 }, target = null;
  return {
    name: 'cut_tow',
    act(w, h) {
      const all = foes(w);
      if (!all.length) { h.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; return; }
      // Target whoever holds a salvage tow rope first, else nearest to active wrecks, else nearest ship
      const haulers = w.tethers.filter(r => r.b.rank === 'salvage' || r.b.side === 1).map(r => r.a).filter(s => s.alive);
      if (haulers.length) {
        target = haulers.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
      } else if (w.tick % 15 === 0 || !target?.alive) {
        target = all.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);
      }
      const T = target, g = h.gun;
      const dx = T.x - h.x, dy = T.y - h.y, vx = T.vx - h.vx, vy = T.vy - h.vy;
      let tt = Math.hypot(dx, dy) / g.speed;
      for (let i = 0; i < 3; i++) tt = Math.hypot(dx + vx * tt, dy + vy * tt) / g.speed;
      const head = headingOf(T.x + vx * tt - h.x, T.y + vy * tt - h.y);
      if (w.tick % 5 === 0) {
        const rocks = rocksNear(w, h, 40);
        out = plan.solve(w, h, (q, k, t) => {
          const tx = T.x + T.vx * t, ty = T.y + T.vy * t;
          return 2.4 * ((Math.hypot(q.x - tx, q.y - ty) - 11) / 8) ** 2 + safety(q, k, h, rocks, []);
        }, q => headingOf(T.x - q.x, T.y - q.y));
      }
      h.cmd.thrust = out.thrust; h.cmd.strafe = out.strafe; h.cmd.yaw = aimYaw(h, head);
      h.cmd.fire = (g.kind !== 'heat' || g.heatNow < 85) && dist(h, T) < g.range * 0.9 && Math.abs(wrap(head - h.yaw)) < 0.09 && clearLine(w, h, T);
    }
  };
}

function makeSalvage(id, x, y) {
  return {
    id, side: 2, rank: 'salvage', cls: 'Salvage', alive: true, extracted: false,
    x, y, vx: 0, vy: 0, yaw: 0, yawRate: 0,
    d: { mass: 300, radius: 2.2, linearDrag: 0.45, maxSpeed: 22 }, pullX: 0, pullY: 0,
  };
}

function stepSalvagePhysics(w, wrecks) {
  for (const k of wrecks) { k.pullX = 0; k.pullY = 0; }
  for (const r of w.tethers) {
    if (r.b.rank === 'salvage' && r.b.alive) {
      const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
      if (L > r.len) {
        const nx = dx / L, ny = dy / L;
        const sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
        const pull = clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce);
        r.b.pullX -= nx * pull / r.b.d.mass;
        r.b.pullY -= ny * pull / r.b.d.mass;
      }
    }
  }
  const drag = 1 / (1 + 0.45 * DT);
  for (const k of wrecks) {
    if (!k.alive) continue;
    k.vx = k.vx * drag + k.pullX * DT;
    k.vy = k.vy * drag + k.pullY * DT;
    const sp = Math.hypot(k.vx, k.vy);
    if (sp > k.d.maxSpeed) { k.vx *= k.d.maxSpeed / sp; k.vy *= k.d.maxSpeed / sp; }
    k.x += k.vx * DT; k.y += k.vy * DT;
    for (const rock of rocksNear(w, k, k.d.radius)) {
      const dx = k.x - rock.x, dy = k.y - rock.y, L = Math.hypot(dx, dy) || 1e-6;
      const pen = rock.r + k.d.radius - L;
      if (pen <= 0) continue;
      const nx = dx / L, ny = dy / L;
      k.x += nx * pen; k.y += ny * pen;
      const vn = k.vx * nx + k.vy * ny;
      if (vn < 0) { k.vx -= 1.3 * vn * nx; k.vy -= 1.3 * vn * ny; }
    }
    if (Math.hypot(k.x, k.y) >= EXTRACT_R) {
      k.alive = false; k.extracted = true;
      w.events.push({ t: w.t, e: 'extract', id: k.id, x: k.x, y: k.y });
    }
  }
}

function rockSlide(w, s, ax, ay) {
  for (const k of rocksNear(w, s, 14)) {
    const rx = s.x - k.x, ry = s.y - k.y, L = Math.hypot(rx, ry) || 1e-6;
    const gap = L - k.r - s.d.radius;
    if (gap < 5.5) {
      const nx = rx / L, ny = ry / L;
      const push = (5.5 - gap) / 5.5 * 3.0;
      ax += nx * push; ay += ny * push;
      const sl = ((-ny) * ax + nx * ay) >= 0 ? 1 : -1;
      ax += (-ny) * sl * push * 0.5; ay += nx * sl * push * 0.5;
    }
  }
  return [ax, ay];
}

function driveSprint(s, ux, uy) {
  const L = Math.hypot(ux, uy) || 1;
  ux /= L; uy /= L;
  s.cmd.yaw = aimYaw(s, headingOf(ux, uy));
  const f = nose(s);
  s.cmd.thrust = clamp((f.x * ux + f.y * uy) * 1.4, -0.4, 1);
  s.cmd.strafe = clamp((f.y * ux - f.x * uy) * 1.1, -1, 1);
  s.cmd.fire = false;
}

function runVariant({ seed, botName, mode, seconds = 42, trace = 0 }) {
  // mode: 'salvage_hybrid' (2 haulers + 2 MPC screeners/harpooners) | 'control_no_salvage' (identical minus hauling/rescue)
  const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const bot = botName === 'cut_tow' ? makeCutTowBot() : getFullBot(botName);

  const crew0 = foes(w)[0];
  const baseAng = Math.atan2(crew0.y, crew0.x);
  const wrecks = [-0.30, 0.30].map((off, idx) => {
    const a = baseAng + off, R = 20 + idx * 4;
    const k = makeSalvage(100 + idx, Math.cos(a) * R, Math.sin(a) * R);
    for (const r of rocksNear(w, k, 4)) {
      const L = dist(k, r) || 1;
      k.x = r.x + (k.x - r.x) / L * (r.r + 5);
      k.y = r.y + (k.y - r.y) / L * (r.r + 5);
    }
    return k;
  });

  const minds = new Map();
  const getMind = s => {
    let m = minds.get(s.id);
    if (!m) minds.set(s.id, m = { plan: makePlanner({ samples: 36 }), out: { thrust: 0, strafe: 0 }, path: null, hCd: 0, rope: null, flying: null });
    return m;
  };
  let escapedCrew = 0, rescuedMates = 0, heroHarpoons = 0;
  const frames = [];
  const enableSalvage = mode === 'salvage_hybrid';

  while (w.t < seconds && w.hero.alive && foes(w).length > 0) {
    const alive = foes(w);
    const liveWrecks = wrecks.filter(k => k.alive);
    const deadCrew = 4 - alive.length;
    const moraleBroken = enableSalvage && deadCrew >= 2;

    for (const s of alive) {
      const m = getMind(s);
      m.hCd = Math.max(0, m.hCd - DT);
      if (m.rope && !w.tethers.includes(m.rope)) m.rope = null;
      const crippled = enableSalvage && s.hull < s.d.hull * 0.42;
      const rOrigin = Math.hypot(s.x, s.y);

      if (enableSalvage && rOrigin >= EXTRACT_R + 4 && (liveWrecks.length === 0 || moraleBroken || crippled)) {
        if (crippled) rescuedMates++;
        escapedCrew++;
        s.alive = false;
        continue;
      }

      const p = perceive(w, s);
      const myTether = w.tethers.find(r => r.a === s);
      const isHauler = enableSalvage && (s.id === 3 || s.id === 4); // 2 minions haul wrecks/wounded; Rival + Minion #2 screen & harpoon!

      if (crippled) {
        const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
        const [ax, ay] = rockSlide(w, s, (s.x - p.x) / dp, (s.y - p.y) / dp);
        driveSprint(s, ax, ay);
        s.cmd.thrust *= 0.45; s.cmd.strafe *= 0.45;
        continue;
      }

      if (enableSalvage && myTether && (myTether.b.rank === 'salvage' || myTether.b.side === 1)) {
        const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
        const [ax, ay] = rockSlide(w, s, 0.75 * s.x / (rOrigin || 1) + 0.45 * (s.x - p.x) / dp, 0.75 * s.y / (rOrigin || 1) + 0.45 * (s.y - p.y) / dp);
        driveSprint(s, ax, ay);
        continue;
      }

      const untowedCrippled = enableSalvage ? alive.find(o => o !== s && o.hull < o.d.hull * 0.42 && !w.tethers.some(r => r.b === o)) : null;
      if (moraleBroken || (enableSalvage && liveWrecks.length === 0)) {
        if (untowedCrippled && dist(s, untowedCrippled) < 26 && !moraleBroken) {
          if (dist(s, untowedCrippled) < 9.5 && m.hCd <= 0) {
            tether(w, s, untowedCrippled, { len: 6.5, reel: 0.4, min: 5, snap: 12, seconds: 18 });
            m.hCd = 3;
          } else {
            const [ax, ay] = rockSlide(w, s, untowedCrippled.x - s.x, untowedCrippled.y - s.y);
            driveSprint(s, ax, ay);
          }
          continue;
        }
        const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
        const [ax, ay] = rockSlide(w, s, (s.x - p.x) / dp + 0.5 * s.x / (rOrigin || 1), (s.y - p.y) / dp + 0.5 * s.y / (rOrigin || 1));
        driveSprint(s, ax, ay);
        continue;
      }

      if (isHauler && (untowedCrippled || liveWrecks.length > 0)) {
        const targetObj = untowedCrippled ?? liveWrecks.find(k => !w.tethers.some(r => r.b === k)) ?? liveWrecks[0];
        if (dist(s, targetObj) < 9.5 && m.hCd <= 0) {
          tether(w, s, targetObj, { len: 6.8, reel: 0.3, min: 5, snap: 12, seconds: 25 });
          m.hCd = 3;
        } else {
          const [ax, ay] = rockSlide(w, s, targetObj.x - s.x, targetObj.y - s.y);
          driveSprint(s, ax, ay);
        }
        continue;
      }

      // Lethal MPC Screener / Harpooner (used by screeners in salvage_hybrid AND by ALL 4 ships in control_no_salvage!)
      const activeHaul = enableSalvage ? w.tethers.find(r => r.b.rank === 'salvage' || r.b.side === 1) : null;
      const protectObj = activeHaul?.b ?? (enableSalvage ? liveWrecks[0] : null);
      const dHero = dist(s, p);

      // Dodgeable slip-harpoon when contesting near haul (or in control, contesting close-in)
      if (m.flying && (m.flying.t -= DT) <= 0) {
        const f = m.flying; m.flying = null;
        if (Math.hypot(w.hero.x - f.x, w.hero.y - f.y) < 3.2 && clearLine(w, s, w.hero)) {
          m.rope = tether(w, s, w.hero, { seconds: 10, reel: 1.5, min: 8, slip: 1.1 });
          heroHarpoons++;
        }
      }
      if (!m.rope && !m.flying && m.hCd <= 0 && s.seesFoe && dHero < 22 && dHero > 5 && (!protectObj || dist(p, protectObj) < 38)) {
        const ft = dHero / 55;
        m.flying = { t: ft, x: p.x + p.vx * ft, y: p.y + p.vy * ft };
        m.hCd = 7.0;
      }

      if ((w.tick + s.id * 2) % 6 === 0) {
        const rocks = rocksNear(w, s, 38);
        const mates = alive.filter(o => o !== s).map(o => minds.get(o.id)).filter(o => o?.path);
        m.out = m.plan.solve(w, s, (q, k, t) => {
          const ex = p.x + p.vx * t, ey = p.y + p.vy * t;
          const rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
          let J = 2.0 * ((r - 17) / 8) ** 2;
          // Interpose between hero and haul when salvage drive is on
          if (protectObj) {
            const gx = ex * 0.6 + protectObj.x * 0.4, gy = ey * 0.6 + protectObj.y * 0.4;
            J += 1.8 * (Math.hypot(q.x - gx, q.y - gy) / 14) ** 2;
          }
          // Spread around hero
          const a = Math.atan2(ry, rx);
          for (const o of mates) {
            const gp = o.path[Math.min(k, o.path.length - 1)];
            const da = wrap(a - Math.atan2(gp.y - ey, gp.x - ex)) / 0.8;
            J += 2.2 * Math.exp(-0.5 * da * da);
          }
          // Evade hero nose slightly
          const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
          J += 2.0 * clamp((40 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off);
          return J + safety(q, k, s, rocks, mates);
        }, q => headingOf(p.x - q.x, p.y - q.y));
        m.path = m.out.path;
      }
      s.cmd.thrust = m.out.thrust; s.cmd.strafe = m.out.strafe;
      gunner(w, s);
    }

    if (foes(w).length === 0) break;
    bot.act(w, w.hero);
    step(w);
    stepSalvagePhysics(w, wrecks);

    if (trace && w.tick % trace === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0] : null),
        wrecks: wrecks.map(k => k.alive ? [+k.x.toFixed(2), +k.y.toFixed(2)] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.b.rank]),
      });
    }
  }

  const extracted = wrecks.filter(k => k.extracted).length;
  const crewKilled = w.ships.filter(s => s.side === 1 && !s.alive).length - escapedCrew;
  const playerWonObjective = w.hero.alive && extracted === 0;
  return {
    seed, botName, mode,
    heroAlive: w.hero.alive, heroDied: !w.hero.alive,
    playerWonObjective, extracted, crewKilled, escapedCrew, rescuedMates, heroHarpoons,
    taken: +w.hero.taken.toFixed(1), t: +w.t.toFixed(2),
    rocks: trace ? [...w.cells.values()].flat() : undefined,
    ranks: trace ? w.ships.map(s => s.rank) : undefined,
    frames: trace ? frames : undefined,
  };
}

const botsToTest = [...ALL_BOTS, 'cut_tow'];
const out = { salvage_hybrid: {}, control_no_salvage: {} };

for (const mode of ['salvage_hybrid', 'control_no_salvage']) {
  console.log(`\n=== ${mode} (${TEST_SEEDS.length} unseen seeds) ===`);
  for (const botName of botsToTest) {
    const runs = TEST_SEEDS.map(seed => runVariant({ seed, botName, mode, trace: (seed === 103 && ['kite', 'circle', 'cut_tow'].includes(botName)) ? 5 : 0 }));
    const n = runs.length;
    const mean = fn => +(runs.reduce((s, r) => s + fn(r), 0) / n).toFixed(2);
    out[mode][botName] = {
      heroAlive: mean(r => r.heroAlive ? 1 : 0),
      heroDied: mean(r => r.heroDied ? 1 : 0),
      wonObjective: mean(r => r.playerWonObjective ? 1 : 0),
      wrecksStolen: mean(r => r.extracted),
      crewKilled: mean(r => r.crewKilled),
      crewEscaped: mean(r => r.escapedCrew),
      rescuedTotal: runs.reduce((s, r) => s + r.rescuedMates, 0),
      harpoons: mean(r => r.heroHarpoons),
      taken: mean(r => r.taken),
    };
    const m = out[mode][botName];
    console.log(
      `  ${botName.padEnd(8)} alive=${(m.heroAlive*100).toFixed(0).padStart(3)}%  objWin=${(m.wonObjective*100).toFixed(0).padStart(3)}%  stolen=${m.wrecksStolen.toFixed(2)}/2  killed=${m.crewKilled.toFixed(1)}  esc=${m.crewEscaped.toFixed(1)}  taken=${m.taken.toFixed(1).padStart(5)}`
    );
    const tr = runs.find(r => r.frames);
    if (tr) writeFileSync(new URL(`./trace_${mode}_${botName}.json`, import.meta.url), JSON.stringify(tr));
  }
}
writeFileSync(new URL('./ecology_control_results.json', import.meta.url), JSON.stringify(out, null, 2));
console.log('\nSaved ecology_control_results.json');
