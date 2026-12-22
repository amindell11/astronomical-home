// Fly the introduction (opus/r4/meet.mjs). The page shows both as "Mystery": one is my Veil with the higher bar for shooting (last true, calm 12), one is today's. Which is which is in opus/r4/arrive_fly_key.txt.
// Nothing to do and nothing is explained. The scout crosses at 18 s. After that the two ships stay about and you can try whatever you like on them.
import veil from './veil4.mjs'; import today from '../../petri/brains/today.mjs'; import { stage, SET } from '../r4/meet_stage.mjs';
export const blind = true;
export default (arg = 'a') => { let S = null; const b = arg.endsWith('b') ? veil('veil', { patch: SET.patch, calm: 12, last: true }) : today('veil'); return { name: 'first seconds', act(w, team) { if (!S) { S = stage(w); w.bump = 'game'; w.heals = 'all'; } S.act(); b.act(w, team.filter(s => s.alive)); }, draw(...a) { b.draw?.(...a); } }; };
const V = { team: { faction: 'veil', minions: 2, rivals: 0 }, density: 0.22 };
export const variants = [{ ...V, arg: 'fly-a' }, { ...V, arg: 'fly-b' }];
