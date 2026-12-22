// Fly the arrival (opus/r4/arrive_held.mjs, last version). The page shows both as "Mystery": one is the round-4 Veil, one is today's. Which is which is in opus/r4/arrive_fly_key.txt.
// Nothing to do and nothing is explained. After the scout has gone by, the two ships stay in their patch and you can try whatever you like on them.
import veil from './veil4.mjs'; import today from '../../petri/brains/today.mjs'; import { stage, PATCH } from '../r4/opening.mjs'; 
const SCENE = { from: 80, speed: 19, path: true, when: 12 };
export const blind = true;
export default (arg = 'a') => { let S = null; const b = arg.endsWith('b') ? veil('veil', { patch: PATCH }) : today('veil'); return { name: 'first seconds', act(w, team) { if (!S) { S = stage(w, SCENE); w.bump = 'game'; w.heals = 'all'; } S.act(); b.act(w, team.filter(s => s.alive)); }, draw(...a) { b.draw?.(...a); } }; };
const V = { team: { faction: 'veil', minions: 2, rivals: 0 }, density: 0.22 };
export const variants = [{ ...V, arg: 'fly-a' }, { ...V, arg: 'fly-b' }];
