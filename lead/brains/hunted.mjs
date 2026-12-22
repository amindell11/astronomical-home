// Three ways to be chased, each on its own faction's ships and today's flying. A ship turns its back only when it is too far off to shoot well.
import chase from './chase.mjs'; import chase2 from '../../wonder/brains/chase2.mjs';
export const variants = [
  { arg: 'shoal', label: 'Chased by Shoal: they follow your trail', note: 'run, and look at where they fly', ships: 'shoal' },
  { arg: 'bastion', label: 'Chased by Bastion: they charge past you', note: 'run, and look at where they fly', ships: 'bastion' },
  { arg: 'veil', label: 'Chased by Veil: they fly alongside', note: 'run, and look at where they fly', ships: 'veil' },
];
// Share of its own gun range beyond which a ship chases: the earliest that didn't make the squad easier to beat (gate_sweep.mjs).
const GATE = { shoal: 0.95, bastion: 0.65, veil: 0.65 };
export default (arg = 'shoal') => { const when = (w, s, p) => Math.hypot(s.x - p.x, s.y - p.y) > s.gun.range * GATE[arg]; return arg === 'shoal' ? chase2('trailer2', { when }) : arg === 'bastion' ? chase2('overrun', { when }) : chase('pacer', { when }); };
