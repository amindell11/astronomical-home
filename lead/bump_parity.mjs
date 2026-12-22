// Old core and new core must agree to the last digit while the switches are off.
import crypto from 'node:crypto'; import { pathToFileURL } from 'node:url'; import today from '../petri/brains/today.mjs';
const [file] = process.argv.slice(2); const core = await import(pathToFileURL(file).href); const H = crypto.createHash('sha1'); let ev = 0;
for (const f of ['shoal', 'bastion', 'veil']) for (let seed = 28601; seed <= 28604; seed++) { const w = core.createWorld({ seed, team: { faction: f, minions: 3, rivals: 1 } }), b = today(f); w.hero.cmd = { thrust: 1, strafe: .4, yaw: .2, fire: true }; while (w.t < 40 && w.hero.alive) { b.act(w, core.foes(w)); core.step(w); } ev += w.events.length; H.update(JSON.stringify([w.events, w.ships.map(s => [s.x, s.y, s.hull, s.shield])])); }
console.log(ev, H.digest('hex'));
