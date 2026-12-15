# Design the best shield effect

This is a competition. Three models got this same brief at the same time: Gemini 4 Neon,
GPT-6.3 Astra and Claude Fable 5.2. The game's owner watches all three entries side by
side and picks a winner, and the winner's shield goes into the game.

How you work is entirely up to you. Paint it, model it, write it as a shader, draw it
frame by frame, build it in Unity, Blender or a web page, try one idea or ten. This brief
tells you what the game looks like, what the shield has to say, and what the owner needs
to see at the end. Everything between is your call.

The owner calls the current shield "super boring and basic". A tidier version of it loses.

## The game

A top-down 2.5D space shooter in Unity 6 (URP) with an orthographic camera. Ships are 3D
models that roll as they turn, drawn with ink outlines and simple shading. The repo is
`D:\amind\git\astronomical-home`.

## The design language

`doc/design/Art/Style.md` is the authority, so read it first. In short: bold, hand-drawn
spacecraft against luminous, layered space. Confident ink contours, broad colours, a few
decisive light and shadow planes. Effects mix hand-drawn shapes with restrained, local
bloom. The mood is adventurous and daring.

Look at these:

| File | What it shows |
|---|---|
| `doc/design/assets/Pasted image 20260923020110.png` | The combat style target the owner chose. It has a shield in it. That is a reference for the mood, not a design to copy. |
| `cannon_beats.png`, `cannon_realtime.mp4` (beside this brief) | Real in-game capture from this month: ships, background, a shipped weapon effect, and the current shield in panel 4. |
| `scattergun_beats.png`, `scattergun_realtime.mp4` (beside this brief) | Another shipped weapon effect, in game. |
| `dash_frames.png`, `dash.mp4` (beside this brief) | The hand-drawn dash. |
| `shoal_wide.jpg` (beside this brief) | How bright and colourful the backgrounds get. |
| `src/Asteroids3D/Assets/Visuals/Vfx/` | Every shipped effect's art. |

What the owner has said about other effects, as a guide to their taste:

- Turned down a first dash as "random gunk coming out the back".
- Turned down weapon-style banded colour on the ship abilities as "too fire / laser-y".
- Turned down see-through panes drawn as solid glass objects, for those same abilities.
- Picked flat, angular, see-through streaks with a faint tint and a thin crisp pale edge,
  and later hand-drawn frames in a flat-brush style.

None of that was about shields, so weigh it yourself.

## What the shield does

A ship has a shield over its hull. Damage hits the shield first. Once the shield is gone,
hits hurt the hull.

| Moment | What happens in the game |
|---|---|
| Full | Nothing is happening to it. The owner wants a full shield to be faintly visible. |
| Hit | Damage lands at a known point on the ship, with a known amount. Some weapons hit many times a second. |
| Break | The shield reaches zero. This is a big moment in a fight. |
| Down | No shield, until recharge starts 2 to 6 seconds after the last damage. |
| Recharge | It climbs from empty to full over roughly 2 to 19 seconds, depending on the ship. Any damage interrupts it. |
| Full again | It reaches its maximum. |

The game also knows the current and maximum shield values at every instant, if you want
to show how strong the shield is.

## What has to be true

- It reads at game size. A ship is about 60 to 150 pixels long on screen.
- The player can still see the ship, its outline and which way it points.
- It reads over both dark space and bright cyan, blue and orange nebulae.
- A hit, a break and a recharge can't be mistaken for each other.
- One design serves every ship, small and slim or big and blocky, tinted by faction:
  Bastion `#2BD2F7`, Shoal `#FE861A`, Veil `#A8F63B`, and the player's `#82BFC2`.
- It works when a ship's shield covers only its front half. One upgrade does this.
- Direct missile hits skip the shield, and the shield must not react to them.
- It can be built in Unity URP and look like what you showed. Several shielded ships fight
  at once and the game already runs slowly at full screen, so keep it cheap. No
  full-screen passes.

Bubble, ring, hull-hugging skin, plates, something nobody has thought of: open.

## What to hand in

The owner has to be able to watch your shield move, and see every moment in the table
above, both up close and at game size, on a current ship from the game. A video, a
self-contained web page, a Unity capture: your choice of form.

Put these in your own folder:

- the thing to watch, with its filename starting `ENTRY`
- one still image that sells it, named `POSTER`
- your source files
- `NOTES.md`, under a page: the idea, how it would be built in Unity, and anything you
  faked or couldn't check

Leave your model's name off the visuals, so the owner can judge them blind.

Look at your own work moving at game size before you hand it in, and be honest with
yourself about whether it beats two strong rivals.

## House rules

These protect other people's work. They aren't about your design.

- Write only inside your own folder. The repo at `D:\amind\git\astronomical-home` is the
  owner's live copy, with unsaved work in it. Read anything, change nothing, and run no
  git command that writes.
- Don't look in the other entrants' folders.
- Use the current ships: `src/Asteroids3D/Assets/Visuals/Ships/<Name>/<Name>.fbx` with the
  paint beside it. Drawings under `art/ships/*/concepts/` can be out of date, and an
  earlier round was thrown out for using one.
- Unity editors are shared with other agents. If you want one, read
  `.claude/skills/unity-access/SKILL.md` and `.claude/skills/agent-worktree-pr-loop/SKILL.md`
  first, and use only a worktree slot that reports FREE. Never take, park or close anyone
  else's slot or editor.
- Open no pull requests, issues or comments. Nothing gets published.
- Never print, copy or save an API key.
- Do the work yourself, without starting other agents.

## Current implementation, if it helps

`src/Asteroids3D/Assets/Scripts/UI/PlayerState/ShieldUI.cs` and
`src/Asteroids3D/Assets/Visuals/Ships/_Shared/ShieldGlow.shader`. The current look is a flat
UI image. You aren't bound by either.
