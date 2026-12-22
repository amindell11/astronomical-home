# Using the Shoal brain in your own scene

```js
import shoal from '../neon/brains/shoal.mjs';
const b = shoal('shoal'); // or 'shoal_trophy' to spawn your prior-death cyan ship
// every tick, before step(w):
b.act(w, team);
```

That is all it needs on a standard Petri rock map. It only commands ships passed in `team`.

- **What it spawns on tick 0:** an amber salvage pile (`b.stats().pile`, radius `10.5 u`) near a rock on the squad's side, plus three loose derelict hulls (`b.stats().hulls`, `armed: false`, `rank: 'salvage'`, `value: 0.92`). Any dead Shoal ship (`side === 1`) becomes an armed loose hull (`value: 1.0`), and if the player dies their ship spawns as a `2.0`-value armed hull (`isTrophy: true`).
- **Towing, throwing, and `play.html` controls:** `shoal.mjs` watches `w.tethers` for any player rope attached to a body in `b.stats().hulls` (exact `Harpoons.cs` Trawl constants) and resolves hero-to-wreck bumps. In `play.html`, press `E` to hook a wreck or ship toward your cursor and `E` again to throw it (3 charges, 6 s reload; disabled automatically when a shared harness sets `w.goesOn`).
- **No goodwill score; actual-hull guarding:** `helpGoodwill` is deleted. Hostility tracks only weapon harm (`packHarm`), sustained outward towing (`theft`), and crowding actual hulls resting inside the pile (so throwing their wrecks away removes both what they guard and pulls interceptors after the escaping hulls).
- **Readable stare and zero-timer haul-out:** Calm crews turn their noses smoothly onto an arriving ship once sighted while keeping fire held until the ship crowds their pile hulls or attacks. When no loose hulls remain and an attacker stays outside gun range, survivors return to their finished pile and leave visibly with their salvage.
- **Controls and multi-faction adapter:** `shoal('shoal_nodock')` or `{ allowBank: false }` disables haul-out exits. `{ derelicts: 0 }` omits the three initial derelicts. Multi-faction scenes with an external prize body use `neon/brains/shoal_shared.mjs`.
- **Wreck avoidance and collision rules:** both `shoal.mjs` and `shoal_shared.mjs` include nearby loose and towed wrecks in the same `safety(...)` obstacle term as rocks (using a mate's shared plan for mate-towed wrecks, and exempting only a hull currently winching onto a weld mount). Loose hull bumps in `shoal.mjs` follow `w.bump === 'game'` (`wrecks: 'soft'` deals zero bump damage; `wrecks: 'rock'` applies `CollisionDamageLaw` knock damage).
- **Visuals:** `b.scene(ctx, w, view)` draws the amber pile, loose hulls, ropes, bolted shields, departure rings, and harpoon ammo pips even with Tab off; `b.draw(ctx, w, view)` draws optional debug labels.
