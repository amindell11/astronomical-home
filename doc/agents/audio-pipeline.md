# Audio pipeline

> STATUS: living — branch-triggered reference, read before audio work (FMOD, anything under `audio/`, code touching `FMODUnity`); pointed at from `AGENTS.md`. Arc: #987.

The owner designs every sound in FMOD Studio; agents wire events and parameters. The Studio project is `audio/fmod/` (`Astronomical.fspro`), its built Desktop banks are committed under `audio/fmod/Build/`, and `audio/fmod/Build/GUIDs.txt` is the export of every event, bus and parameter path the banks hold.

## Where sound work happens

The owner designs in the primary tree: Studio, Ableton and the owner's Unity editor keep fixed paths there, and their unsaved or uncommitted edits under `audio/` are the design in progress. Agents ship that design like any other change, from a slot, as a PR that auto-merges when green (owner ruling, 2026-12-02). Agents write nothing there but main's fast-forward.

- **Copy, don't edit.** Copy the event, folder and audio-file metadata the owner saved, plus its clips, from the primary tree's `audio/fmod/` into the slot. A clip ships when the project imports it (`audio/fmod/Metadata/AudioFile/`).
- **Scaffolds, bank builds and the GUID export run on the slot's project**, so the slot's banks hold exactly what its metadata holds. The owner's other uncommitted Studio edits stay out of the PR.
- **C#, prefab wiring and the evidence tests** are ordinary slot work through the normal loop.
- **Ship it right away.** Open the PR as soon as the slot is green, with auto-merge on; a green PR with nothing owed lands with no instruction.
- **After the merge,** run `./scripts/agent_worktree_pool.sh sync-primary`. Anything that still differs from main stays the owner's uncommitted edit.
- **The stray report after each sync counts untracked paths under `audio/` as the owner's design**, not strays; anything else an agent left there is a stray.

## Studio and `fmodstudiocl`

- **`fmodstudiocl` runs only while no `FMOD Studio.exe` process is running.** On an open project it deletes Studio's unsaved-changes backup, and Studio never sees the CLI's edits. Check the process list first.
- **Agent scripts live in `audio/tools/`, never `audio/fmod/Scripts/`.** Studio runs every script in that folder on each project load; `audio/tools/scaffold_laser_fire.js` is the model.
- **`-script` persists only what `project.save()` writes.** A script that throws before the save leaves the project untouched: validate first, save last.
- **Banks are built by the CLI and committed.** A *new* bank also needs an editor bank refresh and a commit of `Assets/Resources/FMOD/FMODStudioSettings.asset`: the runtime loads banks from the `MasterBanks`/`Banks` name lists stored there, so an unlisted bank silently never loads in fresh slots and CI.
- **`-build` leaves `Build/GUIDs.txt` as it was.** Regenerate it after the build with a `-script` that calls `studio.project.exportGUIDs()`.
- **Pre-create events and parameters with `-script`**, so code and Studio agree on event paths and parameter names before the owner designs the sound.

## Unity's built-in audio and the FMOD Setup Wizard

Unity's built-in audio stays off (`m_DisableAudio: 1` in `ProjectSettings/AudioManager.asset`): every sound is an FMOD event, and an `AudioSource` plays nothing. The committed settings hide the FMOD Setup Wizard; when it reappears, decline every page and close it, then check that Source Type is still "Single Platform Build" (`../../audio/fmod/Build/Desktop`) before committing `FMODStudioSettings.asset`.

## Runtime rules

- Prefabs reference events through `EventReference` (an `event:/` path plus its GUID), so FMOD's picker works locally; code names a parameter through a `const string …Parameter = "Name"`. `FmodWiringEditModeTests` checks every referenced event path, every bus path a script names, and every such constant as `parameter:/Name`, against `GUIDs.txt` on the hosted suite, where the stub cannot; a Studio rename of any of them therefore fails CI, not the game.
- Setting a parameter or label the loaded bank lacks is silent: the call returns `ERR_EVENT_NOTFOUND`, nothing logs it, and the event plays on. The parameter-constant check and the evidence tests catch it, so code naming a new parameter lands with its Studio parameter and rebuilt banks. A new locale prefab plays without a `Locale` label until Studio gets one, and fails the music evidence tests meanwhile.
- A 3D event started without `set3DAttributes` goes virtual: silent, with no error. `WeaponFireAudio` sets them at the fire point.
- A sustained instance on a moving object is attached with `RuntimeManager.AttachInstanceToGameObject`, so FMOD moves it with the object every frame; `ChargeWeaponAudio` attaches to the weapon and detaches when it stops the instance.
- Doppler needs a velocity on the instance. Attached through the `Rigidbody` overload, the instance gets that body's `linearVelocity` from `RuntimeManager` every frame (`MissileAudio` passes the missile's); the plain `GameObject` overload sends position and orientation only, and its `nonRigidbodyVelocity` flag derives velocity from frame-to-frame motion, clamped to 20 units/s. A one-shot placed with position-only 3D attributes (`PlayOneShot(event, position)`, `position.To3DAttributes()`) has no velocity; `ShipDamageAudio` builds its one-shots with `RuntimeUtils.To3DAttributes(transform, body)` instead. The listener carries the other half: `CameraListener` sends the camera's in-plane follow velocity, so pitch shifts follow motion on screen. Its `Update` replaces `StudioListener`'s, so its `nonRigidbodyVelocity` flag is never read; frame-differencing would be wrong anyway, since the pan point's height follows the zoom and would read every zoom as motion.
- A charge weapon's event is keyed off on the shot (`keyOff`), never stopped: the timeline runs on from its sustain point into the release. Any other return of the charge-up to zero stops it with fade-out.
- The camera's listener, `CameraListener` (a `StudioListener`), sits on `ListenerPanPoint` and attenuates from `ListenerPlaneAnchor`, the point on the game plane beneath the camera. The pan point's height scales with the orthographic zoom, so a sound at the screen's side edge pans the same at every zoom. Event ranges are in plane units: FMOD's default 1–20 silences the zoomed-out screen edge, about 30 units from centre, so a new 3D event takes the weapon events' max distance of 115.
- Batch `-executeMethod` tooling runs before FMOD's editor startup: call `FMODUnity.EventManager.Startup()` before `EventReference.Find`.
- Live Update is on in every editor run (port 9264) and cannot be switched off per run: FMOD fixes its init flags before the platform callback handler runs. A port collision restarts FMOD without it, harmlessly.
- Players get Live Update only as development builds (Default platform: Development). To tune a standalone build live, build with `scripts/build_game_player.ps1 -LiveUpdate`, run the exe, and connect Studio to it (File → Connect to Game).
- `BatchModeAudioOutput` (the Default platform's callback handler) selects `NOSOUND` in batch mode; `ASTRO_FMOD_OUTPUT=<FMOD.OUTPUTTYPE>` overrides it for one run.

## The FMOD stub

`Packages/manifest.json` names the real package by its local vendor tarball; the hosted runner cannot reach that path, so `headless-suite.yml` points the manifest at `src/fmod-stub/` before Unity boots. The stub compiles and never plays: only the FMOD types the game touches, every method a no-op, package version `0.0.1` so `ASTRO_FMOD` (the real-package define) stays off.

- **A new FMOD member the game uses → the same member in the stub**: same type, namespace and signature, no-op body, copied from the vendor package in `D:\amind\git\vendor\fmod\fmodstudio20400.tgz`. The compiler enforces it: the hosted suite fails to compile until the member exists. An overload whose extra parameter is a `UnityEngine.Object` is the exception: it binds silently to a `bool` overload (`Object` converts to `bool`), so add that stub overload by hand.
- **A new FMOD component placed on a prefab → its stub `.cs.meta` carries FMOD's real script GUID** (from the same tarball). `FmodWiringEditModeTests` fails on the missing script otherwise.
- The stub grows when the hosted suite demands a member, never ahead of use.

## Verifying sound

- **Batch evidence**, with the real package: `run-tests <slot> -Mode PlayMode -TestCategory Audio`. The evidence test logs `[FMOD] … output=NOSOUND`, one instance `PLAYING`, and the `Heat` parameter equal to the weapon's heat fraction.
- **Audio evidence**: `ASTRO_FMOD_OUTPUT=WAVWRITER` writes `fmodoutput.wav` into the Unity project folder (gitignored; fixed name, so one run at a time). The writer mixes in realtime, so a test must keep the event alive for its length.
- **By ear**: play in the editor with the Game view's Mute Audio off (FMOD mutes its master bus while `EditorUtility.audioMasterMute` is set, batch runs included) and tune in Studio through Live Update. Live Update edits persist only after save, bank build and a play-mode restart.
