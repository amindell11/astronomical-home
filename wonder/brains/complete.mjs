// Complete faction wrappers for the round-10 matrix: each objective brain owns ships in gun range or on the objective;
// the faction chase owns only ships outside their own gun range and free of objective work. Objective state/stats pass through.
import relic from '../../astra/brains/relic.mjs';
import scrapWeld from '../../neon/brains/scrap_weld.mjs';
import vane2 from './vane2.mjs';
import chase2 from './chase2.mjs';
import chase from '../../lead/brains/chase.mjs';
export const variants = [
  { arg: 'bastion', label: 'Complete Bastion: bring it back + overrun', note: 'recover the disabled ship intact', ships: 'bastion' },
  { arg: 'shoal', label: 'Complete Shoal: scrap weld + trailer', note: 'stop them welding their dead onto the living', ships: 'shoal' },
  { arg: 'veil', label: 'Complete Veil: slow vane + pacer', note: 'park in a sightline; do not shoot a seeing camera', ships: 'veil' },
];
const far = (w, s, p) => Math.hypot(s.x - p.x, s.y - p.y) > s.gun.range * 0.95;
function combine(objective, chaser, free) {
  const out = {
    name: 'wonder:complete', state: objective.state,
    act(w, team) {
      objective.act(w, team);
      const saved = team.map(s => ({ ...s.cmd }));
      chaser.act(w, team);
      team.forEach((s, i) => { if (!free(w, s)) s.cmd = saved[i]; });
    },
  };
  if (objective.stats) out.stats = () => objective.stats();
  if (objective.scene) out.scene = (g, w, v) => objective.scene(g, w, v);
  if (objective.draw) out.draw = (g, w, v) => objective.draw(g, w, v);
  return out;
}
export default function complete(arg = 'bastion') {
  if (arg === 'shoal') {
    const objective = scrapWeld('weld');
    return combine(objective, chase2('trailer2', { when: far }), (w, s) => Math.hypot(s.x - w.hero.x, s.y - w.hero.y) > s.gun.range * 0.95 && !w.tethers.some(r => r.a === s));
  }
  if (arg === 'veil') {
    const objective = vane2('vane2');
    return combine(objective, chase('pacer', { when: far }), (w, s) => {
      const S = objective.state.subject;
      return Math.hypot(s.x - w.hero.x, s.y - w.hero.y) > s.gun.range * 0.95 && (!S || Math.hypot(s.x - S.x, s.y - S.y) > 46);
    });
  }
  const objective = relic('haul');
  return combine(objective, chase2('overrun', { when: far }), (w, s) => Math.hypot(s.x - w.hero.x, s.y - w.hero.y) > s.gun.range * 0.95 && (!w.cargo || Math.hypot(s.x - w.cargo.x, s.y - w.cargo.y) > 15));
}
