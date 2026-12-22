import { createWorld, rng, dist, makeShip, FACTIONS, headingOf, clearLine, rocksNear } from '../../petri/core.mjs';
import bastion from '../r4/shared.mjs';
import shoalShared from '../../neon/brains/shoal_shared.mjs';
import veil from '../../opus/brains/veil.mjs';


export function arena(seed, withMid=1, spread=.55){
  const w = createWorld({ seed: +seed, density: .4, team: [], hullsStopShots: true });
  const R = rng(+seed * 3461 + 933), h = w.hero;
  h.alive = false; h.cloaked = true; h.x = 600; h.y = 600; h.hull = 1e6; h.d = { ...h.d, hull: 1e6 };
  w.briefing = { t: -1e4, x: 600, y: 600, vx: 0, vy: 0, yaw: 0, yawRate: 0 };
  const C = { shoal: { x: -130 * +spread, y: -90 * +spread }, bastion: { x: 130 * +spread, y: -90 * +spread }, veil: { x: 0, y: 140 * +spread } };
  for (const c of [...Object.values(C), { x: 0, y: 0 }]) rocksNear(w, c, 90);
  const free = s => { for (let n = 0; n < 60 && rocksNear(w, s, s.d.radius + .5).length; n++) { s.x += 3; s.y += 2; } return s; };
  const mk = (side, rank, f, x, y, yaw) => { const s = makeShip(w, w.ships.length, side, rank, ...FACTIONS[f][rank], x, y, yaw); free(s); w.ships.push(s); return s; };
  const crewShips = (C0, side, f) => [0, 1, 2, 3].map(i => { const a = i * 1.7 + R(), r = 12 + R() * 8, s = mk(side, i === 0 ? 'rival' : 'minion', f, C0.x + Math.cos(a) * r, C0.y + Math.sin(a) * r, headingOf(C0.x - (C0.x + Math.cos(a) * r), C0.y - (C0.y + Math.sin(a) * r))); return s; });
  const wreck = (x, y, vx = 0, vy = 0, ward = false) => { const s = mk(2, 'minion', 'shoal', x, y, R() * 6.28); s.rank = 'salvage'; s.vx = vx; s.vy = vy; s.ward = ward; s.loose = true; s.fixture = true; return s; };

  const B = crewShips(C.bastion, 3, 'bastion'), S = crewShips(C.shoal, 4, 'shoal'), V = crewShips(C.veil, 1, 'veil');
  const ownHulks = [0, 1, 2].map(i => { const a = R() * 6.28, r = 18 + R() * 14; return wreck(C.shoal.x + Math.cos(a) * r, C.shoal.y + Math.sin(a) * r); });
  const midHulks = +withMid ? [wreck(-20 * +spread, 0, 2, 1), wreck(25 * +spread, 20 * +spread, -1.5, -0.5)] : [];
  const wardBody = wreck(C.bastion.x - 6, C.bastion.y + 4, 0, 0, true);
  const pile = { x: C.shoal.x, y: C.shoal.y, r: 10.5 };
  const brains = [
    { name: 'bastion', side: 3, team: B, home: C.bastion, brain: bastion({ hatches: [{ x: C.bastion.x - 12, y: C.bastion.y }, { x: C.bastion.x, y: C.bastion.y + 10 }, { x: C.bastion.x + 12, y: C.bastion.y }] }) },
    { name: 'shoal', side: 4, team: S, home: C.shoal, brain: shoalShared({ pile, hulls: +withMid === 2 ? ownHulks : [...ownHulks, ...midHulks], allowBank: false }) },
    { name: 'veil', side: 1, team: V, home: C.veil, brain: veil('veil', { centre: C.veil, patch: 55 }) },
  ];

  const empty = { ...w.briefing, id: -1, alive: false, cloaked: true, cmd: { fire: false }, dealt: 0, side: -1, x: 9999, y: 9999, vx: 0, vy: 0, yaw: 0, yawRate: 0, hull: 1, shield: 0, gun: { range: 1, speed: 1 }, d: { radius: 1 } };
  const seen = [null, null, null];

  function acquire(i) {
    const own = brains[i].team.filter(s => s.alive);
    if (w.tick % 5 !== 0 && seen[i]?.alive) return seen[i];
    let best = 1e9, who = empty;
    for (const c of brains) { if (c === brains[i]) continue; for (const q of c.team) { if (!q.alive) continue; for (const s of own) { const d = dist(s, q); if (d < 70 && d < best && clearLine(w, s, q)) { best = d; who = q; } } } }
    if (seen[i] !== who) { for (const s of own) { s.seen.length = 0; s.known = null; s.seesFoe = false; } seen[i] = who; }
    return who;
  }
  function order(i, opp) {
    const team = brains[i].team.filter(s => s.alive); if (!team.length) return;
    const real = w.hero; w.hero = opp;
    try {
      for (const s of team) { s.seesFoe = opp.alive && dist(s, opp) < 70 && clearLine(w, s, opp); if (s.seesFoe) s.seen.push({ t: w.t, x: opp.x, y: opp.y, vx: opp.vx, vy: opp.vy, yaw: opp.yaw, yawRate: opp.yawRate }); }
      brains[i].brain.act(w, team);
    } finally { w.hero = real; }
  }
  return {w,crews:brains,B,S,V,midHulks,ownHulks,wardBody,C,hatches:[{x:C.bastion.x-12,y:C.bastion.y},{x:C.bastion.x,y:C.bastion.y+10},{x:C.bastion.x+12,y:C.bastion.y}],
    oldAct(){
      const targets=brains.map((_,i)=>acquire(i));
      for(let i=0;i<brains.length;i++)order(i,targets[i]);
    }
  };
}

