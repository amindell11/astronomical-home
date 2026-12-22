# Petri

A deterministic top-down fight sandbox with the game's flight integrator, yaw servo, guns, shields, harpoon rope and an endless rock field. 50 Hz fixed step. No dependencies. Same code runs headless in Node and in the browser.

```
node run.mjs --brain today:shoal --bot circle,rush,kite,cover,slash --seeds 16 --trace out/x.json
python plot.py out/x.png out/x.circle.json --window 6        # trails, 4 time slices; --blind hides labels and ranks
node serve.mjs --open                                        # fly it: http://localhost:4517, picks up every seat's brains
```

## Write a brain

`<seat>/brains/<name>.mjs`, default export `(arg, opts) => ({ name, act(w, team), draw?(ctx, w, {X, Y, s}) })`. `act` runs every tick with the living enemies and sets each ship's `cmd` = `{thrust, strafe, yaw, fire}` in [-1, 1]. Optional `export const variants = [{ arg, label, note, ships: 'shoal', team, density }]` names the menu entries. `draw` is shown when the player presses Tab: draw the group's thinking, it is the curtain test made visible. Run yours headless with `--brain ../opus/brains/x.mjs:shoal --ships shoal`.

The useful parts of `core.mjs`:

- `makePlanner({samples, steps, dt, ...}).solve(w, ship, cost, face)`: the same shape as the game's planner. `cost(s, k, t, u)` scores predicted state `s` at step `k`. An idea that fits here ports to the game as one cost term. `face(s, t)` is the heading the nose holds in the prediction. Returns `path`, which is what you share with wingmen.
- `safety(s, k, ship, rocks, mates)`: rocks and wingmen, add it to your cost.
- `perceive(w, ship)`: the hero as that ship last saw them, late by its reaction delay, extrapolated, with `age`. Honest behind rocks. Use it, never `w.hero`, for anything a ship knows.
- `gunner(w, ship, {hold, faceOnly})`: aims with the pilot's wander and fires when lined up and clear. Call it after setting thrust and strafe.
- `tether(w, a, b, opts)`: hook a rope between two ships. `clearLine`, `rocksNear`, `lead`, `dash`, `foes`.

`brains/today.mjs` is the shipped squad planner's cost terms with the shipped faction weights. Copy it to start.

## Calibration, and what it does not claim

Enemy aim wander is scaled by 1.8, because at 1.0 the circling autopilot lost almost every fight and the owner reports that circling wins most of theirs. At 1.8 it still loses more than it should to Bastion (see the table), so Petri is harsher than the game there. Real players also have missiles, mods and better judgement. Rocks do not drift or break. Stances, limping, cloak timing, Bastion's ram and enemy keystones are not modelled. `today` has no stances. Trust comparisons between brains here, not absolute win rates.

## Bumps, and the switch that makes them match the game

Until 2026-12-22 every bump between ships did damage here, and rocks were over three times too gentle. The game's rules are now in `core.mjs`, off by default so old runs repeat exactly. New work passes `bump: 'game', heals: 'all'` to `createWorld`. To rerun an old script without touching it, set `PETRI_BUMP=game PETRI_HEALS=all`. `wrecks: 'soft' | 'rock'` (`PETRI_WRECKS`) decides whether a dead hull hurts to hit. The game has no dead hulls yet, so that one is a choice.

## Baseline, 16 seeds each, 1 rival and 3 minions

| player policy | vs shoal | vs bastion | vs veil |
|---|---|---|---|
| circle | 50% | 31% | 94% |
| rush | 44% | 75% | 94% |
| **kite** | **100%** | **100%** | **100%** |
| cover | 75% | 100% | 100% |
| slash | 88% | 38% | 94% |

One policy, stay long and back away from whoever is nearest, beats all three. By the different answer test, today's factions are costumes. That is the number to change.

## Scenery

A brain may also return `scene(ctx, w, {X, Y, s})`. The page always draws it, unlike `draw`, which only shows while Tab is on. Anything the player must be able to see (wrecks, cargo, a finish line) goes in `scene`.

## Telling factions apart

`lead/tell_apart.mjs` and `.py`: every faction flies the same hulls, a linear classifier guesses which is which from motion alone, tested on unseen maps and on an unseen player style. Guessing is 33%.

## Winning without killing

A brain may set `w.verdict = 'They got away with the wreck'`. The fight ends there and counts as a loss for the player.

## Fights that don't end in a wipe: `petri/more.mjs`

`const more = reinforce(w, 'shoal')`, then `more(); bot.act(...); brain.act(w, foes(w)); step(w)` each tick. A squad of two lands on the game's own 55 u ring, facing you, 2 s after two or fewer are left. Every third squad brings a rival. In the real game 72% of squads land with a friend still alive and two or three enemies are about most of the time. Don't stop on `over(w)`: an empty field isn't the end. Stop on time, death or `w.verdict`. `lead/more_check.mjs` runs it against several brains. Our bots shoot down 7 to 20 ships a minute, real players about 4, so read it per minute and not per fight.

## Friendly fire

In the game a shot that meets the shooter's friend stops there and does full damage (`friends: 'game'`, or `PETRI_FRIENDS=game`). Until 2026-12-22 Petri let it through, or with `hullsStopShots` stopped it without damage. The switch is off by default so old runs repeat exactly. New work turns it on. Petri's `gunner` already holds fire while a friend is in the way, as the game does.
