// E37. The whole Veil question again under the game's own collision rules (PETRI_BUMP=game PETRI_HEALS=all), fresh maps 533401..533448, with a middling pilot added and causes of death.
// RULES, before running:
//  (a) as in E36: best10+ gets out at least 15 points less often against 'last' than against the Veil as it is and than against 'wrong', both intervals clear of 0.
//  (b) as in E36: quiet5 isn't worse against 'last', interval not wholly below 0.
//  (c) for hands like people's, shooting stops being the best way past the 'last' Veil if neither best10+ nor typical+ beats quiet5 there, interval not wholly above 0.
//  (d) coasting survives rocks that bite if quiet5 against the Veil as it is stays within 15 points of what it got in E36 (60%).
import { appendFileSync, writeFileSync } from 'node:fs'; import veil from '../brains/veil4.mjs'; import { foes, dist, wrap, headingOf } from '../../petri/core.mjs'; import { run } from './why.mjs';
const [N = 48, base = 533401, tag = 'held'] = process.argv.slice(2), F = `e37_${tag}_${base}.jsonl`; if (process.env.PETRI_BUMP !== 'game' || process.env.PETRI_HEALS !== 'all') throw new Error('run this with PETRI_BUMP=game PETRI_HEALS=all'); writeFileSync(F, '');
for (let i = 0; i < +N; i++) for (const last of [false, true, 'wrong']) for (const p of ['best10+', 'typical+', 'quiet5', 'quiet']) { let n = 0, off = 0, d = 0, line = 0; const each = S => { const w = S.w, h = w.hero; if (w.tick % 5) return; for (const s of foes(w)) { const r = dist(s, h); if (r > 58) continue; const a = Math.abs(wrap(headingOf(s.x - h.x, s.y - h.y) - h.yaw)); n++; off += a; d += r; line += a < 0.26; } };
  const r = run(+base + i, 'veil', 'new', p, { each, brain: () => veil('veil', { last, dodge: false }) }); appendFileSync(F, JSON.stringify({ last: String(last), ...r, off: +(off / Math.max(1, n) * 57.3).toFixed(0), r: +(d / Math.max(1, n)).toFixed(0), inline: +(line / Math.max(1, n)).toFixed(3), n }) + '\n'); }
