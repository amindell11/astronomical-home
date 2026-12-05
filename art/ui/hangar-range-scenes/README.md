# Hangar range scenes

The prototype behind the hangar console's top weapon glass: each weapon firing, seen from above, on a shared 60-unit lane. The owner approved it as the design for the in-game scenes. The Unity code under `Scripts/UI/Hangar/Displays/Range/` ports its defaults.

| File | Role |
|---|---|
| `scenes.js` | Everything the page does: the game numbers, the named knobs, the firing replays and the drawing. The spec the Unity scenes port. |
| `shell.html` | The page around the script: layout, the knob panel, Export and Import. |
| `build.py` | Bakes `out/index.html` from the two files above, inlining the console's fonts from `Assets/Visuals/Ui/Fonts`. Run `python build.py`, then open the output in a browser. |
| `weapon-numbers.json` | Every game number the page uses, with its source file and field, and whether it was read directly or derived. |
| `NOTES.md` | Per scene: what it stages, which numbers drive it, and the open questions from the design rounds. |

The game numbers in `scenes.js` are a snapshot. The Unity scenes read them live from the weapon prefabs, so a rebalance moves the game without touching this page. To tune a look, turn the knobs on the page, press Export, and copy the values onto `Assets/Settings/UI/HangarRangeLook.asset`.
