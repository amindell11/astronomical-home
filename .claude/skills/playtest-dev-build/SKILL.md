---
name: playtest-dev-build
description: Build a standalone Windows development player from a worktree slot, verify its identity and FMOD banks, and hand the owner a clickable Play-button PowerShell launch block. Use whenever the owner asks for a playtest build, a dev build, or a batched flight pass.
metadata:
  project: astronomical-home
---

# Playtest Dev Build

Build a standalone Windows development player in a pooled worktree slot and hand the owner a one-click launch block. Use Unity Editor Preview only when explicitly requested, or when the pass needs in-editor tuning targets or a preview fixture.

## 1. Build in the slot

Run the slot's own copy of `scripts/build_game_player.ps1` (never from primary, never bypassing `unity_access`; the slot must be on a named branch, not detached HEAD):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File D:\amind\git\<slot>\scripts\build_game_player.ps1 -Playtest -LiveUpdate -BuildLabel <label>
```

- `-LiveUpdate` builds a Unity development player (FMOD Live Update on port 9264).
- `-Playtest` enables the post-run feedback prompt and stamps `playtest: true`.
- `-BuildLabel` (1–32 chars of `A-Z a-z 0-9 . _ -`) stamps `build-identity.json`.
- For batched flight passes (`fly/owner-flights-N`), build once per flight only when the owner says they are ready to fly.
- The script empties `<slot>/build/game/` first and writes one JSON line on stdout with `exe`, `buildDir`, `log`, and `streamingAssetsDir`.

## 2. Verify before handoff

Read `exe` and `streamingAssetsDir` from the script's JSON line — never reconstruct the player layout yourself. Check both:

1. `<streamingAssetsDir>/build-identity.json` matches the slot's `HEAD` commit SHA, `"dirty":false`, and the requested label.
2. Every FMOD Desktop `.bank` file in `<streamingAssetsDir>` (master, strings, and content banks) is present and non-empty.

Also check `git -C D:\amind\git\<slot> status -sb` — if the build dirtied any tracked file, clean or report it before pool verbs.

## 3. Hand off with a clickable Play block

Lead the reply with a plain fenced `powershell` code block containing one `Start-Process` line using the exact `exe` path from step 1:

````markdown
```powershell
Start-Process "D:\amind\git\<slot>\build\game\Andromeda.exe"
```
````

- T3 Code attaches its clickable **Play** button automatically to any plain `powershell` fenced block.
- Never wrap the launch command in `html_render` or a custom HTML card, and never hand off a bare `.exe` path without the command.
- Follow the block with the commit SHA, PR link, verification result (identity + banks), and a short list of what to test.
