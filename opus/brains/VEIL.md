# Using the Veil brain in your own scene

```js
import veil, { fireFlare } from '../opus/brains/veil.mjs';
const b = veil('veil', { centre: { x: 0, y: 0 } });   // centre: the middle of the patch they look after (they look after 52 u around it)
// every tick, before step(w):
b.act(w, foes(w));
```

That's all it needs. It gives orders only to the ships you hand it.

- **What it looks at:** the player, any live ship with `side` 2 or more (hulls, other factions), and anything in `w.flares`. A thing is interesting when its velocity changes in a way drifting can't explain. So a thrown hull is worth a look and a parked one isn't.
- **A missile at nobody:** `fireFlare(w, ship)`. The brain moves it with the game's numbers. If your harness already calls `flyFlares(w)` every tick, it won't be moved twice.
- **It narrows core sight.** Core lets a ship see all round. This drops anything outside 60 degrees either side of the nose, except within 10 u.
- **Not in the brain:** `job` (three stops), `atWork` (starts everybody off unaware), `eyes` (squads landing), `chasers` (Shoal on your tail). They live in the same file, and you can leave them all out.
- **Controls:** `{ deaf: ['flare'] }` can't notice missiles. `'you'`, `'ship'`, `'wreck'` and `'shots'` do the same for the rest.
- **A pilot on the real rack:** `few(inner, { goal, i }, { total })` in `opus/r3/few.mjs`. Two missiles, one back every 10 s.

`node opus/r3/standalone.mjs` runs it with nothing from me but the brain.

**Round 5.** The Veil to use is `veil5.mjs` with `{ last: true, calm: 12, mates: true }`. Add `learn: true` and they remember which side trouble came in from (`round5.md`). They only file something once it's gone for good, 25 s unseen or dead, so one visit plays exactly as before.
