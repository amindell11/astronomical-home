// Does the belief track the truth? Prints calibration of dry-belief against the real lockout.
import { createWorld, fight } from '../../petri/core.mjs';
import tempo from '../brains/tempo.mjs';
import { PLAYERS } from './bots2.mjs';
for (const f of ['shoal', 'bastion', 'veil']) for (const b of ['mash','steady','fitful','bluff','kite']) { let a = [], z = [], rows = []; for (let i = 0; i < 4; i++) { const br = tempo(f, {}); const w = createWorld({ seed: 40 + i, team: { faction: f, minions: 3, rivals: 1 } }); w.hero.d = { ...w.hero.d, hull: 1e9 }; w.hero.hull = 1e9; for (const s of w.ships) if (s.side) { s.d = { ...s.d, hull: 1e9 }; s.hull = 1e9; } fight({ world: w, brain: br, bot: PLAYERS[b](i), seconds: 60 }); for (const [t, d, l] of br.trace) if (t > 8) (l ? a : z).push(d); rows.push(`${br.beat.burst.toFixed(1)}/${br.beat.quiet.toFixed(1)}/${br.beat.patience.toFixed(1)}`); }
  const m = x => (x.reduce((p, q) => p + q, 0) / x.length).toFixed(2); let auc = 0, n = 0; for (let i = 0; i < a.length; i += 3) for (let j = 0; j < z.length; j += 7) { auc += a[i] > z[j] ? 1 : a[i] === z[j] ? 0.5 : 0; n++; }
  console.log(f, b, 'belief when truly dry', m(a), 'when loaded', m(z), 'locked share', (a.length / (a.length + z.length)).toFixed(2), 'AUC', (auc / n).toFixed(2), ' burst/quiet/patience', rows.join(' ')); }
