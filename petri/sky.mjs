import { DT, SIGHT, clearLine, dist, perceive, step } from './core.mjs';

const absent = () => ({
  id: -1, side: -1, alive: false, cloaked: true, x: 9999, y: 9999, vx: 0, vy: 0,
  yaw: 0, yawRate: 0, t: -1e4, cmd: { fire: false }, dealt: 0, hull: 1, shield: 0,
  d: { radius: 1 }, gun: { range: 1, speed: 1 },
});
const pose = (s, t) => ({ t, x: s.x, y: s.y, vx: s.vx, vy: s.vy, yaw: s.yaw, yawRate: s.yawRate });
const roster = c => typeof c.team === 'function' ? c.team() : c.team;
const fixture = s => s.fixture || s.rank === 'salvage';

function remember(s, t) {
  return { ...pose(s, t), id: s.id, side: s.side, rank: s.rank, cls: s.cls, d: s.d,
    hull: s.hull, shield: s.shield, dealt: s.dealt, cmd: { fire: s.cmd.fire },
    gun: { name: s.gun.name, range: s.gun.range, speed: s.gun.speed, dmg: s.gun.dmg, rate: s.gun.rate } };
}
function sample(w, sensor, s, q, r, tick, t, cache) {
  if ((tick + s.id) % 5 === 0)
    r.seesFoe = !q.cloaked && dist(s, q) < SIGHT && clearLine(w, s, q);
  const visible = r.seesFoe && (!sensor || sensor(w, s, q));
  if (visible) {
    if (!cache.has(q)) cache.set(q, remember(q, t));
    r.seen.push(cache.get(q));
  }
  const p = perceive(w, r);
  if (!r.known) return null;
  const k = r.known;
  return { ...k, ...p, visible, sample: k };
}
function closest(s, a, b) {
  return Number(b.visible) - Number(a.visible) || dist(s, a) - dist(s, b) || a.id - b.id;
}

// Old guns take one aim point. New decisions can use every delayed track at w.contacts(ship).
export function createSky(w, crews) {
  const histories = new WeakMap(), reports = new WeakMap(), focus = new WeakMap();
  const nobody = absent(), labels = new Map();
  function localSide(q, player, own) {
    if (q === player) return 0;
    if (!labels.has(own)) labels.set(own, new Map());
    const row = labels.get(own);
    if (!row.has(q.side)) {
      const occupied = new Set(row.values());
      let n = q.side > 2 ? q.side : 3;
      while (occupied.has(n)) n++;
      row.set(q.side, n);
    }
    return row.get(q.side);
  }
  const contacts = s => reports.get(s) ?? [];
  const target = s => focus.get(s) ?? null;
  let tick = w.tick, stamp = w.t;
  function observe() {
    if (w.tick === tick) return;
    if (w.tick !== tick + 1) throw Error('Call sky.act or sky.observe after every physics step');
    const cache = new Map();
    const actors = w.ships.filter(o => o.alive && !fixture(o));
    for (const c of crews) for (const s of roster(c)) {
      if (!s.alive) { reports.delete(s); histories.delete(s); focus.delete(s); continue; }
      let tracks = histories.get(s);
      if (!tracks) histories.set(s, tracks = new Map());
      const list = [];
      for (const q of actors) {
        if (q.side === s.side) continue;
        let r = tracks.get(q);
        if (!r) tracks.set(q, r = { seesFoe: false, aim: s.aim, known: null, seen: [] });
        const result = sample(w, c.sight, s, q, r, tick, stamp, cache);
        if (result) list.push(result);
        // Core already supplies the player stream for side 1.
        if (q === w.hero && s.side !== 1) {
          if ((tick + s.id) % 5 === 0) s.seesFoe = r.seesFoe;
          if (s.seesFoe) s.seen.push(pose(q, stamp));
        }
      }
      for (const q of tracks.keys()) if (!q.alive || q.side === s.side || !actors.includes(q)) tracks.delete(q);
      list.sort((a, b) => closest(s, a, b));
      reports.set(s, list);
    }
    tick = w.tick;
    stamp = w.t;
  }

  function order(c) {
    const team = roster(c).filter(s => s.alive);
    if (!team.length) return;
    const side = team[0].side, h = w.hero, ships = w.ships;
    if (team.some(q => q.side !== side)) throw Error('A crew must share one side');
    const native = h.alive && h.side !== side &&
      !ships.some(q => q !== h && !fixture(q) && q.side !== side);
    const savedContacts = w.contacts, briefing = w.briefing, playerSide = h.side;
    const own = ships.filter(q => q.side === side && !fixture(q));
    const faces = new Map(), originals = new Map(), links = [];
    const bind = (record, key) => {
      const q = record[key], image = faces.get(q);
      if (image) { links.push([record, key, q]); record[key] = image; }
    };
    try {
      w.contacts = contacts;
      if (!native) {
        const current = new Map();
        let primary = null, best = Infinity;
        for (const s of team) {
          const all = contacts(s);
          for (const p of all) if (p.visible) {
            const prev = current.get(p.id);
            if (!prev || prev.t < p.t) current.set(p.id, p);
          }
          const aim = c.player ? all.find(p => p.id === h.id) :
            c.select ? c.select(s, all, w) : all[0];
          focus.set(s, aim ?? null);
          s.known = aim ? pose(aim.sample, aim.t) : null;
          s.seen = [];
          s.seesFoe = !!aim?.visible;
          if (aim?.visible) {
            const d = dist(s, aim);
            if (d < best || (d === best && aim.id < primary.id)) { best = d; primary = aim; }
          }
        }
        const local = [];
        for (const q of ships) {
          if (fixture(q) || q.side === side) { local.push(q); continue; }
          const p = current.get(q.id);
          if (!p) continue;
          const viewSide = localSide(q, h, side);
          const image = { ...p, side: viewSide, worldSide: p.side, alive: true, cloaked: false };
          faces.set(q, image); originals.set(image, q); local.push(image);
        }
        w.hero = primary ? faces.get(ships.find(o => o.id === primary.id)) : nobody;
        w.ships = local;
        w.briefing = nobody;
        for (const r of w.tethers) { bind(r, 'a'); bind(r, 'b'); }
        for (const b of w.shots) bind(b, 'by');
      } else for (const s of team) focus.set(s, contacts(s)[0] ?? null);
      if (native) h.side = 0;
      for (const s of own) s.side = 1;
      c.brain.act(w, team);
    } finally {
      for (const s of own) s.side = side;
      for (const [r, k, q] of links) r[k] = q;
      if (originals.size) for (const r of w.tethers) {
        if (originals.has(r.a)) r.a = originals.get(r.a);
        if (originals.has(r.b)) r.b = originals.get(r.b);
      }
      h.side = playerSide;
      w.hero = h; w.ships = ships; w.briefing = briefing;
      if (savedContacts === undefined) delete w.contacts;
      else w.contacts = savedContacts;
    }
  }
  return {
    contacts, target, observe,
    act() { observe(); for (const c of crews) order(c); },
    step() { step(w); observe(); },
  };
}

export default createSky;
