# Set-dressing concepts, round 1 (2026-11-28)

16 images, 2 per prompt, from Codex image generation (`gpt-6-astra`). Every run got the same four reference images, in this order:

- `style-refs/station-dress-shoal.png`, `-veil.png`, `-bastion.png`: repair, mod station and armory in each faction's dress, cropped from `fd7-factions-copper.png` on `evidence/outpost-kit` (the drawn look on Copper Turquoise).
- `style-refs/combat-scale-copper.png`: an in-game Copper Turquoise frame showing the player ship, asteroids and the background, cropped from `evidence/locale-captures`.

`prompts.json` has the full prompt (shared style block plus the per-object text) for each id. `tasks/*.md` is the exact packet sent to `codex exec`. `sheets/` has one contact sheet per prompt and `r1-overall-sheet.png`.

Gemini was not run.
