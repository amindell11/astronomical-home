// Messenger: squads arrive where they were TOLD you are. Everything anyone knows is one kind of thing, a sighting with a time on it, and the freshest one wins.
// Who may pass a sighting to the next squad is the only thing that differs. Veil: anyone, dead or alive. Bastion: only a captain, up to the moment he dies. Shoal: only the living, so somebody has to get away.
// The next squad lands 6 to 12 s after nobody alive has fresh news of you.
// After landing, everyone uses their own eyes (Doubt). A ship that has lost you may pick up your engine trail: old sightings lying in space. Drifting with engines off leaves none.
import { foes, dist, clearLine, headingOf, rocksNear, makePlanner, safety, aimYaw, createWorld } from '../../petri/core.mjs';
import doubt from './doubt.mjs';
export const RING = 55, FAR = 70;
const snap = (w, h) => ({ t: w.t, x: h.x, y: h.y, vx: h.vx, vy: h.vy, yaw: h.yaw, yawRate: h.yawRate }), newer = (a, b) => b && (!a || b.t > a.t) ? b : a;
/** rule: 'seen' lands them on what they were told, 'today' on the true position, 'dice' as far off as a random past mistake in a random direction. experiment: waiting ships don't exist until they land, instead of sitting far away. */
export default function messenger(faction = 'veil', { carry = faction, rule = 'seen', per = 3, gap = [6, 12], trail = true, dice = [100], lost = 4, experiment = false } = {}) {
  const b = doubt(faction, { share: 'own', eyes: 'round' }), wait = [], out = [], live = [], runners = new Map(), log = [], marks = [];
  let told = null, empty = null, next = 0, landed = 0, hold = 0, rnd = null, ready = false;
  const say = k => { if (k) told = newer(told, k); };
  const land = (w, S) => { const h = w.hero; if (carry === 'shoal') for (const s of live) if (s.alive) say(s.known);
    const now = snap(w, h), a1 = rnd() * 6.283, far = dice[Math.floor(rnd() * dice.length)], C = rule === 'today' ? now : rule === 'dice' ? { ...told, x: h.x + Math.cos(a1) * far, y: h.y + Math.sin(a1) * far } : { ...told }, a0 = rnd() * 6.283;
    log.push({ t: w.t, err: dist(C, h), age: w.t - told.t, x: C.x, y: C.y, hx: h.x, hy: h.y, taken: h.taken, killed: out.filter(s => s.shot).length });
    S.forEach((s, i) => { const a = a0 + (i - (S.length - 1) / 2) * 8 / RING; Object.assign(s, { alive: true, x: C.x + Math.cos(a) * RING, y: C.y + Math.sin(a) * RING, vx: 0, vy: 0, yawRate: 0, yaw: headingOf(-Math.cos(a), -Math.sin(a)), seen: [], known: { ...C } });
      for (const k of rocksNear(w, s, 3)) { const L = dist(s, k) || 1; s.x = k.x + (s.x - k.x) / L * (k.r + 4); s.y = k.y + (s.y - k.y) / L * (k.r + 4); } live.push(s); });
    landed = w.t; empty = null; };
  const flee = (w, s) => { let m = runners.get(s.id); if (!m) runners.set(s.id, m = { plan: makePlanner({ samples: 32 }), o: { thrust: 1, strafe: 0 } }); const k = s.known ?? w.briefing, L = dist(s, k) || 1, ux = (s.x - k.x) / L, uy = (s.y - k.y) / L, head = headingOf(ux, uy);
    if ((w.tick + s.id) % 6 === 0) { const rocks = rocksNear(w, s, 40); m.o = m.plan.solve(w, s, (q, j) => safety(q, j, s, rocks, []) - 0.2 * ((q.x - s.x) * ux + (q.y - s.y) * uy), () => head); } s.cmd = { ...m.o, yaw: aimYaw(s, head), fire: false }; };
  return { name: `messenger:${faction}:${carry}:${rule}`, log, marks, get told() { return told; }, get waiting() { return wait.length; }, get lands() { return empty === null || !wait.length ? null : hold; },
    act(w) { const h = w.hero;
      if (!ready) { ready = true; rnd = (() => { let z = (w.seed * 2654435761) >>> 0; return () => ((z = (z * 1664525 + 1013904223) >>> 0) / 4294967296); })(); told = { ...w.briefing }; const all = w.ships.filter(s => s.side === 1); while (all.length) wait.push(all.splice(0, per)); wait.flat().forEach((s, i) => { s.x = 4000 + 40 * i; s.y = 4000; if (experiment) s.alive = false; }); hold = 0; empty = -99; landed = -99; }
      for (const s of wait.flat()) { s.cmd = { thrust: 0, strafe: 0, yaw: 0, fire: false }; s.vx = s.vy = 0; s.seen.length = 0; s.known = null; }
      for (let i = live.length; i--;) { const s = live[i]; if (s.alive) continue; live.splice(i, 1); s.shot = true; out.push(s); if (carry === 'veil' || (carry === 'bastion' && s.rank === 'rival')) say(s.known); }
      for (const s of live) if (s.known && (carry === 'veil' || (carry === 'bastion' && s.rank === 'rival'))) say(s.known);
      if (trail && w.tick % 25 === 0) { if (Math.abs(h.cmd.thrust) > 0.2 || Math.abs(h.cmd.strafe) > 0.2) marks.push(snap(w, h)); while (marks.length && w.t - marks[0].t > 15) marks.shift(); }
      if (trail && w.tick % 10 === 0) for (const s of live) if (!s.known || w.t - s.known.t > 1) for (let i = marks.length; i--;) { const k = marks[i]; if (s.known && k.t <= s.known.t) break; if (dist(s, k) < 30 && clearLine(w, s, k)) { s.known = { ...k }; break; } }
      let run = null; if (faction === 'shoal' && live.length === 1 && (out.length || log.length)) { run = live[0]; if (w.t - landed < 3) run = null; }
      if (run && dist(run, h) > FAR) { say(run.known); run.alive = false; run.left = true; live.length = 0; out.push(run); run = null; }
      if (live.some(s => s.known && w.t - s.known.t < 1.5)) empty = null; else if (empty === null && (!live.length || w.t - landed > lost)) { empty = w.t; hold = w.t + gap[0] + rnd() * (gap[1] - gap[0]); }
      if (wait.length && empty !== null && w.t >= hold) land(w, wait.shift());
      if (run) flee(w, run); b.act(w, live.filter(s => s !== run)); },
    get alive() { return live; }, get resting() { return !live.length && wait.length > 0; }, done: () => !live.length && !wait.length, out,
    draw(g, w, v) { g.save(); for (const k of marks) { g.fillStyle = `rgba(127,212,255,${0.5 * (1 - (w.t - k.t) / 15)})`; g.fillRect(v.X(k.x) - 2, v.Y(k.y) - 2, 4, 4); } if (told && wait.length) { g.strokeStyle = '#ffb454'; g.setLineDash([6, 6]); g.beginPath(); g.arc(v.X(told.x), v.Y(told.y), 4 * v.s, 0, 7); g.stroke(); } g.restore(); b.draw(g, { ...w, ships: [w.hero, ...live] }, v); } };
}
/** [captain, minion, minion] times n, in that faction's ships. */
export const squadsOf = (f, n = 5, per = 3) => { const [R, M] = createWorld({ seed: 1, team: { faction: f, minions: 1, rivals: 1 } }).ships.slice(1).map(s => [s.rank, s.cls, s.gun.name]); return Array.from({ length: n }, () => [R, ...Array(per - 1).fill(M)]).flat(); };
