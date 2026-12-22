// Experiment 3: Non-Kill Ecological Stake ("Salvage & Wounded-Tow" via real Petri tether() physics).
// Shoal crew optimize salvage extraction + rescuing wounded family + avoiding crew loss (Leeson's pirates + Feinerman's ants).
// Zero scripted combat formations: they only fight or harpoon the player when the player threatens the haul.
import { writeFileSync } from 'node:fs';
import {
  DT, createWorld, step, foes, perceive, gunner, tether,
  rocksNear, dist, headingOf, aimYaw, clamp, nose, clearLine
} from '../petri/core.mjs';
import { ALL_BOTS, getFullBot } from './common.mjs';

const TEST_SEEDS = [101, 102, 103, 104, 105, 106, 107, 108, 109, 110];
const EXTRACT_R = 66;

// Create salvage bodies that obey Petri's exact tether() interface (x, y, vx, vy, alive, id, d:{mass, radius}, pullX, pullY)
function makeSalvage(w, id, x, y) {
  return {
    id, side: 2, rank: 'salvage', cls: 'Salvage', alive: true, extracted: false,
    x, y, vx: 0, vy: 0, yaw: 0, yawRate: 0,
    d: { mass: 320, radius: 2.2, linearDrag: 0.45, maxSpeed: 22 },
    pullX: 0, pullY: 0,
  };
}

function stepSalvagePhysics(w, wrecks) {
  // Apply tether forces on wrecks too (core.mjs tetherForces only resets w.ships, so we mirror tether pull on wrecks!)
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
      k.alive = false;
      k.extracted = true;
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

export function runEcologyFight({ seed, botName, seconds = 45, trace = 0 }) {
  const w = createWorld({ seed, density: 0.35, team: { faction: 'shoal', minions: 3, rivals: 1 } });
  const bot = getFullBot(botName);

  // Place 2 salvage wrecks between player (0,0) and crew spawn
  const crew0 = foes(w)[0];
  const baseAng = Math.atan2(crew0.y, crew0.x);
  const wrecks = [-0.32, 0.32].map((off, idx) => {
    const a = baseAng + off, R = 21 + idx * 4;
    const k = makeSalvage(w, 100 + idx, Math.cos(a) * R, Math.sin(a) * R);
    for (const r of rocksNear(w, k, 4)) {
      const L = dist(k, r) || 1;
      k.x = r.x + (k.x - r.x) / L * (r.r + 5);
      k.y = r.y + (k.y - r.y) / L * (r.r + 5);
    }
    return k;
  });

  const harpoonCd = new Map(); // per-ship harpoon cooldown
  let rescuedMates = 0, escapedCrew = 0, heroHarpoons = 0, towHooks = 0;
  const frames = [];

  while (w.t < seconds && w.hero.alive && foes(w).length > 0) {
    // Check if all alive foes have escaped beyond extraction rim (when either all salvage gone or crew broke)
    const alive = foes(w);
    const liveWrecks = wrecks.filter(k => k.alive);
    const deadCrew = 4 - alive.length;
    const moraleBroken = deadCrew >= 2; // Leeson's loss-aversion cutoff: stop dying over scrap

    for (const s of alive) {
      const cd = Math.max(0, (harpoonCd.get(s.id) ?? 0) - DT);
      harpoonCd.set(s.id, cd);
      const hpFrac = (s.hull + s.shield) / Math.max(1, s.d.hull + s.d.shield);
      const crippled = s.hull < s.d.hull * 0.42;

      // Has ship escaped past extraction rim once loot is gone or it is fleeing?
      const rOrigin = Math.hypot(s.x, s.y);
      if (rOrigin >= EXTRACT_R + 4 && (liveWrecks.length === 0 || moraleBroken || crippled)) {
        if (crippled) rescuedMates++;
        escapedCrew++;
        s.alive = false;
        w.events.push({ t: w.t, e: 'escape', id: s.id, crippled });
        continue;
      }

      const p = perceive(w, s);
      const myTether = w.tethers.find(r => r.a === s);
      const beingTowed = w.tethers.find(r => r.b === s);

      // 1. Crippled ship: cut engines and try to limp outward (waits/drifts if being towed)
      if (crippled) {
        const outX = s.x - p.x, outY = s.y - p.y;
        const [ax, ay] = rockSlide(w, s, outX / (Math.hypot(outX, outY) || 1), outY / (Math.hypot(outX, outY) || 1));
        driveSprint(s, ax, ay);
        // Crippled engine penalty (45% thrust)
        s.cmd.thrust *= 0.45;
        s.cmd.strafe *= 0.45;
        continue;
      }

      // 2. If already towing a salvage wreck or crippled mate: haul outward (posture debt: nose points outward, can't shoot!)
      if (myTether && (myTether.b.rank === 'salvage' || myTether.b.side === 1)) {
        // Haul away from perceived player and outward from origin
        const ux1 = s.x / (rOrigin || 1), uy1 = s.y / (rOrigin || 1);
        const dp = Math.hypot(s.x - p.x, s.y - p.y) || 1;
        const ux2 = (s.x - p.x) / dp, uy2 = (s.y - p.y) / dp;
        const [ax, ay] = rockSlide(w, s, ux1 * 0.7 + ux2 * 0.5, uy1 * 0.7 + uy2 * 0.5);
        driveSprint(s, ax, ay);
        continue;
      }

      // 3. Morale broken or all salvage already extracted: flee unless rescuing an untowed crippled mate!
      const untowedCrippled = alive.find(o => o !== s && o.hull < o.d.hull * 0.42 && !w.tethers.some(r => r.b === o));
      if (moraleBroken || liveWrecks.length === 0) {
        if (untowedCrippled && dist(s, untowedCrippled) < 28 && !moraleBroken) {
          // Dash to hook wounded friend!
          if (dist(s, untowedCrippled) < 9.5 && cd <= 0) {
            tether(w, s, untowedCrippled, { len: 6.5, reel: 0.4, min: 5, snap: 12, seconds: 18 });
            harpoonCd.set(s.id, 3.0);
            towHooks++;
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

      // 4. Ecological division of labor without roles:
      //    Priority A: rescue any untowed crippled mate (if I'm closest free ship)
      if (untowedCrippled) {
        if (dist(s, untowedCrippled) < 9.5 && cd <= 0) {
          tether(w, s, untowedCrippled, { len: 6.5, reel: 0.4, min: 5, snap: 12, seconds: 18 });
          harpoonCd.set(s.id, 3.0);
          towHooks++;
        } else {
          const [ax, ay] = rockSlide(w, s, untowedCrippled.x - s.x, untowedCrippled.y - s.y);
          driveSprint(s, ax, ay);
        }
        continue;
      }

      //    Priority B: Minions grab unhooked salvage (or help pull a hooked salvage if player isn't threatening)
      const activeHaul = w.tethers.find(r => r.b.rank === 'salvage' || r.b.side === 1);
      const haulThreatened = activeHaul && dist(p, activeHaul.b) < 34;
      const unhookedWreck = liveWrecks.find(k => !w.tethers.some(r => r.b === k));

      const shouldHaul = (s.rank === 'minion') && (unhookedWreck || (!haulThreatened && liveWrecks.length > 0 && w.tethers.filter(r => r.b === liveWrecks[0]).length < 2));
      if (shouldHaul) {
        const targetWreck = unhookedWreck ?? liveWrecks[0];
        const dw = dist(s, targetWreck);
        if (dw < 9.5 && cd <= 0) {
          tether(w, s, targetWreck, { len: 6.8, reel: 0.3, min: 5, snap: 12, seconds: 25 });
          harpoonCd.set(s.id, 3.0);
          towHooks++;
        } else {
          const [ax, ay] = rockSlide(w, s, targetWreck.x - s.x, targetWreck.y - s.y);
          driveSprint(s, ax, ay);
        }
        continue;
      }

      //    Priority C: Screen / interpose between player and the active haul (or nearest wreck)!
      //    Only fight because the player is near our loot/haul!
      const protectObj = activeHaul?.b ?? liveWrecks[0];
      const dpObj = dist(p, protectObj);
      if (dpObj > 42 && !s.seesFoe) {
        // Player isn't even contesting — grab salvage too!
        const dw = dist(s, protectObj);
        if (dw < 9.5 && cd <= 0) {
          tether(w, s, protectObj, { len: 6.8, reel: 0.3, min: 5, snap: 12, seconds: 25 });
          harpoonCd.set(s.id, 3.0);
          towHooks++;
        } else {
          const [ax, ay] = rockSlide(w, s, protectObj.x - s.x, protectObj.y - s.y);
          driveSprint(s, ax, ay);
        }
        continue;
      }

      // Interpose on the line between player and protectObj, OR if already harpooned player, pull them AWAY from haul!
      const heroTether = w.tethers.find(r => r.a === s && r.b === w.hero);
      if (heroTether) {
        // Drag the tethered player AWAY from the haul (perpendicular + opposite to haul escape)!
        const awayX = s.x - protectObj.x, awayY = s.y - protectObj.y;
        const L = Math.hypot(awayX, awayY) || 1;
        const [ax, ay] = rockSlide(w, s, awayX / L, awayY / L);
        driveSprint(s, ax, ay);
        continue;
      }

      // Screen position: midpoint biased toward player so we block the chase lane
      const gx = p.x * 0.65 + protectObj.x * 0.35;
      const gy = p.y * 0.65 + protectObj.y * 0.35;
      const dHero = dist(s, p);
      // Harpoon player if they're chasing close to the haul!
      if (s.seesFoe && dHero < 16 && dHero > 5 && dpObj < 32 && cd <= 0 && !w.tethers.some(r => r.b === w.hero)) {
        tether(w, s, w.hero, { len: dHero, reel: 0, min: 7, stiffness: 900, damping: 120, maxForce: 5200, snap: 10, seconds: 5.5 });
        harpoonCd.set(s.id, 8.0);
        heroHarpoons++;
      }

      const [ax, ay] = rockSlide(w, s, gx - s.x, gy - s.y);
      const aL = Math.hypot(ax, ay) || 1;
      const ux = ax / aL, uy = ay / aL;
      if (dHero > 26) {
        driveSprint(s, ux, uy);
      } else {
        gunner(w, s);
        const f = nose(s);
        s.cmd.thrust = clamp((f.x * ux + f.y * uy) * 1.4, -1, 1);
        s.cmd.strafe = clamp((f.y * ux - f.x * uy) * 1.4, -1, 1);
      }
    }

    if (foes(w).length === 0) break;
    bot.act(w, w.hero);
    step(w);
    stepSalvagePhysics(w, wrecks);

    if (trace && w.tick % trace === 0) {
      frames.push({
        t: +w.t.toFixed(2),
        s: w.ships.map(s => s.alive ? [+s.x.toFixed(2), +s.y.toFixed(2), +s.yaw.toFixed(3), s.cmd.fire ? 1 : 0, +(s.hull / s.d.hull).toFixed(2)] : null),
        wrecks: wrecks.map(k => k.alive ? [+k.x.toFixed(2), +k.y.toFixed(2)] : null),
        tethers: w.tethers.map(r => [+r.a.x.toFixed(2), +r.a.y.toFixed(2), +r.b.x.toFixed(2), +r.b.y.toFixed(2), r.b.rank]),
      });
    }
  }

  const extracted = wrecks.filter(k => k.extracted).length;
  const crewKilled = w.ships.filter(s => s.side === 1 && !s.alive).length - escapedCrew;
  // Player truly "wins" the ecological encounter only if alive AND stopped at least 1 salvage wreck from being stolen (or killed crew before extraction)
  const playerStoppedLoot = w.hero.alive && extracted === 0;
  const crewSuccess = !w.hero.alive || extracted >= 1;

  return {
    seed, botName,
    heroAlive: w.hero.alive,
    heroDied: !w.hero.alive,
    taken: +w.hero.taken.toFixed(1),
    t: +w.t.toFixed(2),
    extracted, totalWrecks: wrecks.length,
    crewKilled, escapedCrew, rescuedMates,
    heroHarpoons, towHooks,
    playerStoppedLoot, crewSuccess,
    rocks: trace ? [...w.cells.values()].flat() : undefined,
    ranks: trace ? w.ships.map(s => s.rank) : undefined,
    frames: trace ? frames : undefined,
  };
}

// Execute when run directly
if (process.argv[1]?.endsWith('ecology_test.mjs')) {
  const summary = {};
  console.log('=== Experiment 3: Non-Kill Salvage & Wounded-Tow Ecology (seeds 101..110) ===');
  for (const botName of ALL_BOTS) {
    const runs = TEST_SEEDS.map(seed => runEcologyFight({ seed, botName, seconds: 45, trace: seed === 103 ? 5 : 0 }));
    const n = runs.length;
    const mean = fn => +(runs.reduce((s, r) => s + fn(r), 0) / n).toFixed(2);
    summary[botName] = {
      heroAliveRate: mean(r => r.heroAlive ? 1 : 0),
      stoppedAllLootRate: mean(r => r.playerStoppedLoot ? 1 : 0),
      wrecksStolenMean: mean(r => r.extracted),
      crewKilledMean: mean(r => r.crewKilled),
      crewEscapedMean: mean(r => r.escapedCrew),
      rescuedMatesTotal: runs.reduce((s, r) => s + r.rescuedMates, 0),
      heroHarpoonsMean: mean(r => r.heroHarpoons),
      meanTaken: mean(r => r.taken),
      meanTime: mean(r => r.t),
    };
    const m = summary[botName];
    console.log(
      `  ${botName.padEnd(7)} heroAlive=${(m.heroAliveRate*100).toFixed(0).padStart(3)}%  stoppedLoot=${(m.stoppedAllLootRate*100).toFixed(0).padStart(3)}%  stolen=${m.wrecksStolenMean.toFixed(2)}/2  killed=${m.crewKilledMean.toFixed(1)}  escaped=${m.crewEscapedMean.toFixed(1)}  harpoons=${m.heroHarpoonsMean.toFixed(1)}  taken=${m.meanTaken.toFixed(1).padStart(5)}`
    );
    // Save seed 103 trace for circle, kite, rush for visualization
    if (['circle', 'kite', 'rush'].includes(botName)) {
      const tr = runs.find(r => r.seed === 103);
      writeFileSync(new URL(`./trace_ecology_${botName}.json`, import.meta.url), JSON.stringify(tr));
    }
  }
  writeFileSync(new URL('./ecology_results.json', import.meta.url), JSON.stringify(summary, null, 2));
}
