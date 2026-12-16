# Testing guide

What a test must earn, how to write one, and how to run the suite. Run protocol and artifact rules: `doc/agents/testing.md`.

## What a test must earn

The suite protects what a player would notice. Every test passes these rules, and the PR that adds one names the distinct failure it catches.

1. **It guards a player's experience, or a failure nobody would see happen.** A broken prefab reference, a save that loses data and a run that cannot be replayed count. "The method sets the field" does not.
2. **It never pins a tunable number, a copy string, a font or an art value.** Read the live asset and check a relationship ("the enemy ram winds up longer than the player's"), or use numbers the test itself set. A designer changing balance must not turn the suite red.
3. **Content has one rule over the whole catalogue.** Loop over every ship, weapon, faction or locale the game loads. Never copy a test per item or list items by hand: the list goes stale and the new item is the broken one.
4. **It drives the boundary the game uses.** No reflection and no `SerializedObject` in an assertion. A test that has to reach in points at a missing seam (below). The one exception is a wiring rule: it may walk a prefab's serialized references by type, because the authored reference is what breaks.
5. **It runs in the hosted suite** unless it truly needs a GPU, real audio or LFS art. Put the tag on the method that needs it, not on the fixture.
6. **It uses the cheapest level that can see the failure,** and never waits on the wall clock for simulated time.
7. **It prefers edges between systems over isolated happy paths.** Two correct parts wired wrongly is the common bug here.

Delete a test that fails these rules. Git keeps it. Before you delete one that guarded real behaviour, break that behaviour on purpose and see another test go red.

A flaky test is a bug in the test or the game. Find which. `[Ignore("reason, issue link")]` is for a known failure with an open issue, never for an unexplained one.

## Where a test goes

```
Assets/Scripts/Editor/Tests/
├── Common/      Tests.Common    stubs and builders both assemblies use
├── EditMode/    Tests.EditMode  logic, content rules, anything without a game loop
└── PlayMode/    Tests.PlayMode  physics, activation, real prefabs in play
    └── Common/  fixtures, ShipTestFactory, TestAssets, AsyncAssert
```

- **EditMode first.** Most `MonoBehaviour` logic is reachable with `AddComponent` plus the production initialize call. `Awake` does not run there.
- File and class names match and end in `Tests`. Folders follow the game code's folders.
- A PlayMode fixture that spawns anything inherits `PlayModeWorldFixture`, which builds the game plane and cleans up.
- Look in both `Common` folders before writing a stub. A second copy of a stub belongs there.

### Categories

Each fixture carries exactly one domain category: `AI`, `MPC`, `Sectors`, `Weapons`, `Targeting`, `Objectives`, `Camera`, `UI`, `Damage`, `Physics`, `Movement`, `Core`, `Services`, `Bootstrap` or `Ships`. `-TestCategory <Domain>` runs that slice, and `-ScopeType Auto` picks domains from the diff.

Overlays:

| Tag | Meaning |
|---|---|
| `Smoke` | Fast and representative. On a method, not a fixture |
| `Slow` | Takes more than about a second |
| `RequiresGraphics` | Reads pixels, or needs a real GPU. Not hosted |
| `RequiresLfsPng` | Reads PNG art under `Assets/`. Not hosted |

### `RequiresLfsPng`

The hosted suite downloads meshes, models and ship silhouettes, and leaves other PNG art as pointer files. A test that reads that art carries this tag and runs locally. A PR that touches a tagged test, or the PNGs it reads, lists an owed-local item: `run-tests <slot> -Mode Both -TestCategory RequiresLfsPng`.

## Time in tests

Every PlayMode test runs one physics tick per rendered frame, from `LockedPacingAttribute` on the assembly's setup fixture.

- `WaitForFixedUpdate`, `WaitForSeconds` and `Time.time` cost CPU, not seconds. Thirty simulated seconds take well under one.
- `WaitForSecondsRealtime`, `Time.realtimeSinceStartup` and `Time.unscaledTime` follow the real clock. Code on the unscaled clock takes its time as an argument (`Step(float seconds)`), so a test can step it.
- Stop a loop as soon as it has its answer, with a limit in simulated time.
- A test of frame-rate behaviour sets `Time.captureDeltaTime` itself.
- Give tests that draw random numbers a fixed seed.

## Seams

Reflection in a test means the production type lacks a seam. Choose in this order:

1. **The path production already uses.** `DamageController` takes a `ShipSettings` through `PopulateSettings`, so a test builds one and calls it.
2. **A public `Configure(...)`** when the game could plausibly use it, as in `Heat.Configure` and `Missile.Configure`.
3. **An `internal` member in an editor partial** when only the editor bake or a test sets it, as in `Sector.Editor.cs`. `InternalsVisibleTo` is already set.
4. **A step that takes time as an argument.** `Update()` calls `Tick(Time.deltaTime)`, and the state measures against its own clock, as in `Heat.Tick`.

The seam lives on the class that owns the state.

## Running tests

Pool slots: `./scripts/agent_worktree_pool.sh run-tests <slot> <args>`. Elsewhere: `.\scripts\unity_test_agent.ps1 <args>`. Both queue for Unity access by themselves. Parameters: the `param` block of `scripts/unity_test_agent.ps1`.

```powershell
-Mode Both -ScopeType Auto                 # what the diff touches
-Mode EditMode -TestCategory Weapons       # one domain
-Mode PlayMode -TestFilter "PauseFlow"     # by name, | for alternatives
-Mode Both                                 # everything, the only merge-grade run
```

Exit codes: 0 passed, 1 a test failed, 2 Unity crashed or wrote no results. `results/unity-tests-agent/latest-summary.json` holds the verdict and the failures.

`scripts/unity_test_scopes.json` maps paths to modules. `-ScopeType Auto` turns the diff into modules and runs the domains their fixtures carry. A file no module covers runs the whole suite.

### Compile check

`compile-check <slot>` compiles every assembly from the files on disk in about 10 seconds, without Unity. `run-tests` runs it first.

- The last line is `COMPILE_CHECK=<pass|fail|error|stale> SECONDS=<n>`.
- `stale` means the snapshot no longer matches: a new asmdef, a package or ProjectSettings change, or a wiped `Library`. `--refresh` rebuilds it with one Unity boot, and needs a tree that compiles and has no tracked changes.
- It proves the C# compiles and nothing else.

### Hosted suite

`headless-suite.yml` runs on every push: EditMode, PlayMode and the ReSharper check, without `RequiresGraphics` and `RequiresLfsPng`. FMOD is a stub there, so code under `ASTRO_FMOD` neither compiles nor runs. A failed run reruns once.

### Routed runs

`-Routed` sends a run to an editor your work stream already holds (`unity-access` skill), in seconds instead of a cold boot.

- It attaches only. It never boots an editor and never takes a lease.
- It writes the same summary, marked `"transport": "routed"`. The merge gate refuses it as proof.
- It refuses a selection it cannot reproduce exactly: one selector per run, and no match that carries an excluded category. Run those cold.
- `-TestFilter` takes names separated by `|`, not other regex.

### When a run goes wrong

| Symptom | Cause | Fix |
|---|---|---|
| `infra_error`, no results | Unity crashed, or a compile error | Read the `.log` beside the summary |
| `-TestCategory X` runs nothing | A typo, or a fixture without its domain tag | Check the list above |
| Passes alone, fails in the full run | State left by an earlier test | `doc/Diagnosis_Loop_Cookbook.md`, full-run-only failures |
