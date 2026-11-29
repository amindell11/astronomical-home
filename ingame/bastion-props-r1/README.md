# Bastion props in game, round 1 (2026-11-29)

The eight Bastion props imported into the game and filmed in play mode. Capture only: the placement is not committed and there is no PR yet.

- `bastion-props-ingame-sheet.png`: six stills, three at camera half-height 15 and three at 25.
- `bastion-props-camera15.mp4`, `bastion-props-camera25.mp4`: a ship carried past the cluster, about 10 s of game time each.
- `stills/`: the same six frames, 960x540.
- `scenario/`: the two capture-only scenarios.

## What is in the slot

Pool slot `agent-8`, branch `task/bastion-props`, based on main at 050aefdf0.

- `Assets/Visuals/Environment/Props/Bastion/<Prop>/`: the FBX at 1.5x, `Shadow.png`, `Light.png`, `Ink.png`, `Region.png`, one drawn-surface material per palette region the prop uses, and `<Prop>.prefab`. No colliders, no scripts.
- `Assets/Visuals/Environment/Props/Bastion/Materials/`: four shared lamp materials, orange.
- Hull materials are copies of `Armory Bastion Bone.mat` with the prop's colour, masks and the livery region mask. Red, oxblood, bone and dull bone are the Bastion station's colours; dark steel is one step lighter than the station's. Contours use `Outpost Contour.mat`.

## How it was filmed

`CaptureScenarioPlayModeTests` with the scratch scenarios, windowed, gizmo profile None (the game alone, with presentation). `TuningSector` with the `CopperTurquoise` locale. The scenario instantiates the prefabs under the sector, tipped and spun, beside `Armory Bastion Model.prefab`, spawns a Crimson and sets its velocity each step so it passes the cluster. `ASTRO_FMOD_OUTPUT=NOSOUND` for the run, because the audio device was busy.

## What this is not

- Not a Bastion sector: there is none to load, so it is the tuning sector's asteroid field with one locale.
- Not the player's flight camera: it is the capture runner's view, set to the same half-heights, following the ship.
- The ship is a Crimson pushed along by the scenario, not flown.
- The sound engine's debug box is in the top-left of every frame.
- There is no gun buoy or dock in game, so the armory stands in as the anchor.
