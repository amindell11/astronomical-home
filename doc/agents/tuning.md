# Preview tuning targets

> STATUS: living — branch-triggered reference for making something tunable in the preview host; pointed at from `AGENTS.md`.

A *tuning target* is one thing the owner tunes in the preview panel (`Window/Preview Host`): the sector jump, the run recap, the HUD. Each is one editor class beside `TuningTarget` in `Editor/Game/Preview/Targets/`, naming its feel profiles and its entries. The panel opens on a target and draws only its knobs.

## What is tunable

A thing is tunable when all three hold:

- **Its knobs live in a feel profile the shipped game references** — a ScriptableObject on the `GameHost` prefab or on a prefab it builds. The panel edits that asset in place under `FeelSnapshot`, and Save writes it. A copy the game never reads tunes nothing. A profile that hangs off ship prefabs is reached through the ships the `GameHost` prefab's hangar offer references, and the target requires they share it (`ShipDeathTarget`).
- **The preview reaches it through the game's own seams** — the shipped `GameHost` prefab for Playtest; a real session, rig and presentation module for Replay.
- **Every game type stays preview-free** — owner ruling 2026-10-30 on #1270. When the editor needs a reference the game keeps private, read it through `SerializedObject`, as an inspector does (`HudTarget.CanopyProfile`). An override field, setter, getter or parameter added for the preview is the smell; stop and raise it with the user, because the fix is a healthier game seam or a staged moment.

## Adding a target

1. Add one editor class beside `HudTarget`: its name, its entries, its profiles resolved from the `GameHost` prefab, and `DrawControls` only for a control no profile owns. Every knob it shows carries a hover tooltip (`doc/agents/unity-conventions.md`). A material's inspector is one (`HangarHologramTarget`): its edits write the material asset at once, outside Save, Discard and the exit prompt.
2. Register it in `TuningTarget.All`. The bootstrap snapshots every target's profiles on entry, so Save, Discard and the exit prompt cover it with no further wiring.
3. A new entry goes in `PreviewEntry` and gets classified in `PreviewHost.IsPlaytest`. The host composes entries and stays blind to targets.
4. Pin its entries and profiles in `TuningTargetEditModeTests`.

## Replay or Playtest

- **Replay** — a timeline subject (`IPreviewSubject`) under the transport. Use it when the owner judges a moment. `Scrubs` picks the kind:
  - **Scrubbing** — a presentation module that is a function of a feel profile, a context and a time (the recap, the jump). The transport scrubs, loops and holds it.
  - **Replay from the start** — a live world the moment plays out in (`HudReplaySubject`). The panel offers play, pause, speed, loop and restart only; Restart and Loop re-compose the subject through the host. A subject with fixtures keeps its pick across Restart and Loop, and picking another re-stages. While one is selected, the host sets `Time.timeScale` from the transport: 0 paused, its speed playing. The HUD's unscaled effects (canopy blend, hit flash, instrument flicker, extraction announcement) keep real speed, so the owner re-watches them with Restart.
- **Playtest** — the shipped `GameHost` prefab, flown by the owner, with preview run records and at most swapped sectors. Use it when the feel shows only under real input and real timing.

A Replay subject reaches its state through its real cause, a *staged moment*: damage through `TakeDamage`, extraction through the sector's spine, never a setter on a runtime component. `StagedMoments` is their shared home, for preview subjects and capture scenarios alike. A moment that needs a scripted world gets a fixture sector: a prefab variant of a shipped sector in `Assets/Prefabs/Sectors/Preview/` (the HUD's `HudQuietSector` and `HudExtractionSector`), serialized on `PreviewHost`, set by `PreviewHostBootstrap` and required by `RequireEntry`.

The panel lists a target's Replay entries above its Playtest ones, and the top entry is where a switch lands when the new target lacks the running one. Two targets may share an entry (the recap and the HUD share Combat), and switching between them keeps the running world.
