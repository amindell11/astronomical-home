// Shared nose-free 16-float genome directly over Lead's `today('shoal', { extra, nose })` API.
// Pure Shoal hulls, ZERO harpoons, ZERO custom physics — only `extra` cost terms and `nose` freedom!
import { clamp, wrap, headingOf, dist, rocksNear } from '../petri/core.mjs';
import today from '../petri/brains/today.mjs';

export const NF_LEN = 16;

export function decodeNoseFree(g) {
  return {
    flankLead:       (g[0] + 1) * 0.5 * 3.2,         // 0 .. 3.2 s lead ahead of hero velocity
    flankLat:        (g[1] + 1) * 0.5 * 34,          // 0 .. 34 u lateral pincer offset
    sprintOutR:      14 + (g[2] + 1) * 0.5 * 30,     // 14 .. 44 u: free nose beyond this distance
    sprintHoldR:     8 + (g[3] + 1) * 0.5 * 22,      // 8 .. 30 u: stay nose-free until closer than this
    evadeNoseSprint: g[4],                            // >0.1: sprint sideways/behind rock when in hero nose cone
    reloadSprint:    g[5],                            // >0.1: free nose to reposition during reload
    rockDuckW:       Math.max(0, (g[6] + 1) * 0.5 * 3.6), // 0 .. 3.6 rock shadow bias
    ringR:           9 + (g[7] + 1) * 0.5 * 23,      // 9 .. 32 u combat ring radius
    cutAheadW:       g[8] * 3.5,                      // -3.5 (trail) .. +3.5 (cut ahead of escape velocity)
    spreadW:         g[9] * 3.5,                      // -3.5 (clump/wall) .. +3.5 (wide crossfire)
    exposeW:         g[10] * 3.5,                     // -3.5 (body-block/rush nose) .. +3.5 (evade nose)
    orbitV:          g[11] * 24,                      // -24 .. +24 u/s tangential bias
    rivalOffset:     g[12],                           // rival vs minion flank/expose asymmetry
    syncWait:        g[13],                           // >0.25: wait wide/cover until >=2 mates are within 34 u
    commitSec:       0.25 + (g[14] + 1) * 0.5 * 1.35,// 0.25 .. 1.6 s commitment hold once nose frees
    chaseSide:       g[15],                           // <0 alternate left/right; >=0 dodge away from hero nose
  };
}

export function describeNoseFree(g) {
  const c = decodeNoseFree(g);
  return [
    `flank(lead=${c.flankLead.toFixed(1)}s, lat=${c.flankLat.toFixed(0)}u)`,
    `sprint(out>${c.sprintOutR.toFixed(0)}u, hold>${c.sprintHoldR.toFixed(0)}u, commit=${c.commitSec.toFixed(2)}s)`,
    `noseEvade=${c.evadeNoseSprint > 0.1 ? 'ON' : 'off'} reloadSprint=${c.reloadSprint > 0.1 ? 'ON' : 'off'} sync=${c.syncWait > 0.25 ? 'ON' : 'off'}`,
    `combat(R=${c.ringR.toFixed(0)}u, cut=${c.cutAheadW.toFixed(1)}, sp=${c.spreadW.toFixed(1)}, ex=${c.exposeW.toFixed(1)}, vT=${c.orbitV.toFixed(0)}, rock=${c.rockDuckW.toFixed(1)})`,
  ].join(' | ');
}

export function makeNoseFreeBrain(genome, { label = 'nf', lockNose = false, faction = 'shoal' } = {}) {
  const c = decodeNoseFree(genome);
  const state = new Map();
  const getSt = (s) => {
    let st = state.get(s.id);
    if (!st) state.set(s.id, st = { freeUntil: -1, go: null, side: s.id % 2 === 0 ? 1 : -1 });
    return st;
  };

  const noseFn = lockNose ? undefined : (w, s, p) => {
    const st = getSt(s);
    const dx = s.x - p.x, dy = s.y - p.y, d = Math.hypot(dx, dy) || 1e-6;
    const pfx = -Math.sin(p.yaw), pfy = Math.cos(p.yaw);
    const inNose = Math.max(0, (dx / d) * pfx + (dy / d) * pfy);
    const sp = Math.hypot(p.vx, p.vy);
    const ux = sp > 1.5 ? p.vx / sp : pfx;
    const uy = sp > 1.5 ? p.vy / sp : pfy;
    const lx = -uy, ly = ux;

    // Choose flank side: alternate by ship id or pick side away from hero nose
    let side = st.side;
    if (c.chaseSide >= 0) {
      const cross = dx * pfy - dy * pfx;
      side = cross >= 0 ? 1 : -1;
    }
    const latScale = s.rank === 'rival' ? Math.max(0.2, 1 - 0.6 * c.rivalOffset) : 1.0;

    // Check synchronized collapse condition
    let closeMates = 0;
    if (c.syncWait > 0.25) {
      for (const o of w.ships) {
        if (o.side === 1 && o.alive && o !== s && Math.hypot(o.x - p.x, o.y - p.y) < 34) closeMates++;
      }
    }
    const waitingForPack = c.syncWait > 0.25 && closeMates < 1 && d > 18 && d < 46;
    const gunDown = s.gun.reloading > 0 || s.gun.locked;
    const wantReloadSprint = c.reloadSprint > 0.1 && gunDown && d < 34;
    const wantEvadeSprint = c.evadeNoseSprint > 0.1 && inNose > 0.80 && d < 44 && d > 12;
    const wantCloseSprint = d > c.sprintOutR || (st.go && d > c.sprintHoldR);

    const shouldFree = wantCloseSprint || wantEvadeSprint || wantReloadSprint || waitingForPack;

    if (shouldFree) {
      let gx, gy;
      if (wantReloadSprint || wantEvadeSprint) {
        // Sprint behind nearest rock shadow or laterally out of nose cone
        const rocks = rocksNear(w, s, 26);
        let bestRock = null, bestScore = 1e9;
        for (const r of rocks) {
          const rdx = r.x - p.x, rdy = r.y - p.y, rL = Math.hypot(rdx, rdy) || 1;
          const sx = r.x + (rdx / rL) * (r.r + 4.5), sy = r.y + (rdy / rL) * (r.r + 4.5);
          const sc = Math.hypot(sx - s.x, sy - s.y);
          if (sc < bestScore) { bestScore = sc; bestRock = { x: sx, y: sy }; }
        }
        if (bestRock && c.rockDuckW > 1.0 && bestScore < 22) {
          gx = bestRock.x; gy = bestRock.y;
        } else {
          // Lateral burst out of nose cone (and slightly forward if evading, slightly outward if reloading)
          const radSign = wantReloadSprint ? 10 : -8;
          gx = s.x + (dx / d) * radSign + lx * side * 26;
          gy = s.y + (dy / d) * radSign + ly * side * 26;
        }
      } else {
        // Sprint nose-first to cut-ahead flank waypoint (full 5400 N forward thrust!)
        const leadX = p.x + p.vx * c.flankLead;
        const leadY = p.y + p.vy * c.flankLead;
        const extraWide = waitingForPack ? 14 : 0;
        gx = leadX + lx * side * (c.flankLat * latScale + extraWide);
        gy = leadY + ly * side * (c.flankLat * latScale + extraWide);
      }
      st.go = { x: gx, y: gy };
      st.freeUntil = Math.max(st.freeUntil, w.t + c.commitSec);
      return st.go;
    }

    if (w.t < st.freeUntil && st.go && d > 10) {
      return st.go;
    }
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
      const rx = q.x - ex, ry = q.y - ey, r = Math.hypot(rx, ry) || 1e-6;
      const a = Math.atan2(ry, rx);
      let J = 1.6 * ((r - c.ringR) / 9) ** 2;
      if (Math.abs(c.orbitV) > 2) {
        const vt = ((q.vx - p.vx) * -ry + (q.vy - p.vy) * rx) / r;
        J += 1.4 * ((vt - c.orbitV * sign) / 18) ** 2;
      }
      if (sp > 1.5 && Math.abs(c.cutAheadW) > 0.15) {
        const cosEsc = Math.cos(a - esc);
        J += Math.abs(c.cutAheadW) * 0.5 * (c.cutAheadW > 0 ? (1 - cosEsc) : (1 + cosEsc));
      }
      if (Math.abs(c.spreadW) > 0.2 && mates.length > 0) {
        let sum = 0;
        for (const o of mates) {
          const da = wrap(a - Math.atan2(o.y - ey, o.x - ex)) / 0.85;
          sum += Math.exp(-0.5 * da * da);
        }
        J += c.spreadW * sum;
      }
      if (Math.abs(myExpose) > 0.2) {
        const off = Math.abs(wrap(headingOf(rx, ry) - p.yaw)) / 0.55;
        J += myExpose * clamp((44 - r) / 16, 0, 1) * Math.exp(-0.5 * off * off);
      }
      if (c.rockDuckW > 0.25 && rocks.length > 0) {
        let best = 0;
        for (const o of rocks) {
          const dx = q.x - o.x, dy = q.y - o.y, L = Math.hypot(dx, dy) || 1;
          const e = (L - o.r - 5.0) / 4.5, hx = ex - o.x, hy = ey - o.y;
          best = Math.max(best, Math.exp(-0.5 * e * e) * clamp((0.3 - (dx * hx + dy * hy) / (L * (Math.hypot(hx, hy) || 1))) / 0.85, 0, 1));
        }
        J += c.rockDuckW * (1 - best);
      }
      return J;
    };
  };

  const base = today(faction, { extra: extraFn, nose: noseFn });
  return {
    name: label + (lockNose ? ':locked' : ':free'),
    act(w, team) { base.act(w, team); },
    draw(ctx, w, { X, Y }) {
      ctx.save();
      ctx.font = '10px monospace';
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
