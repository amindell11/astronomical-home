// Shoal · Your Last Hull (Round 4 — "Go Somewhere Strange", embodying Wonder's #2 loss):
// The Shoal pack salvaged YOUR OWN dead Vanguard from your previous death — your cyan hull silhouette,
// your 215 t mass and 210.8 rotational inertia, your frontal shield plate, and YOUR OWN weapon
// (Lasers 58 u, TurboLasers 40 u, or Rippers 30 u) bolted onto the leader's prow.
// Two ways it enters the fight + four exact controls:
//   - trophy_worn:        Shoal leader arrives wearing your cyan Vanguard prow (shield + your weapon + 430 t / I=793).
//                         Kill the carrier from behind to pop your hull free and reclaim it.
//   - trophy_race:        Your dead cyan Vanguard starts drifting 20 u out on the field. Back off and they rope your
//                         own wreck, winch it onto their prow, and turn your own weapon against you mid-fight.
//   - trophy_shield_only: Control — leader wears your cyan prow shield + mass/inertia, without your gun firing.
//   - trophy_gun_only:    Control — leader carries your bolted weapon + mass/inertia, without the cyan prow shield.
//   - trophy_minion:      Control — leader wears a dead Shoal minion (30 u Ripper, I=682) instead of your Vanguard.
//   - combat_only:        Control — same pack, no trophy hull and no dead-mate welding.
import {
  DT, SHIPS, GUNS, rocksNear, dist, clamp, wrap, headingOf, aimYaw, nose, tether, perceive
} from '../../petri/core.mjs';
import scrapWeld, { attachPhysicalWeld, weldWorldPos, tickBoltedGun, WELD_SLOTS, TOW_DIST, CLEAR_R } from './scrap_weld.mjs';

export const variants = [
  {
    arg: 'trophy_worn',
    label: 'Shoal · Wearing Your Last Hull',
    note: 'The pack leader arrives with your cyan ship from your last death bolted to its prow. Your own paint stops front shots and your own gun shoots back. Kill it from behind to reclaim your hull.',
    ships: 'shoal',
  },
  {
    arg: 'trophy_race',
    label: 'Shoal · Racing for Your Last Hull',
    note: 'Your wrecked cyan ship from your last death drifts nearby. Back off and the pack ropes it, winches it onto their prow, and turns your own weapon against you.',
    ships: 'shoal',
  },
  {
    arg: 'trophy_shield_only',
    label: 'Shoal · Your Hull (Shield Only)',
    note: 'Control: leader wears your dead cyan hull as a prow shield with real mass and inertia, without firing your gun.',
    ships: 'shoal',
  },
  {
    arg: 'trophy_gun_only',
    label: 'Shoal · Your Hull (Gun Only)',
    note: 'Control: leader carries your bolted weapon with real mass and inertia, without your prow shield stopping shots.',
    ships: 'shoal',
  },
  {
    arg: 'trophy_minion',
    label: 'Shoal · Wearing a Dead Mate',
    note: 'Control: leader arrives wearing a dead Shoal wingmate (short-range Ripper) instead of your ship.',
    ships: 'shoal',
  },
  {
    arg: 'combat_only',
    label: 'Shoal · Pack Hunt (No Trophy)',
    note: 'Control: identical Shoal pack with no trophy hull on the field.',
    ships: 'shoal',
  },
];

const HERO_HULL = [[0, 1.7], [1.3, -1.0], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1.0]];

export default function trophyHull(arg = 'trophy_worn', opts = {}) {
  const isRace = arg === 'trophy_race';
  const isWorn = arg === 'trophy_worn' || arg === 'trophy_shield_only' || arg === 'trophy_gun_only' || arg === 'trophy_minion';
  const isMinionCtrl = arg === 'trophy_minion';
  const enableShield = arg === 'trophy_worn' || arg === 'trophy_race' || arg === 'trophy_shield_only' || arg === 'trophy_minion';
  const enableGun = arg === 'trophy_worn' || arg === 'trophy_race' || arg === 'trophy_gun_only' || arg === 'trophy_minion';
  const isCombat = arg === 'combat_only';

  // Use scrap_weld's stall-free flight brain (`combat_only` for worn/controls so no extra corpse noise confounds the trophy test;
  // `weld` for `trophy_race` so the pack actively ropes and winches your drifting hull onto their prow!)
  const base = scrapWeld(isRace ? 'weld' : 'combat_only', { wHome: 0 });

  let initDone = false;
  let trophyCarrierId = null;
  let trophyReclaimed = false;
  let trophyWeldedInRace = false;
  let reclaimedWreck = null; // loose cyan hull popped off when the carrier dies!
  let trophyGunShots = 0;
  let trophyBlocks = 0;

  function makePlayerTrophyCousin(w, x, y) {
    const hDef = SHIPS[w.hero.cls] ?? SHIPS.Vanguard;
    const gunName = opts.trophyGun ?? w.hero.gun.name;
    return {
      id: 901,
      side: 2,
      rank: 'salvage',
      kind: 'trophy',
      isTrophy: true,
      cls: w.hero.cls,
      gunName,
      inertia: hDef.inertia,
      alive: true,
      welded: false,
      extracted: false,
      towedDist: 0,
      hitFlash: 0,
      x, y,
      vx: 0, vy: 0,
      yaw: headingOf(-x, -y),
      yawRate: 0,
      d: { mass: hDef.mass, radius: hDef.radius * 1.12, linearDrag: 0.42, maxSpeed: 24 },
      pullX: 0, pullY: 0,
    };
  }

  return {
    name: 'shoal:' + arg,
    stats: () => ({
      ...base.stats(),
      trophyCarrierId,
      trophyReclaimed,
      trophyWeldedInRace,
      trophyGunShots,
      trophyBlocks,
    }),
    act(w, team) {
      if (!initDone && team.length) {
        initDone = true;
        const leader = team.find(s => s.rank === 'rival') ?? team[0];
        if (isWorn && leader) {
          const hDef = isMinionCtrl ? SHIPS.ValisMinion : (SHIPS[w.hero.cls] ?? SHIPS.Vanguard);
          const gunName = isMinionCtrl ? 'LightRippers' : (opts.trophyGun ?? w.hero.gun.name);
          attachPhysicalWeld(w, leader, {
            id: 901,
            cls: isMinionCtrl ? 'ValisMinion' : w.hero.cls,
            gunName,
            vx: leader.vx, vy: leader.vy, yawRate: leader.yawRate,
            inertia: hDef.inertia,
            d: { mass: hDef.mass },
          }, { enableShield, enableGun });
          const wld = leader.welds[leader.welds.length - 1];
          if (wld && !isMinionCtrl) {
            wld.isTrophy = true;
            wld.r = 1.25;
          }
          trophyCarrierId = leader.id;
        } else if (isRace) {
          // Place your wrecked cyan hull from your last death ~21 u off center toward the enemy pack
          let mx = 0, my = 0;
          for (const s of team) { mx += s.x; my += s.y; }
          const a = Math.atan2(my / team.length, mx / team.length);
          let tx = Math.cos(a) * 21, ty = Math.sin(a) * 21;
          for (const k of rocksNear(w, { x: tx, y: ty }, 6)) {
            const dx = tx - k.x, dy = ty - k.y, L = Math.hypot(dx, dy) || 1;
            if (L < k.r + 3.5) { tx = k.x + (dx / L) * (k.r + 4.5); ty = k.y + (dy / L) * (k.r + 4.5); }
          }
          const st = base.stats();
          st.cousins.push(makePlayerTrophyCousin(w, tx, ty));
        }
      }

      // Check if in trophy_race a survivor just bolted your cyan hull on!
      if (isRace && !trophyWeldedInRace) {
        for (const s of team) {
          const tw = s.welds?.find(wld => wld.id === 901);
          if (tw) {
            tw.isTrophy = true;
            tw.r = 1.25;
            trophyCarrierId = s.id;
            trophyWeldedInRace = true;
            w.events.push({ t: w.t, e: 'trophy_mounted', id: s.id, gun: tw.gun.name });
          }
        }
      }

      // If the trophy carrier dies, pop your cyan hull free (reclaimed!)
      if (trophyCarrierId !== null && !trophyReclaimed) {
        const carrier = w.ships.find(s => s.id === trophyCarrierId);
        if (carrier && !carrier.alive) {
          trophyReclaimed = true;
          reclaimedWreck = { x: carrier.x, y: carrier.y, yaw: carrier.yaw };
          w.events.push({ t: w.t, e: 'reclaim_trophy', id: carrier.id, x: carrier.x, y: carrier.y });
        }
      }

      const shotsBefore = w.shots.length;
      const blocksBefore = base.stats().shieldBlocks;
      base.act(w, team);
      trophyBlocks += base.stats().shieldBlocks - blocksBefore;
      for (let i = shotsBefore; i < w.shots.length; i++) {
        if (w.shots[i].trophy) trophyGunShots++;
      }
    },

    scene(ctx, w, { X, Y, s: scale }) {
      base.scene(ctx, w, { X, Y, s: scale });
      ctx.save();
      // Highlight your drifting cyan hull in trophy_race
      if (isRace) {
        const tc = base.stats().cousins.find(c => c.id === 901 && c.alive);
        if (tc) {
          ctx.save();
          ctx.translate(X(tc.x), Y(tc.y));
          ctx.rotate(-tc.yaw);
          const rr = 1.15 * scale;
          ctx.fillStyle = tc.hitFlash > 0 ? '#ffffff' : 'rgba(88,213,255,0.55)';
          ctx.strokeStyle = '#58d5ff';
          ctx.lineWidth = 2.0;
          ctx.beginPath();
          HERO_HULL.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
          ctx.closePath();
          ctx.fill(); ctx.stroke();
          ctx.restore();
        }
      }

      // Overdraw the bolted cyan player Vanguard silhouette on top of the generic Valis weld shape!
      for (const sh of w.ships) {
        if (!sh.alive || !sh.welds?.length) continue;
        for (const wld of sh.welds) {
          if (!wld.isTrophy) continue;
          const wp = weldWorldPos(sh, wld);
          ctx.save();
          ctx.translate(X(wp.x), Y(wp.y));
          ctx.rotate(-sh.yaw);
          const rr = wld.r * 0.88 * scale;
          ctx.fillStyle = wld.flash > 0 ? '#ffffff' : (wld.enableShield ? '#58d5ff' : '#2f5f78');
          ctx.strokeStyle = wld.flash > 0 ? '#ffffff' : '#ffb454';
          ctx.lineWidth = wld.flash > 0 ? 3.0 : 2.2;
          ctx.beginPath();
          HERO_HULL.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
          ctx.closePath();
          ctx.fill(); ctx.stroke();
          if (wld.enableGun) {
            ctx.strokeStyle = '#9fe3ff';
            ctx.lineWidth = Math.max(2.0, 0.34 * scale);
            ctx.beginPath();
            ctx.moveTo(0, -1.0 * rr);
            ctx.lineTo(0, -2.5 * rr);
            ctx.stroke();
          }
          ctx.restore();
        }
      }

      // Draw reclaimed cyan wreck glowing softly where the carrier died
      if (reclaimedWreck) {
        ctx.save();
        ctx.translate(X(reclaimedWreck.x), Y(reclaimedWreck.y));
        ctx.rotate(-reclaimedWreck.yaw);
        const rr = 1.05 * scale;
        ctx.strokeStyle = 'rgba(126,231,135,0.85)';
        ctx.fillStyle = 'rgba(88,213,255,0.28)';
        ctx.lineWidth = 2.0;
        ctx.beginPath();
        HERO_HULL.forEach(([px, py], i) => ctx[i ? 'lineTo' : 'moveTo'](px * rr, -py * rr));
        ctx.closePath();
        ctx.fill(); ctx.stroke();
        ctx.restore();
      }
      ctx.restore();
    },

    draw(ctx, w, { X, Y }) {
      base.draw?.(ctx, w, { X, Y });
      if (trophyCarrierId !== null && !trophyReclaimed) {
        const sh = w.ships.find(x => x.id === trophyCarrierId && x.alive);
        if (sh) {
          ctx.save();
          ctx.font = '11px monospace';
          ctx.fillStyle = '#58d5ff';
          ctx.fillText('WEARING YOUR HULL', X(sh.x) + 12, Y(sh.y) - 12);
          ctx.restore();
        }
      }
    },
  };
}
