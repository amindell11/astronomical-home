# Range scenes: notes (fifth pass)

Prototype for the hangar's top glass (issue #1924). Open `index.html` in a browser; it needs nothing else.

This pass does two jobs:
1. Merges the fourth pass (`v4/`) with the live page as the comment helper left it (`live2/`).
2. Answers four owner comments from 2026-12-02: the kite icon and its engines, engines with more presence, bolts with some character, and a rock on the Railgun's line.

Files:
- `index.html`: the page.
- `contact.png`, `contact-game.png`: every scene at its shot and its catch, then two extra rows: the Railgun breaking and broken, the Missiles lock part closed and locked. Design size and 420 px.
- `weapon-numbers.json`: new Railgun entries `hitMask`, `rockHealth`, `rockFragments`, `rockColliderRange`; `sceneTargets` rewritten for the rock; `ionmines.stallsGuns` marked as a proposal; a note on `grenades.scenePush`.
- `v4/`, `v3/`, `v2/`, `v1/`: earlier passes, linked from the page header. `v3b/` and `live2/` are the two live read-backs.
- `work/`: the source (`scenes.js`, `shell.html`; `build.py` rebuilds the page from them), `shot.sh`, `selftest.sh`, and stills. The ones to look at: `zoom-engines.png` (the kite with jets, flame and dashes), `zoom-bolts.png` (the four shot shapes, enlarged and at 420 px), `strip-railgun.png` and `strip-railgun-game.png` (the break, ten frames).
- `work/merge/`: the three-way merge inputs and the patch scripts, in the order they were applied.

## Job 1: the merge

Done as a three-way merge with `v3b` as the base. Every line the helper added and every line v4 added is in the page, except where the two overlapped. I checked that by script.

**Four places overlapped:**

| Where | Helper (live2) | v4 | Kept |
|---|---|---|---|
| The `» ×8` mark | hidden behind an `ffMark` knob, off | removed | The helper's knob, off. The mark stays hidden. |
| Scattergun target | idle drift added | motion from the 500 N·s impulse | Both: v4's motion with the helper's drift on top. |
| Concussion knockback | a set 4 u in 0.3 s (`shove`, `shoveTime`) | derived from the wave's 8000 N·s | Both, behind a new `grenades.push` knob. `impulse` (v4) is the default; `look` is the helper's. |
| Facts table | Ion Mine row names guns | Missiles and Concussion rows | v4's two rows and the helper's one. |

**One break the merge tool did not flag.** v4 dropped two fields from the scene state (`comp`, `ff`) when it removed the mark. The helper's idle drift reads `comp`. Merged, every drifting enemy got a position that was not a number and was not drawn. I found it on the first render and restored both fields.

**OUT OF RANGE stays gone**, and the Scattergun still reads without it. From the fourth pull the pellets die at the 18 bar while the target sits 2 u past it and keeps going (`work/strip-scattergun.png`).

**The helper did more than the brief listed.** The diff also holds: a rock and break shards on the Railgun, a two-tone engine flame with `engineStyle`, the idle drift (`idleSway`, `idleYaw`), and the Concussion knockback above. All are kept. The first two are what the owner's new comments are about, so this pass builds on them.

Both read-backs carried a second document wrapper, a line at the top and a stray `</body></html>` at the end. Both are stripped from `index.html`.

## Job 2: the four comments

### 1. Kite is the default icon, and the engines sit on it
- `shipIcon` defaults to `kite`.
- **Why the flame looked off:** it left the hull at one point on the centre line, wider than the kite's tail, in the ship's own colour. The diamond and the teardrop ran together into a fish (`work/zoom-engines.png`, middle row).
- **The fix is where the engines sit.** Each icon now names the points on its own rear edge that carry an engine. A kite has two, one on each rear facet either side of the tail point. An arrow has one, in its notch. The exhaust runs straight aft from each, and the hull's edge cuts its base. The kite's tail point stays visible between the two.
- That table is `ENGINE_MOUNTS` in the source. The other icons got mounts too, so the new style works on all six.

### 2. Engines with more presence: `jets`
- I picked the short tapered flame, as a pair on the kite. Each jet is a flat white wedge, about 16 px long at design size, and only its length flickers. One colour, hard edges, no core.
- `engineStyle` is now `jets` (default), `flame` (the helper's teardrop) or `dashes` (the first look).
- White and not the ship's colour: a blue wedge on a blue kite reads as more hull. White is also what a shot is, so a lit engine and a fired gun share one ink.
- In the Ion Mine scene the pursuer's shots stop where the player's exhaust ends, whatever the style.

### 3. Bolts: a shape for each kind of shot
`boltStyle` is `shaped` (default) or `line` (the plain stroke, unchanged).

| Weapon | Shape | |
|---|---|---|
| Lasers, TurboLasers, the pursuer's fire | **needle** | Widest just behind its point, tapering to almost nothing at the tail. |
| Rippers | **slug** | A blunt block with a short nose, then a gap, then a thin tracer. |
| Scattergun | **pellet** | A dot with a thin tail. |

- **The rule behind it:** light tapers, metal is blunt. That is the surprise, such as it is. A player who has seen two of them can guess what the third weapon throws.
- TurboLasers share the needle with Lasers. They are lasers, and the pairs already set them apart.
- Each shape is one flat fill in the same ink, sized from `inkWeight`. Lengths are the old `boltLength` knobs.
- Shots still grow out of the muzzle and run out at their reach. A landed pellet still stops on the target's edge.
- The Railgun beam, the missile, and the Concussion and Ion Mine dots are not bolts and did not change.

### 4. Railgun: a rock on the line, and what breaks
The scene now runs: charge, fire, the rock breaks, the near enemy breaks, the far enemy is hit and lives, and the beam ends on it.

**What the code says** (read in agent-8, `Railguns.cs`, `AsteroidDamage.cs`, `Fragnetics/Calculator.cs`):
- **The beam hits rocks.** Its mask is ships and asteroids. A rock is one more target, taken nearest first with the ships. There is no special case for it.
- **A kill hands on only the overkill.** The beam carries on with what is left after the kill. A target that lives stops it. So does a kill that uses exactly all the damage.
- **A broken rock leaves real rocks,** 2 to 5 of them, sharing 43% of its mass and drifting apart at about 1.5 u/s. They are not struck by the shot that made them.

**Does the rock break to 75 damage? Yes, for most rocks.**

| | |
|---|---|
| Rock health | 0.5 per unit of volume |
| Range across field rocks | about 1 to 152 |
| Middle rock | 20 to 25 |
| Share that break to one 75-damage shot | about 87% |
| Rocks that can survive | only the three largest meshes, at a high mass factor |

**The staged shot:**

| Target | Health | Arrives | Result | Passes on |
|---|---|---|---|---|
| Field rock, 12 u | 24 | 75 | breaks into 4 | 51 |
| Near ValisMinion, 24 u | 36 hull | 51 | killed | 15 |
| Far ValisMinion, 44 u | 36 hull | 15 | survives | 0, beam ends at 44 u |

- **The far enemy no longer dies.** Without the rock both minions died and 3 damage ran on to 60 u. With a middle rock in the way, the beam stops on the second ship. It would take a rock of 3 health or less for both to die. I kept the far enemy because it now shows the other half of the rule: it did not break, so the beam did not go through.
- **The rock is drawn at true scale.** 24 health is 48 u³, a ball 2.25 u in radius, 26 px at the lane's scale. The helper had it at 13 px. It is now the largest thing in the lane, which is right: ships are icons, drawn larger than true, and a middle rock is still wider than one.
- **The rock is the floor's grey** (LeaderInk), a step dimmer than the helper's, so at that size it sits behind the ships and the beam.

**How breaking is drawn:**
- **The rock** is replaced by four smaller rocks inside its old outline, which drift apart at the game's speed and stay until the loop restarts. The count is the middle roll of the game's rule. `rockBreak` = `scatter` brings back the helper's shards that fly off and vanish.
- **A ship** flies apart as its own outline, cut into pieces about its middle. The pieces are thrown outward and along the beam, turn, and shrink to nothing in `breakTime` (0.6 s).
- **Everything breaks on the frame the beam fires.** The beam is instant in game, so there is no stagger from rock to ship.

`rockHull` now runs from 1 to 152 and its note gives the game's rule. At 75 or more the rock takes the hit outline and the beam stops on it. The facts table gives the true size for whatever health is set.

## Knobs: 71

The live page had 66 and v4 added 2.

- **New (3):** `global.boltStyle`, `railgun.rockBreak`, `grenades.push`.
- **Defaults changed (4):** `shipIcon` arrow → kite, `engineStyle` flame → jets, `rockHull` 15 → 24, `rockSize` 13 → 26.
- **Ranges widened (2):** `rockHull` to 152, `rockSize` to 40.
- **Notes reworded:** `inkWeight`, `plume`, `breakTime`, `farHull`, and the Concussion `shove` and `shoveTime` (they act only in `look`).

Export, Import, Reset and `?set=` work as before. An export from the live page imports cleanly. It brings the live page's arrow, flame, and 15-health 13 px rock with it, since those were its values.

## Kept against the minimal rule

The earlier lists stand (`v3/NOTES.md`, `v4/NOTES.md`). Added this pass:
- **The rock and its four fragments.** They carry the pierce rule, which the scene could only half show before.
- **A second engine mark on the kite.** Two jets where one flame was.
- **A tracer on the slug and a tail on the pellet.** Each is a second piece of one mark. `line` removes them.

## What reads at 420 px

Checked on `contact-game.png`, `work/strip-railgun-game.png` and the right-hand column of `work/zoom-bolts.png`.
- **Reads:** the two jets as a pair of light strokes behind the kite, the rock, the rock in pieces, the beam ending on the far ship, the needle as a streak that is heavier at the front.
- **Small:** the slug is a 4 px block with a 1 px tracer. The pellet is a 3 px dot. The needle's thin tail fades out, so a laser bolt looks about two thirds its length. The killed ship's pieces are four specks by the second frame.
- **Not told apart at this size:** needle against plain line, at a glance. The shapes show in motion and at design size more than in a 420 px still.

## For the Unity port

- **Jets:** one small wedge Image per mount, scaled along its length for the flicker. The mount table is six short lists.
- **Shots:** three sprites (needle, slug, pellet), stretched to `boltLength`.
- **The rock:** `rockFragments` in the source is the game's count rule and heading mix in ten lines. The glass could read `FragSettings` and the rock prefab's health per volume and stay right when they are retuned.
- **`rockBreak` = `scatter`, `engineStyle` = `flame` and `dashes`, `boltStyle` = `line`, `grenades.push` = `look`** can all be dropped once the owner has picked.

## Open questions

1. **Jets in white, or in the ship's colour?** White keeps them apart from the hull. It also puts white marks behind a red enemy.
2. **Should TurboLasers get their own shape?** They share the needle now.
3. **Is the far ship surviving the right ending?** It is what the numbers give with a middle rock. The alternative is to drop the far ship and let 15 damage run unspent to 60 u, which shows "goes through" more plainly and loses "stops on a survivor".
4. **Fragments that stay, or shards that go?** The game leaves rocks. They stay near the firing line for the rest of the loop.
5. **Rock at true scale.** 26 px is honest and large. 13 px is one knob away.
6. **No stagger in the break.** A few hundredths of a second between rock and ship would show the order the beam works in. It would also show a delay the game does not have.
7. **Concussion: `impulse` or `look`?** The owner has only seen `look` on the live page. `impulse` is the game's number and is gentler.
8. **The Ion Mine now shows something the game does not do.** The pursuer's guns stall, under NO DAMAGE, and the scene's description says so. That is the owner's proposal (`stallsGuns`), staged ahead of the change. The description on the bottom glass comes from the page's own copy of the text, not the game's.
9. **Idle drift on the Scattergun target.** It tilts up to 10° and drifts 5 px while the pellets are solved against its centre line. It also drifts while it is being shoved.
10. **The kite is narrower than the Scattergun's target radius.** The radius is 1.15 u and the kite icon is 0.75 u to its widest point, so the outermost pellets that count as landed stop up to 5 px beside the hull. With the arrow they matched. The fix is a smaller radius, which changes the pellets landed from 8, 6, 4.
11. **Carried over and still open:** a dead-stick coast as the picture of a knockback; the Scattergun target sailing to 38 u; reticle size; `pressDelay`; the reticle's red; no caution word on Concussion; enemy hulls assumed unscaled; TurboLasers spin-up has no word; the Ion Mine has no number on the floor; both blast rings are cut top and bottom; real or compressed timing per scene; the missile's 73 against a 60-unit lane; the band edges at 20 and 40; the caution wording unchecked against `doc/Glossary.md`.

## Unknowns

- **Checked headless only.** Stills, filmstrips, and the scripted pass over stepping, Export, Import and Reset in headless Chrome. No page errors at the defaults, or with: `line` bolts, `dashes` and `flame` engines, each of the other five icons, `rockBreak` = `scatter`, `rockHull` at 1 and at 80, the Ion Mine's ship camera, real timing, `push` = `look`, `shove` = `steps`, `salvo` = 2, `ffMark` on. Nobody has watched this pass run, so the jet flicker and the feel of the break are unjudged.
- **The 87% and the middle rock assume an even pick** of mesh and mass factor. The field layout rejects overlaps, which may thin out the large rocks. Nothing was run in play mode.
- **A rock's collider is off beyond 75 u of the spawner's anchor,** and a rock with no collider is invisible to the beam. The beam's 60 u is inside that. What the anchor follows was not read.
- **Mods and passives are ignored:** no damage scale on the shot, no Deep Strike (which strikes farthest first), no Shrapnel rocks (which throws and tints the fragments).
- **The fragment shares and headings are fixed for the picture.** The game rolls them, and rolls the count from 2 to 5.
- **Veil sectors use a different rock set** (seven slate meshes). Health runs 1.75 to 144 and about 86% break, so the staging holds there too.
- **The jets on the other five icons** were rendered and are free of errors, but I only looked closely at the kite and the arrow.
- The fourth pass's unknowns still stand (`v4/NOTES.md`): the lock flash's timing in game, the minion's collider size, knob extremes.
