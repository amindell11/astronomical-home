// Extracted from Petri. A shot-only target must be tested before ship damage is applied.
import { DT, SIGHT, clamp, dist, clearLine, rocksNear, nose, hurt, integrate } from '../../petri/core.mjs';
const RAD=Math.PI/180;
const segHits = (ax, ay, bx, by, k, pad = 0) => {
  const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1e-9;
  const t = clamp(((k.x - ax) * dx + (k.y - ay) * dy) / L, 0, 1);
  const ex = ax + dx * t - k.x, ey = ay + dy * t - k.y;
  return ex * ex + ey * ey < (k.r + pad) * (k.r + pad);
};

const knock = (w, s, dv) => { const d = Math.max(0, dv - 5) * 3; return s === w.hero ? Math.min(40, d) : d; };
function tickGun(w, s) {
  const g = s.gun;
  g.wait = Math.max(0, g.wait - DT); g.sinceShot += DT;
  if (g.kind === 'heat' && g.sinceShot > g.delay) { g.heatNow = Math.max(0, g.heatNow - g.cool * DT); if (g.heatNow === 0) g.locked = false; }
  if (g.reloading > 0 && (g.reloading -= DT) <= 0) g.left = g.ammo;
  if (g.kind === 'rail') {
    if (g.charging > 0) {
      g.charging += DT;
      if (g.charging >= g.charge) {
        const n = nose(s), end = { x: s.x + n.x * g.range, y: s.y + n.y * g.range };
        let best = 1, hit = null;
        for (const o of w.ships) if (o.alive && o.side !== s.side && segHits(s.x, s.y, end.x, end.y, { x: o.x, y: o.y, r: o.d.radius })) { const f = dist(s, o) / g.range; if (f < best) { best = f; hit = o; } }
        if (hit && clearLine(w, s, hit)) hurt(w, hit, g.dmg, s);
        w.events.push({ t: w.t, e: 'beam', id: s.id, x: s.x, y: s.y, x2: s.x + n.x * g.range * best, y2: s.y + n.y * g.range * best });
        g.charging = 0; g.wait = g.rate;
      }
    } else if (s.cmd.fire && g.wait <= 0) { g.charging = DT; w.events.push({ t: w.t, e: 'charge', id: s.id }); }
    return;
  }
  if (!s.cmd.fire || g.wait > 0 || g.locked || g.reloading > 0) return;
  const a = s.yaw + (g.spread ? (s.rand() - 0.5) * g.spread * RAD : 0);
  const nx = -Math.sin(a), ny = Math.cos(a);
  w.shots.push({ id: w.shotId++, x: s.x + nx * s.d.radius, y: s.y + ny * s.d.radius, vx: nx * g.speed + s.vx, vy: ny * g.speed + s.vy, left: g.range / g.speed, dmg: g.dmg, by: s });
  g.wait = g.rate; g.sinceShot = 0; s.cloaked = false;
  if (g.kind === 'heat') { g.heatNow += g.heat; if (g.heatNow >= 100) { g.locked = true; w.events.push({ t: w.t, e: 'overheat', id: s.id }); } }
  else if (--g.left <= 0) g.reloading = g.reload;
}

function tetherForces(w) {
  for (const s of w.ships) s.pullX = s.pullY = 0;
  w.tethers = w.tethers.filter(r => {
    const dx = r.b.x - r.a.x, dy = r.b.y - r.a.y, L = Math.hypot(dx, dy) || 1e-6;
    r.len = Math.max(r.min, r.len - r.reel * DT); r.left -= DT;
    if (L - r.len > r.slip) r.len = L - r.slip;
    r.rub = clearLine(w, r.a, r.b) ? 0 : (r.rub ?? 0) + DT;
    if (!r.a.alive || !r.b.alive || r.left <= 0 || L - r.len > r.snap || r.rub > 0.25) { w.events.push({ t: w.t, e: 'snap', id: r.b.id, by: r.a.id }); return false; }
    const nx = dx / L, ny = dy / L, sep = (r.b.vx - r.a.vx) * nx + (r.b.vy - r.a.vy) * ny;
    r.pull = L > r.len ? clamp(r.stiffness * (L - r.len) + r.damping * sep, 0, r.maxForce) : 0;
    r.a.pullX += nx * r.pull / r.a.d.mass; r.a.pullY += ny * r.pull / r.a.d.mass; r.b.pullX -= nx * r.pull / r.b.d.mass; r.b.pullY -= ny * r.pull / r.b.d.mass;
    return true;
  });
}

function enter(b,q){
  const dx=b.x-q.x,dy=b.y-q.y,x=b.vx*DT,y=b.vy*DT;
  const r=q.r??q.d.radius,c=dx*dx+dy*dy-r*r;
  if(c<=0)return 0;
  const u=dx*x+dy*y,v=x*x+y*y;
  if(u>=0||u*u<=v*c)return Infinity;
  const t=c/(-u+Math.sqrt(u*u-v*c));
  return t<=1?t:Infinity;
}
function struck(w,b,target){
  if(target.body&&!target.body.alive)return false;
  const t=enter(b,target);
  if(t===Infinity)return false;
  for(const q of w.ships)if(q.alive&&q!==b.by&&q!==target.body&&enter(b,q)<=t)return false;
  for(const q of rocksNear(w,b,Math.hypot(b.vx,b.vy)*DT))if(enter(b,q)<=t)return false;
  if(target.onImpact)target.onImpact(w,b,t);
  if(b.by!==w.hero){target.friendly++;return true;}
  if(target.body)hurt(w,target.body,b.dmg,b.by);
  target.hits.push(w.t+DT);
  return true;
}

export function step(w,target) {
  const h = w.hero;
  tetherForces(w);
  for (const s of w.ships) if (s.alive) {
    const c = s.cmd;
    integrate(s, clamp(c.thrust, -1, 1), clamp(c.strafe, -1, 1), clamp(c.yaw, -1, 1), s.d, DT, s.pullX, s.pullY, s.surge > 0 ? s.d.maxSpeed * 1.7 : s.d.maxSpeed);
    s.surge = Math.max(0, s.surge - DT);
    s.dash = Math.max(0, s.dash - DT); s.sinceHit += DT;
    if (s.sinceHit > s.d.regenDelay) s.shield = Math.min(s.d.shield, s.shield + s.d.regenRate * DT);
    for (const k of rocksNear(w, s, s.d.radius)) {
      const dx = s.x - k.x, dy = s.y - k.y, L = Math.hypot(dx, dy) || 1e-6, nx = dx / L, ny = dy / L, pen = k.r + s.d.radius - L;
      if (pen <= 0) continue;
      s.x += nx * pen; s.y += ny * pen;
      const vn = s.vx * nx + s.vy * ny;
      if (vn < 0) { s.vx -= 1.4 * vn * nx; s.vy -= 1.4 * vn * ny; if (w.bump === 'game') hurt(w, s, knock(w, s, -1.2 * vn), null); else if (vn < -4) hurt(w, s, Math.min(30, 0.06 * vn * vn), null); }
    }
  }
  for (let i = 0; i < w.ships.length; i++) for (let j = i + 1; j < w.ships.length; j++) {
    const a = w.ships[i], b = w.ships[j]; if (!a.alive || !b.alive) continue;
    const dx = b.x - a.x, dy = b.y - a.y, L = Math.hypot(dx, dy) || 1e-6, pen = a.d.radius + b.d.radius - L; if (pen <= 0) continue;
    const nx = dx / L, ny = dy / L, M = a.d.mass + b.d.mass, vn = (b.vx - a.vx) * nx + (b.vy - a.vy) * ny;
    a.x -= nx * pen * b.d.mass / M; a.y -= ny * pen * b.d.mass / M; b.x += nx * pen * a.d.mass / M; b.y += ny * pen * a.d.mass / M;
    if (vn < 0) { const J = -1.3 * vn * a.d.mass * b.d.mass / M; a.vx -= J / a.d.mass * nx; a.vy -= J / a.d.mass * ny; b.vx += J / b.d.mass * nx; b.vy += J / b.d.mass * ny;
      if (w.bump === 'game') { if (w.wrecks === 'rock' && (a.side === 2) !== (b.side === 2)) { hurt(w, a, knock(w, a, J / a.d.mass), b); hurt(w, b, knock(w, b, J / b.d.mass), a); } }
      else if (vn < -4) { const e = Math.min(30, 0.05 * vn * vn); hurt(w, a, e * 2 * b.d.mass / M, b); hurt(w, b, e * 2 * a.d.mass / M, a); } }
  }
  for (const s of w.ships) if (s.alive) tickGun(w, s);
  const keep = [];
  for (const b of w.shots) {
    const x2 = b.x + b.vx * DT, y2 = b.y + b.vy * DT; let gone = (b.left -= DT) <= 0;
    if (!gone && target && (b.by === w.hero || target.body)) gone = struck(w,b,target);
    if (!gone) for (const o of w.ships) if (o.alive && !(w.friends==='game' && o===target?.body) && o.side !== b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { hurt(w, o, b.dmg, b.by); gone = true; break; }
    if (!gone && w.friends === 'game') for (const o of w.ships) if (o.alive && o !== b.by && o.side === b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { hurt(w, o, b.dmg, b.by); gone = true; break; }
    if (!gone && w.hullsStopShots) for (const o of w.ships) if (o.alive && o !== b.by && o.side === b.by.side && segHits(b.x, b.y, x2, y2, { x: o.x, y: o.y, r: o.d.radius })) { gone = true; w.events.push({ t: w.t, e: 'block', id: o.id, by: b.by.id }); break; }
    if (!gone) for (const k of rocksNear(w, { x: x2, y: y2 }, 1)) if (segHits(b.x, b.y, x2, y2, k)) { gone = true; break; }
    b.x = x2; b.y = y2; if (!gone) keep.push(b);
  }
  w.shots = keep;
  for (const s of w.ships) if (s.side === 1 && s.alive) {
    if ((w.tick + s.id) % 5 === 0) s.seesFoe = !h.cloaked && dist(s, h) < SIGHT && clearLine(w, s, h);
    if (s.seesFoe) s.seen.push({ t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate });
  }
  w.t += DT; w.tick++;
}

