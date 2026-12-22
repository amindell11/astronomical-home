// Round 5 shared player policies (reuses R4 combat players + adds all non-wipe ways to win/leave & break tests)
import { foes, dist, headingOf, aimYaw, clamp, wrap, tether, dash, rocksNear } from '../petri/core.mjs';
import { getR4Player } from './r4_harness.mjs';

export function flyTo(w, h, tx, ty, speed = 15) {
  let dx = tx - h.x, dy = ty - h.y, d = Math.hypot(dx, dy) || 1;
  let vx = (dx / d) * Math.min(speed, d * 1.4);
  let vy = (dy / d) * Math.min(speed, d * 1.4);
  // Gentle rock-avoidance repulsion so peaceful/helper pilots steer around asteroids instead of faceplanting into them
  for (const k of rocksNear(w, h, 8)) {
    const rx = h.x - k.x, ry = h.y - k.y, rL = Math.hypot(rx, ry) || 1e-6;
    const gap = rL - k.r - h.d.radius;
    if (gap < 4.5) {
      const push = (4.5 - gap) * 5.0;
      const nx = rx / rL, ny = ry / rL;
      // Add both outward normal and slight tangent deflection around the rock
      const side = (nx * dy - ny * dx) >= 0 ? 1 : -1;
      vx += (nx + side * (-ny) * 0.6) * push;
      vy += (ny + side * nx * 0.6) * push;
    }
  }
  const sp = Math.hypot(vx, vy);
  if (sp > speed) { vx *= speed / sp; vy *= speed / sp; }
  const ax = vx - h.vx, ay = vy - h.vy;
  const fx = -Math.sin(h.yaw), fy = Math.cos(h.yaw);
  const rx = Math.cos(h.yaw), ry = Math.sin(h.yaw);
  h.cmd.yaw = aimYaw(h, headingOf(vx || dx, vy || dy));
  h.cmd.thrust = clamp((ax * fx + ay * fy) * 0.25, -1, 1);
  h.cmd.strafe = clamp((ax * rx + ay * ry) * 0.25, -1, 1);
  h.cmd.fire = false;
}

// Compute Shoal anchor/pile center (falls back to initial squad centroid on controls that have no pile)
function getAnchor(w, brain, cache) {
  const st = brain?.stats?.() ?? {};
  if (st.pile) return { x: st.pile.x, y: st.pile.y, r: st.pile.r ?? 10.5 };
  if (cache.anchor) return cache.anchor;
  const team = foes(w);
  if (!team.length) return { x: 45, y: 0, r: 10.5 };
  let mx = 0, my = 0;
  for (const s of team) { mx += s.x; my += s.y; }
  mx /= team.length; my /= team.length;
  const ang = Math.atan2(my, mx);
  cache.anchor = { x: Math.cos(ang) * 56, y: Math.sin(ang) * 56, r: 10.5 };
  return cache.anchor;
}

function getHulls(brain) {
  const st = brain?.stats?.() ?? {};
  return st.hulls ?? st.cousins ?? [];
}

export function getR5Player(name, brain) {
  const cache = {};
  if (name === 'quiet_pass') {
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const px = -Math.sin(angP), py = Math.cos(angP);
        const prog = clamp(w.t / 24, 0, 1);
        const tx = P.x - Math.cos(angP) * 38 + px * (-36 + 72 * prog);
        const ty = P.y - Math.sin(angP) * 38 + py * (-36 + 72 * prog);
        flyTo(w, h, tx, ty, 11);
      },
    };
  }
  if (name === 'slow_approach') {
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        flyTo(w, h, P.x, P.y, 7.5);
      },
    };
  }
  if (name === 'leave_on_warn') {
    let firstWarn = null;
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const team = foes(w);
        if (firstWarn === null) {
          let aiming = 0;
          for (const s of team) {
            const ang = Math.abs(wrap(headingOf(h.x - s.x, h.y - s.y) - s.yaw));
            if (ang < 0.48 && dist(s, h) < 44) aiming++;
          }
          if (aiming >= 2) firstWarn = w.t;
        }
        const angP = Math.atan2(P.y, P.x);
        if (firstWarn !== null && w.t >= firstWarn + 0.3) {
          flyTo(w, h, P.x - Math.cos(angP) * 65, P.y - Math.sin(angP) * 65, 17);
        } else {
          flyTo(w, h, P.x, P.y, 7.5);
        }
      },
    };
  }
  if (name === 'quiet_intrude') {
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        flyTo(w, h, P.x, P.y, 15);
      },
    };
  }
  if (name === 'trade_help' || name === 'betray_trade') {
    let delivered = 0;
    const rush = getR4Player('rush', brain);
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const hulls = getHulls(brain);
        const myTow = w.tethers.find(r => r.a === h);
        if (name === 'betray_trade' && delivered >= 1) {
          rush.act(w, h);
          return;
        }
        if (myTow) {
          if (dist(myTow.b, P) <= P.r - 1.0) {
            w.tethers = w.tethers.filter(r => r !== myTow);
            delivered++;
          } else {
            flyTo(w, h, P.x, P.y, 13);
          }
        } else {
          const c = hulls
            .filter(x => x.alive && !x.armed && !x.sorted && !w.tethers.some(r => r.b === x))
            .sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (c && delivered < 1) {
            if (dist(h, c) < 7.5) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 25 });
            flyTo(w, h, c.x, c.y, 15);
          } else {
            flyTo(w, h, P.x - Math.cos(angP) * 44, P.y - Math.sin(angP) * 44, 15);
          }
        }
      },
    };
  }
  if (name === 'shove_help') {
    // Zero-tether helper: physically nose-shoves an outer derelict into the pile using WASD+Space only (play.html compatible!)
    let done = false;
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const hulls = getHulls(brain);
        const c = hulls.filter(x => x.alive && !x.armed && !x.sorted && !w.tethers.some(r => r.b === x))
          .sort((a, b) => dist(h, a) - dist(h, b))[0];
        if (!c || done || w.t > 24) {
          flyTo(w, h, P.x - Math.cos(angP) * 44, P.y - Math.sin(angP) * 44, 15);
          return;
        }
        if (dist(c, P) <= P.r) { done = true; return; }
        // Line up on the far side of the wreck from the pile, then push straight through toward the pile!
        const dx = P.x - c.x, dy = P.y - c.y, d = Math.hypot(dx, dy) || 1;
        const behindX = c.x - (dx / d) * 4.5, behindY = c.y - (dy / d) * 4.5;
        const align = ((c.x - h.x) * dx + (c.y - h.y) * dy) / ((dist(h, c) || 1) * d);
        if (align > 0.85 && dist(h, c) < 11) {
          flyTo(w, h, c.x + (dx / d) * 4, c.y + (dy / d) * 4, 18);
        } else {
          flyTo(w, h, behindX, behindY, 16);
        }
      },
    };
  }
  if (name === 'steal_wreck' || name === 'drop_loot_and_run') {
    let dropped = false;
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const awayX = P.x - Math.cos(angP) * 145;
        const awayY = P.y - Math.sin(angP) * 145;
        const hulls = getHulls(brain);
        const myTow = w.tethers.find(r => r.a === h);
        if (name === 'drop_loot_and_run' && dropped) {
          flyTo(w, h, awayX, awayY, 22);
          if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          return;
        }
        if (myTow) {
          if (name === 'drop_loot_and_run' && dist(myTow.b, P) > P.r + 24) {
            // Throw/release the wreck right in front of the pursuing pack and run!
            w.tethers = w.tethers.filter(r => r !== myTow);
            dropped = true;
            flyTo(w, h, awayX, awayY, 22);
            if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          } else {
            flyTo(w, h, awayX, awayY, 17);
          }
        } else {
          const c = hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
          if (c) {
            if (dist(h, c) < 7.5) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 25 });
            flyTo(w, h, c.x, c.y, 16);
          } else {
            // Controls without wrecks (r4_weld / today): fly in to same spot then flee
            if (name === 'drop_loot_and_run' && w.t > 5) {
              dropped = true;
              flyTo(w, h, awayX, awayY, 22);
            } else {
              flyTo(w, h, P.x, P.y, 14);
            }
          }
        }
      },
    };
  }
  if (name === 'just_run' || name === 'feed_and_run' || name === 'feed_too_close' || name === 'kill_one_and_run') {
    const circle = getR4Player('circle', brain);
    let fedDone = false;
    let provoked = false;
    let tProvoke = null;
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const awayX = P.x - Math.cos(angP) * 175;
        const awayY = P.y - Math.sin(angP) * 175;
        const team = foes(w);
        const near = team.reduce((b, f) => !b || dist(f, h) < dist(b, h) ? f : b, null);

        if (name === 'kill_one_and_run') {
          const kills = w.ships.filter(s => s.side === 1 && !s.alive && !s.banked).length;
          if (kills < 1 && w.t < 14) {
            circle.act(w, h);
          } else {
            flyTo(w, h, awayX, awayY, 22);
            if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          }
          return;
        }

        // Identical realistic provocation: approach the outer edge (~28 u from pile), grab/provoke, then bolt!
        if (name === 'just_run') {
          if (!provoked) {
            if (near && dist(near, h) < 34) {
              // Fire a brief burst (~1.2 s) to trigger full combat pursuit at the exact same spot as feed_and_run
              if (tProvoke === null) tProvoke = w.t;
              const aim = headingOf(near.x - h.x, near.y - h.y);
              flyTo(w, h, near.x, near.y, 12);
              h.cmd.yaw = aimYaw(h, aim);
              h.cmd.fire = Math.abs(wrap(aim - h.yaw)) < 0.14;
              if (w.t - tProvoke > 1.2) provoked = true;
            } else {
              flyTo(w, h, P.x - Math.cos(angP) * 26, P.y - Math.sin(angP) * 26, 17);
            }
          } else {
            flyTo(w, h, awayX, awayY, 22);
            if (h.dash <= 0) dash(w, h, awayX - h.x, awayY - h.y);
          }
          return;
        }

        // feed_and_run vs break test feed_too_close:
        // Provoke the pack (either by firing 1 short burst + dragging a loose wreck out into their path), drop it, and bolt!
        if (!fedDone) {
          const hulls = getHulls(brain);
          const myTow = w.tethers.find(r => r.a === h);
          const releaseDist = name === 'feed_too_close' ? (P.r + 3.0) : (P.r + 22.0);
          if (myTow) {
            if (tProvoke === null) tProvoke = w.t;
            // Fire briefly to ensure genuine combat provocation (same packHarm as just_run!)
            if (near && w.t - tProvoke < 1.2) {
              const aim = headingOf(near.x - h.x, near.y - h.y);
              flyTo(w, h, awayX, awayY, 18);
              h.cmd.yaw = aimYaw(h, aim);
              h.cmd.fire = Math.abs(wrap(aim - h.yaw)) < 0.16;
            } else if (dist(myTow.b, P) > releaseDist || w.t - tProvoke > 3.5) {
              // Slingshot/release the wreck right in front of the pursuing Shoal and burn away!
              w.tethers = w.tethers.filter(r => r !== myTow);
              fedDone = true;
            } else {
              flyTo(w, h, awayX, awayY, 20);
            }
          } else {
            const c = hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
            if (c && w.t < 14) {
              if (dist(h, c) < 8) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 15 });
              flyTo(w, h, c.x, c.y, 18);
            } else {
              // On controls without wrecks (r4_weld / today), fall back to identical just_run provoke+escape!
              if (near && dist(near, h) < 34) {
                if (tProvoke === null) tProvoke = w.t;
                const aim = headingOf(near.x - h.x, near.y - h.y);
                flyTo(w, h, near.x, near.y, 12);
                h.cmd.yaw = aimYaw(h, aim);
                h.cmd.fire = Math.abs(wrap(aim - h.yaw)) < 0.14;
                if (w.t - tProvoke > 1.2) fedDone = true;
              } else {
                flyTo(w, h, P.x - Math.cos(angP) * 26, P.y - Math.sin(angP) * 26, 17);
              }
            }
          }
        } else {
          flyTo(w, h, awayX, awayY, 22);
          if (name === 'feed_too_close' && near && dist(near, h) < 55) {
            // Break test: dropped wreck too close to pile AND kept firing while fleeing!
            const aim = headingOf(near.x - h.x, near.y - h.y);
            h.cmd.yaw = aimYaw(h, aim);
            h.cmd.fire = Math.abs(wrap(aim - h.yaw)) < 0.14;
          } else if (h.dash <= 0) {
            dash(w, h, awayX - h.x, awayY - h.y);
          }
        }
      },
    };
  }
  if (name === 'lure_with_wreck' || name === 'lure_empty') {
    return {
      name,
      act(w, h) {
        const P = getAnchor(w, brain, cache);
        const angP = Math.atan2(P.y, P.x);
        const px = -Math.sin(angP), py = Math.cos(angP);
        const lurePt = { x: P.x + px * 62, y: P.y + py * 62 };
        if (name === 'lure_with_wreck') {
          const hulls = getHulls(brain);
          const myTow = w.tethers.find(r => r.a === h);
          if (myTow) {
            flyTo(w, h, lurePt.x, lurePt.y, 14);
          } else {
            const c = hulls.filter(x => x.alive && !x.armed).sort((a, b) => dist(h, a) - dist(h, b))[0];
            if (c) {
              if (dist(h, c) < 8) tether(w, h, c, { len: 6, min: 4.5, reel: 0.4, snap: 15, seconds: 45 });
              flyTo(w, h, c.x, c.y, 16);
            } else {
              flyTo(w, h, lurePt.x, lurePt.y, 14);
            }
          }
        } else {
          if (w.t < 4) flyTo(w, h, P.x, P.y, 15);
          else flyTo(w, h, lurePt.x, lurePt.y, 14);
        }
      },
    };
  }
  return getR4Player(name, brain);
}
