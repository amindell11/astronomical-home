# Using the Shoal brain in your own scene

```js
import shoal from '../neon/brains/shoal.mjs';
const b = shoal('shoal'); // or 'shoal_trophy' to spawn your prior-death cyan ship
// every tick, before step(w):
b.act(w, team);
```

That is all it needs on a standard Petri rock map. It commands only ships passed in `team`.

## Which version is which

| Option | Behaviour | When to use |
|---|---|---|
| Default (`homeSafe: false`) | Round 6 ordinary-squad balance. Carriers return to the pile and leave when no loose hulls remain and an attacker stays outside gun range (`49 u`). | Ordinary squads and multi-faction skies. Keeps middling-aim fights fair (`~55 to 72 s` median survival). |
| `{ homeSafe: true }` (`rHome: 48`) | Round 7 `home_and_greed` boss-building mode. Worn hulls only pay out once home is safe (`pHomeSafe` in `eBank`, `carriedVal * (1 - pHomeSafe)` in `eHero`, shield-adjusted `effHp` in `pMore`). | Dedicated boss-building encounters. Keeps carriers fighting in close range to stack 2- and 3-hull bosses while still leaving at `49 u` (`0%` 1v4 stalemate). |
| `fetchFix: true` (default) | Round 8 readable armed-hull fetch. After a plate rip, the carrier waits `1.4 s` before re-hooking, predicts drag drift on loose armed hulls, holds fire while turning toward them, and reels them back from up to `18 u` on a clear sightline. Non-armed derelict sorting stays unchanged at `9.5 u`. | Default on both `shoal.mjs` and `Shoal · Three-Hull Scrap Boss`. Pass `{ fetchFix: false }` to reproduce Round 6/7 armed-hull latch behaviour. |
| `shoal('shoal_nodock')` or `{ allowBank: false }` | Disables haul-out exits. | Finite fights or boss arenas (`Shoal · Three-Hull Scrap Boss`). |
| `neon/brains/shoal_shared.mjs` | Thin adapter for multi-faction scenes with an external world-owned prize body (`w.prize`) and `w.contacts`. | Shared skies with Bastion or Veil. |

## Core mechanics

- **Tick-0 spawns.** Creates an amber salvage pile (`b.stats().pile`, radius `10.5 u`) near a rock on the squad's side and three loose derelict hulls (`b.stats().hulls`, `armed: false`, `rank: 'salvage'`, `value: 0.92`; pass `{ derelicts: 0 }` to omit them). Dead Shoal ships (`side === 1`) become armed loose hulls (`value: 1.0`). When the player dies, their ship spawns as a `2.0`-value armed hull (`isTrophy: true`).
- **Harpoon towing, throwing, and plate ripping.** `shoal.mjs` watches `w.tethers` for any player rope on a hull in `b.stats().hulls` (using shipped `Harpoons.cs` Trawl constants). In `play.html`, press `E` to hook a wreck or ship toward your cursor and `E` again to throw it (3 charges, 6 s reload; disabled automatically when a shared harness sets `w.goesOn`). On any Shoal carrier wearing at least one bolted plate (`allowRip: true` by default), pressing `E` to hook the carrier and `E` again rips one bolted hull plate off toward the cursor (`neon/r6/weld_phys.mjs:ripBossPlate`, which recomputes exact compound COM and parallel-axis inertia).
- **Wearing a dead Shoal on your nose (`KeyQ` / `b.wear(cur)`).** In `play.html`, press `Q` on a dead loose hull (or press `Q` while holding one on `E`) to winch it tight onto Vanguard's prow (raising mass from `215` to `430 t` and rotational inertia from `210.8` to `762.569`, adding a `71.7 deg` front projectile shield plus the dead ship's own `LightRipper` with zero player bonuses). Press `Q` again to jettison it toward the cursor. While you wear their dead, Shoal recognize the prow shield to flank your tail and dive inside `9.5 u` to yank their mate back off under sustained cable tension (`> 5500 N` for `0.85 s`). Leaving `Q` untouched changes zero ticks (`maxErr = 0.000000`).
- **Per-attacker blame and actual-hull guarding.** `helpGoodwill` is gone. Both `shoal.mjs` and `shoal_shared.mjs` track weapon harm per attacker id (`b.harm(id)`) strictly from hit events on Shoal ships, ignoring rocks, wrecks, friendly fire, and shots on other factions. Hostility tracks only that attacker's weapon harm, sustained outward towing (`theft`), and crowding hulls resting inside the pile.
- **Readable stare and wreck avoidance.** Calm crews turn their noses smoothly onto an arriving ship once sighted while holding fire until the ship crowds pile hulls or attacks. Nearby loose and towed wrecks enter the same `safety(...)` obstacle term as rocks, using a mate's shared plan for mate-towed wrecks and exempting only a hull currently winching onto a weld mount.
- **Collisions and friendly fire.** Loose hull bumps follow `w.bump === 'game'` (`wrecks: 'soft'` deals zero bump damage; `wrecks: 'rock'` applies `CollisionDamageLaw` knock damage). Under `w.friends === 'game'`, bolted hull plates stop stray friendly shots as well as enemy shots, gunners hold fire when a mate crosses the line of fire, and `harm(id)` ignores hits from Shoal's own side.
- **Visuals.** `b.scene(ctx, w, view)` draws the amber pile, loose hulls, ropes, bolted shields, departure rings, and harpoon ammo pips even with Tab off. `b.draw(ctx, w, view)` draws optional debug labels.
