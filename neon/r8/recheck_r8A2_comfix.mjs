// Re-verify Block R8-A2 ripping arms (641101..641148, n=48) after exact closed-form COM & inertia fix in ripBossPlate.
// Updates blockR8A2_fetchcost.json so every reported number reproduces bit-for-bit against production neon/r6/weld_phys.mjs.
import fs from 'node:fs';
import { createWorld, step, foes, dist, nose, clearLine, rng, SHIPS } from '../../petri/core.mjs';
import { attachPhysicalWeld } from '../r6/weld_phys.mjs';
import shoalR8 from './shoal_r8_dev.mjs';
import { late } from '../../opus/r3/pilots.mjs';
import { ring26 } from '../../opus/r4/hands.mjs';
import { newcombe, pct, mean } from '../r6/stats.mjs';

const SEEDS = Array.from({ length: 48 }, (_, i) => 641101 + i);
const RAD = Math.PI / 180;
const HANDS = {
  best10: { see: 0.3, wander: 4, start: 8, tighten: 2, lose: 0.7 },
  typical: { see: 0.3, wander: 18, start: 36, tighten: 2, lose: 0.7 },
};
const brush = (P, every) => ({ act(w, h) { P.act(w, h); if (w.t % every < 0.16) h.cmd.strafe = Math.floor(w.t / every) % 2 ? 1 : -1; } });

function runBossRip(fetchFix, handName) {
  const hand = HANDS[handName];
  let won = 0, alive = 0, unf = 0, totRips = 0, totRopes = 0, totRewelds = 0, totT = 0, farN = 0, totN = 0;
  const hms = [], kms = [];
  for (const seed of SEEDS) {
    const w = createWorld({ seed, density: 0.35, aimLoose: 1.8, bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft', team: { faction: 'shoal', minions: 0, rivals: 1 } });
    const b = shoalR8('shoal', {
      derelicts: 0, allowBank: false, allowRip: true, fetchFix,
      onInit(ww, team) {
        const boss = team.find(s => s.rank === 'rival') ?? team[0];
        for (let i = 0; i < 3; i++) attachPhysicalWeld(ww, boss, { id: 800 + i, cls: 'ValisMinion', gunName: 'LightRippers', inertia: SHIPS.ValisMinion.inertia, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy, yawRate: 0, d: { mass: SHIPS.ValisMinion.mass, radius: 1.12 } }, { enableShield: true, enableGun: true });
      },
    });
    const h = w.hero, basePilot = brush(late(ring26(w, { hands: hand, side: 'plain', pull: 0 })), 5), hr = rng(seed * 7331 + 19);
    let seenBoss = [], hwx = 0, hOn = 0, hookT = -9, ammo = 3, reload = 0, e0 = 0, hits = 0, boss = null;
    while (w.t < 90 && h.alive && foes(w).length) {
      basePilot.act(w, h);
      if (!boss) boss = foes(w)[0];
      if (ammo < 3 && (reload += 0.02) >= 6) { ammo++; reload = 0; }
      if (boss?.alive) {
        seenBoss.push({ t: w.t, x: boss.x, y: boss.y, vx: boss.vx, vy: boss.vy });
        while (seenBoss.length > 1 && w.t - seenBoss[1].t >= hand.see) seenBoss.shift();
        const sb = seenBoss[0], age = w.t - sb.t, px = sb.x + sb.vx * age, py = sb.y + sb.vy * age;
        hOn += 0.02; hwx += -hwx * 0.02 / 0.5 + Math.sqrt(2 * 0.02 / 0.5) * hr.gauss();
        const sigDeg = hand.start + (hand.wander - hand.start) * Math.min(1, hOn / hand.tighten);
        const errAng = Math.atan2(py - h.y, px - h.x) + hwx * sigDeg * RAD, dP = Math.hypot(px - h.x, py - h.y) || 20;
        const curAim = { x: h.x + Math.cos(errAng) * dP, y: h.y + Math.sin(errAng) * dP, pad: 1.6 };
        const myTow = w.tethers.find(r => r.a === h && r.isTrawl);
        if (myTow) {
          if (w.t - hookT >= 0.45) { const bn = nose(boss); b.press({ x: boss.x + bn.y * 40, y: boss.y - bn.x * 40 }); }
        } else if (ammo > 0 && dist(h, boss) < 30 && clearLine(w, h, boss) && (w.t - hookT) > 1.5 && boss.welds?.length) {
          ammo--; hookT = w.t; b.press(curAim);
        }
      }
      b.act(w, foes(w)); step(w);
      if (w.tick % 5 === 0) { const F = foes(w); totN++; if (F.length && F.every(s => dist(s, h) > 60)) farN++; }
      for (; e0 < w.events.length; e0++) {
        const e = w.events[e0];
        if (e.e === 'hit' && e.by === 0) hits++;
        if (e.e === 'rip_plate') totRips++;
        if (e.e === 'hook' && boss && e.by === boss.id) totRopes++;
        if (e.e === 'weld' && w.t > 0.1) totRewelds++;
      }
    }
    const mins = Math.max(0.05, w.t / 60);
    if (h.alive) alive++;
    if (h.alive && !foes(w).length) { won++; kms.push(1 / mins); } else { if (h.alive) unf++; kms.push(0); }
    hms.push(hits / mins); totT += w.t;
  }
  const n = SEEDS.length;
  return { n, won, wonPct: pct(won, n), alivePct: pct(alive, n), unfPct: pct(unf, n), meanT: +(totT / n).toFixed(1), rips: +(totRips / n).toFixed(2), bossRopes: +(totRopes / n).toFixed(2), rewelds: +(totRewelds / n).toFixed(2), farPct: +(100 * farN / Math.max(1, totN)).toFixed(1), hm: mean(hms), km: mean(kms) };
}

const data = JSON.parse(fs.readFileSync(new URL('./blockR8A2_fetchcost.json', import.meta.url), 'utf8'));
for (const [name, ff] of [['base', false], ['fetchFix', true]]) {
  for (const [k, hand] of [['b10_rip', 'best10'], ['typ_rip', 'typical']]) {
    const r = runBossRip(ff, hand);
    data.arms[name][k] = r;
    console.log(`${name.padEnd(8)} ${k.padEnd(8)} won=${r.wonPct}% (${r.won}/48) unf=${r.unfPct}% meanT=${r.meanT}s h/m=${r.hm} k/m=${r.km} ropes=${r.bossRopes} rew=${r.rewelds}`);
  }
}
data.ci = {
  b10_rip_ff_vs_base: newcombe(data.arms.fetchFix.b10_rip.won, 48, data.arms.base.b10_rip.won, 48),
  typ_rip_ff_vs_base: newcombe(data.arms.fetchFix.typ_rip.won, 48, data.arms.base.typ_rip.won, 48),
  b10_rip_vs_guns_ff: newcombe(data.arms.fetchFix.b10_rip.won, 48, data.arms.fetchFix.b10_guns.won, 48),
  typ_rip_vs_guns_ff: newcombe(data.arms.fetchFix.typ_rip.won, 48, data.arms.fetchFix.typ_guns.won, 48),
};
console.log('Updated CIs:', JSON.stringify(data.ci));
fs.writeFileSync(new URL('./blockR8A2_fetchcost.json', import.meta.url), JSON.stringify(data, null, 2));
console.log('Saved post-COM-fix blockR8A2_fetchcost.json');
