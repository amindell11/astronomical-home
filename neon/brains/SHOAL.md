# Using the Shoal brain in your own scene

```js
import shoal from '../neon/brains/shoal.mjs';
const b = shoal('shoal'); // or 'shoal_trophy' to spawn your prior-death cyan ship
// every tick, before step(w):
b.act(w, team);
```

That is all it needs on a standard Petri rock map. It only commands ships passed in `team`.

- **What it spawns on tick 0:** an amber salvage pile (`b.stats().pile`, radius `10.5 u`) near a rock on the squad's side, plus three loose derelict hulls (`b.stats().hulls`, `armed: false`, `rank: 'salvage'`, `value: 0.92`). Any dead Shoal ship (`side === 1`) becomes an armed loose hull (`value: 1.0`), and if the player dies their ship spawns as a `2.0`-value armed hull (`isTrophy: true`).
- **Towing and throwing:** `shoal.mjs` watches `w.tethers` for any player rope attached to a body in `b.stats().hulls` (including standard `Harpoons.cs` Trawl ropes) and also resolves direct hero-to-wreck collisions so a player can shove or punt wrecks with WASD and Space.
- **Intrusion geometry:** Shoal ignore bystanders outside their pile (`intrusion = exp(-max(0, dPile - 14) / 9)`). In a shared job scene, center contested stops inside or right beside `b.stats().pile`.
- **Controls and ablations:** `shoal('shoal_nodock')` or `{ allowBank: false }` disables haul-out banking. `{ derelicts: 0 }` omits the three initial derelicts. To remove the hand-written `helpGoodwill` term (recommended for shipped or shared tests), use `lead/neon5/shoal_ablate.mjs` with `{ noHelp: true }`.
- **Visuals:** `b.scene(ctx, w, view)` draws the amber pile, loose hulls, ropes, and bolted hull shields even when the Tab debug overlay is off; `b.draw(ctx, w, view)` draws optional debug labels.
