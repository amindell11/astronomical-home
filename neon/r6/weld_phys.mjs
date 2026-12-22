// Shared physical weld & plate-rip helpers (zero circular dependencies with shoal.mjs / scrap_weld.mjs).
// Matches attachPhysicalWeld / tickBoltedGun from scrap_weld.mjs and ripBossPlate from lead/again/boss.mjs bit-for-bit.
import { DT, GUNS, SHIPS, dist, headingOf, nose, wrap, clearLine, lead } from '../../petri/core.mjs';

export const TOW_DIST = 16;
export const CLEAR_R = 34;
export const HOME_DIST = 72;
export const DOCK_R = 12;

export const WELD_SLOTS = [
  { lx: 0.0,  ly: 2.05, r: 1.20, name: 'prow' },
  { lx: -1.95, ly: 0.95, r: 1.15, name: 'port' },
  { lx:  1.95, ly: 0.95, r: 1.15, name: 'starboard' },
];

const RAD = Math.PI / 180;

export function weldWorldPos(ship, wld) {
  const fx = -Math.sin(ship.yaw), fy = Math.cos(ship.yaw);
  const rx = Math.cos(ship.yaw), ry = Math.sin(ship.yaw);
  return {
    x: ship.x + rx * wld.lx + fx * wld.ly,
    y: ship.y + ry * wld.lx + fy * wld.ly,
    dlx: wld.lx - (ship.comLx ?? 0),
    dly: wld.ly - (ship.comLy ?? 0),
    fx, fy, rx, ry,
  };
}

export function attachPhysicalWeld(w, hauler, cousin, { enableShield = true, enableGun = true } = {}) {
  if (!hauler.welds) hauler.welds = [];
  if (hauler.welds.length >= WELD_SLOTS.length) return false;
  if (!hauler._clonedDefs) {
    hauler.d = { ...hauler.d };
    hauler._clonedDefs = true;
  }
  const slot = WELD_SLOTS[hauler.welds.length];
  const gDef = GUNS[cousin.gunName ?? 'LightRippers'] ?? GUNS.LightRippers;
  const wld = {
    id: cousin.id,
    cls: cousin.cls ?? 'ValisMinion',
    lx: slot.lx,
    ly: slot.ly,
    r: slot.r,
    slotName: slot.name,
    enableShield,
    enableGun,
    flash: 0,
    gun: { ...gDef, name: cousin.gunName ?? 'LightRippers', wait: 0, heatNow: 0, locked: false, sinceShot: 9, left: gDef.ammo ?? 0, reloading: 0, charging: 0 },
  };
  hauler.welds.push(wld);

  const m1 = hauler.d.mass;
  const m2 = cousin.d?.mass ?? 215;
  const M = m1 + m2;
  const mu = (m1 * m2) / M;
  const I1 = hauler.d.inertia;
  const I2 = cousin.inertia ?? 100;

  const comLx = hauler.comLx ?? 0;
  const comLy = hauler.comLy ?? 0;
  const dlx = slot.lx - comLx;
  const dly = slot.ly - comLy;
  const fx = -Math.sin(hauler.yaw), fy = Math.cos(hauler.yaw);
  const rx = Math.cos(hauler.yaw), ry = Math.sin(hauler.yaw);
  const comWx = hauler.x + rx * comLx + fx * comLy;
  const comWy = hauler.y + ry * comLx + fy * comLy;
  const hasPos = Number.isFinite(cousin.x) && Number.isFinite(cousin.y);
  const drx = hasPos ? (cousin.x - comWx) : (rx * dlx + fx * dly);
  const dry = hasPos ? (cousin.y - comWy) : (ry * dlx + fy * dly);

  const I_new = I1 + I2 + mu * (dlx * dlx + dly * dly);

  const v2x = cousin.vx ?? 0;
  const v2y = cousin.vy ?? 0;
  const w2 = cousin.yawRate ?? 0;
  const dvx = v2x - hauler.vx;
  const dvy = v2y - hauler.vy;

  const newVx = (m1 * hauler.vx + m2 * v2x) / M;
  const newVy = (m1 * hauler.vy + m2 * v2y) / M;
  const newYawRate = (I1 * hauler.yawRate + I2 * w2 + mu * (drx * dvy - dry * dvx)) / I_new;

  const shiftLx = (m2 / M) * dlx;
  const shiftLy = (m2 / M) * dly;
  hauler.comLx = comLx + shiftLx;
  hauler.comLy = comLy + shiftLy;

  hauler.d.mass = M;
  hauler.d.inertia = I_new;
  hauler.vx = newVx;
  hauler.vy = newVy;
  hauler.yawRate = newYawRate;

  w.events.push({ t: w.t, e: 'weld', id: hauler.id, cousinId: cousin.id, count: hauler.welds.length, slot: slot.name, x: hauler.x, y: hauler.y });
  return true;
}

export function tickBoltedGun(w, s, wld, p = null) {
  if (!wld.enableGun) return;
  const g = wld.gun;
  g.wait = Math.max(0, g.wait - DT);
  g.sinceShot += DT;
  if (g.kind === 'heat') {
    if (g.sinceShot > g.delay) {
      g.heatNow = Math.max(0, g.heatNow - g.cool * DT);
      if (g.heatNow === 0) g.locked = false;
    }
  } else if (g.reloading > 0 && (g.reloading -= DT) <= 0) {
    g.left = g.ammo;
  }
  let wantFire = s.cmd.fire;
  if (!wantFire && p && !s._noseFree && s.seesFoe && g.range > s.gun.range) {
    const D = dist(s, p);
    if (D < g.range * 0.95) {
      const L = lead(s, p, g.speed), head = headingOf(L.x - s.x, L.y - s.y);
      const off = Math.abs(wrap(head - s.yaw));
      if (off < Math.max(4 * RAD, Math.atan(1.8 / Math.max(1, D))) && clearLine(w, s, p)) {
        const n = nose(s);
        let clearFriend = true;
        for (const o of w.ships) if (o.alive && o.side === s.side && o !== s) {
          const ox = o.x - s.x, oy = o.y - s.y, al = ox * n.x + oy * n.y;
          if (al > 0 && al < D && Math.abs(ox * n.y - oy * n.x) < 1.8) { clearFriend = false; break; }
        }
        wantFire = clearFriend;
      }
    }
  }
  if (!wantFire || g.wait > 0 || g.locked || g.reloading > 0) return;
  const wp = weldWorldPos(s, wld);
  const a = s.yaw + (g.spread ? (s.rand() - 0.5) * g.spread * RAD : 0);
  const nx = -Math.sin(a), ny = Math.cos(a);
  const mx = wp.x + nx * wld.r, my = wp.y + ny * wld.r;
  const rxCom = wp.rx * wp.dlx + wp.fx * wp.dly + nx * wld.r;
  const ryCom = wp.ry * wp.dlx + wp.fy * wp.dly + ny * wld.r;
  w.shots.push({
    id: w.shotId++,
    x: mx,
    y: my,
    vx: nx * g.speed + s.vx - s.yawRate * ryCom,
    vy: ny * g.speed + s.vy + s.yawRate * rxCom,
    left: g.range / g.speed,
    dmg: g.dmg,
    by: s,
    trophy: !!wld.isTrophy,
  });
  g.wait = g.rate;
  g.sinceShot = 0;
  if (g.kind === 'heat') {
    g.heatNow += g.heat;
    if (g.heatNow >= 100) g.locked = true;
  } else if (--g.left <= 0) {
    g.reloading = g.reload;
  }
}

// Exact shear physics matching ripBossPlate in lead/again/boss.mjs:
// pops the outermost bolted hull, removes its mass and parallel-axis inertia, recoils the boss,
// and launches the ripped hull as a live armed loose salvage body toward cursor at 28 u/s.
export function ripBossPlate(w, boss, hulls, cursor) {
  if (!boss.welds?.length) return false;
  const wld = boss.welds.pop();
  const baseDef = SHIPS[boss.cls] ?? { mass: 215, inertia: 130 };
  const m0 = baseDef.mass, I0 = baseDef.inertia;
  const mPlate = SHIPS[wld.cls]?.mass ?? 215;
  let mNew = m0, cx = 0, cy = 0;
  for (const r of boss.welds) {
    const rm = SHIPS[r.cls]?.mass ?? 215;
    mNew += rm; cx += rm * r.lx; cy += rm * r.ly;
  }
  const comLx = cx / mNew, comLy = cy / mNew;
  let I_new = I0 + m0 * (comLx * comLx + comLy * comLy);
  for (const r of boss.welds) {
    const rm = SHIPS[r.cls]?.mass ?? 215, rI = SHIPS[r.cls]?.inertia ?? 100;
    const dlx = r.lx - comLx, dly = r.ly - comLy;
    I_new += rI + rm * (dlx * dlx + dly * dly);
  }
  const dx = cursor.x - boss.x, dy = cursor.y - boss.y, L = Math.hypot(dx, dy) || 1;
  const dvx = (dx / L) * 28, dvy = (dy / L) * 28;
  const fx = -Math.sin(boss.yaw), fy = Math.cos(boss.yaw), rx = Math.cos(boss.yaw), ry = Math.sin(boss.yaw);
  const wx = boss.x + rx * wld.lx + fx * wld.ly, wy = boss.y + ry * wld.lx + fy * wld.ly;
  boss.d.mass = mNew;
  boss.d.inertia = I_new;
  boss.comLx = comLx;
  boss.comLy = comLy;
  boss.vx -= (mPlate / mNew) * dvx * 0.4;
  boss.vy -= (mPlate / mNew) * dvy * 0.4;
  hulls.push({
    id: 950 + w.tick, side: 2, rank: 'salvage', kind: 'cousin', armed: true, isTrophy: false,
    cls: wld.cls, gunName: wld.gun.name, value: 1.0, inertia: SHIPS[wld.cls]?.inertia ?? 100,
    alive: true, welded: false, sorted: false, towedDist: 0, hitFlash: 0.2, winching: false, dealt: 0,
    x: wx, y: wy, vx: boss.vx + dvx, vy: boss.vy + dvy, yaw: boss.yaw, yawRate: 2.5,
    d: { mass: mPlate, radius: 1.12, linearDrag: 0.40, maxSpeed: 32 }, pullX: 0, pullY: 0,
  });
  w.events.push({ t: w.t, e: 'rip_plate', id: boss.id, slot: wld.slotName, left: boss.welds.length, x: wx, y: wy });
  return true;
}
