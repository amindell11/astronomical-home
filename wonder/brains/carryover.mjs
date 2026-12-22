// Round 11, part 1: the top two losses from losses.md, built as openings of a second fight.
// pod: a wingmate's pod is a physical body the enemy pushes to their dock and the player can push to theirs.
//   pod-mid is the first-fight opening (pod midfield, nobody has it yet). pod-taken is the second fight after
//   they got away with it: same ships, same docks, but the pod starts 20 u from their dock, already moving
//   their way, with the crew already on the pushing side. One continuous cost: stand on the far side of the
//   pod from home, at contact distance. No roles, no phases; contact does the pushing.
// worn: a piece of the player's previous hull bolted on the rival's prow (one physical plate, no gun),
//   on the combat-only Shoal brain so flight is identical across arms. worn-none is the control opening;
//   worn-noshield keeps the plate's mass but lets shots through, isolating blocking from weight.
import today from '../../petri/brains/today.mjs';
import scrapWeld, { attachPhysicalWeld } from '../../neon/brains/scrap_weld.mjs';
import { dist, rocksNear, headingOf, rng } from '../../petri/core.mjs';

export const variants = [
  { arg: 'pod-mid', label: 'Loss 1, fight 1: the pod, midfield', note: 'push the pod to the blue dock before they push it orange', ships: 'bastion' },
  { arg: 'pod-taken', label: 'Loss 1, fight 2: they have the pod', note: 'it starts in their convoy, moving their way. take it back', ships: 'bastion' },
  { arg: 'worn', label: 'Loss 2, fight 2: your hull on their prow', note: 'your old fin stops your shots from the front', ships: 'shoal' },
  { arg: 'worn-none', label: 'Loss 2, control: no plate', note: 'same second fight, nothing was taken', ships: 'shoal' },
  { arg: 'worn-noshield', label: 'Loss 2, ablation: plate mass only', note: 'the plate weighs but does not block', ships: 'shoal' },
];

function clearPoint(w, x, y) {
  for (let i = 0; i < 60; i++) {
    const yy = y + (i % 2 ? i : -i) * 0.7;
    if (!rocksNear(w, { x, y: yy }, 5).length) return { x, y: yy, r: 5 };
  }
  return { x, y, r: 5 };
}

function podBrain(taken) {
  const state = { pod: null, home: null, recovery: null, init: false };
  const base = today('bastion', {
    extra: (w, s) => {
      const P = state.pod, H = state.home;
      if (!P || !P.alive) return null;
      return (q, k, t) => {
        const px = P.x + P.vx * t, py = P.y + P.vy * t;
        const hx = H.x - px, hy = H.y - py, hm = Math.hypot(hx, hy) || 1;
        const sx = px - hx / hm * 1.0, sy = py - hy / hm * 1.0;
        const d = Math.hypot(q.x - sx, q.y - sy);
        const ahead = ((q.x - px) * hx + (q.y - py) * hy) / hm;
        const dPod = Math.hypot(q.x - px, q.y - py);
        const along = (q.vx * hx + q.vy * hy) / hm;
        return 10 * ((d) / 8) ** 2 + 4 * Math.max(0, ahead) / 10 - 0.8 * along * Math.exp(-0.5 * (dPod / 6) ** 2);
      };
    },
  });
  return {
    name: taken ? 'wonder:pod-taken' : 'wonder:pod-mid', state,
    act(w, team) {
      if (!state.init) {
        state.init = true;
        state.home = clearPoint(w, 30, 0); state.home.r = 3;
        state.recovery = clearPoint(w, -30, 0); state.recovery.r = 3;
        const pod = w.ships[1];
        pod.d = { ...pod.d, mass: 215, radius: 1.2, hull: 1e5, linearDrag: 0.05 };
        pod.side = 2; pod.rank = 'pod'; pod.hull = 1e5; pod.shield = 0;
        pod.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
        state.pod = pod;
        const rand = rng(w.seed * 16411 + 73);
        const crew = w.ships.filter(s => s.side === 1);
        if (taken) {
          pod.x = 8; pod.y = state.home.y * 0.3; pod.vx = 1.5; pod.vy = 0;
          pod.yaw = headingOf(1, 0);
          crew.forEach((s, i) => {
            const a = Math.PI + (i - (crew.length - 1) / 2) * 0.55 + (rand() - 0.5) * 0.2, r = 5 + rand() * 6;
            s.x = pod.x + Math.cos(a) * r; s.y = pod.y + Math.sin(a) * r; s.vx = 3; s.vy = 0;
            s.yaw = headingOf(pod.x - s.x, pod.y - s.y);
          });
        } else {
          pod.x = 0; pod.y = 0; pod.vx = 0; pod.vy = 0; pod.yaw = headingOf(1, 0);
          crew.forEach((s, i) => {
            const a = rand() * Math.PI * 2, r = 24 + rand() * 10;
            s.x = Math.cos(a) * r; s.y = Math.sin(a) * r; s.vx = 0; s.vy = 0;
            s.yaw = headingOf(-s.x, -s.y);
          });
        }
        const h = w.hero;
        h.x = -28; h.y = -25;
        for (let i = 0; rocksNear(w, h, 4).length && i < 40; i++) h.y -= 1;
        h.vx = 0; h.vy = 0; h.yaw = headingOf(pod.x - h.x, pod.y - h.y);
        w.briefing = { t: 0, x: h.x, y: h.y, vx: 0, vy: 0, yaw: h.yaw, yawRate: 0 };
      }
      const P = state.pod;
      P.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false };
      if (!w.verdict && w.hero.alive && P.alive) {
        if (dist(P, state.home) <= state.home.r) w.verdict = 'They took the pod home';
        else if (dist(P, state.recovery) <= state.recovery.r) w.verdict = 'Pod recovered';
      }
      base.act(w, team);
    },
    scene(g, w, { X, Y, s }) {
      if (!state.pod) return;
      for (const [d, col, lab] of [[state.recovery, '#79dcff', 'YOUR DOCK'], [state.home, '#ff9f5a', 'THEIRS']]) {
        g.strokeStyle = col; g.lineWidth = 2; g.beginPath(); g.arc(X(d.x), Y(d.y), d.r * s, 0, 7); g.stroke();
        g.fillStyle = col; g.font = 'bold 12px system-ui'; g.textAlign = 'center'; g.fillText(lab, X(d.x), Y(d.y) - d.r * s - 6);
      }
      const P = state.pod;
      g.strokeStyle = '#ffe492'; g.lineWidth = 2.5; g.beginPath(); g.arc(X(P.x), Y(P.y), (P.d.radius + 1.2) * s, 0, 7); g.stroke();
      g.fillStyle = '#ffe492'; g.font = 'bold 12px system-ui'; g.textAlign = 'center'; g.fillText('POD', X(P.x), Y(P.y) - (P.d.radius + 2.4) * s);
    },
  };
}

function wornBrain(mode) {
  const base = scrapWeld('combat_only');
  let done = false;
  return {
    name: 'wonder:' + mode, state: base.state ?? {},
    act(w, team) {
      if (!done) {
        done = true;
        if (mode !== 'worn-none' && team.length) {
          const carrier = team.find(s => s.rank === 'rival') ?? team[0];
          attachPhysicalWeld(w, carrier, {
            id: 900, cls: 'Vanguard', gunName: 'Lasers', inertia: 60,
            x: carrier.x, y: carrier.y, vx: carrier.vx, vy: carrier.vy, yawRate: 0,
            d: { mass: 80, radius: 1.2 },
          }, { enableShield: mode === 'worn', enableGun: false });
        }
      }
      base.act(w, team);
    },
    stats: base.stats ? () => base.stats() : undefined,
    scene: base.scene ? (g, w, v) => base.scene(g, w, v) : undefined,
  };
}

export default function carryover(arg = 'pod-mid') {
  if (arg === 'pod-mid') return podBrain(false);
  if (arg === 'pod-taken') return podBrain(true);
  return wornBrain(arg);
}
