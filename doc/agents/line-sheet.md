# Line sheet

Every companion, crew and enemy line lives in one file:
`src/Asteroids3D/Assets/Settings/Game/Companion/LineSheet.csv`. The game reads that file and nothing else. The owner ruled it the single canonical source on 2026-11-28 (#1653). A Claude Sheet, "Andromeda line sheet", mirrors it for editing on any device. The old "Companion and Enemy Lines" doc is retired.

## Columns

`ID, Category, Moment, Faction, Speaker, After, Line, Status, Grade, Grade notes, Context`. The game reads ID, Moment, Faction, Speaker, After, Line and Status. The rest are for people.

- **Grade:** the owner's letter grade for the line as worded now (`A+` to `F`), blank until graded. Rewording a line clears its grade and grade notes.
- **Grade notes:** the owner's feedback on the wording.
- **Context:** what the line is for: when it plays, what it needs, where it came from.
- **Status:** only `In game` rows load. `Later` waits for a feature the game doesn't have yet, and Context says which. `Draft` is written but not signed off. To cut a line, set its Status to `Cut` in the sheet; the next sync deletes the row from both, and git history keeps the old wording.
- **Faction:** blank means any sector.
- **After:** blank opens the exchange. `any` follows any opening line from another speaker in the same moment and faction. An ID follows only that line. `either` can open, or follow an opening line from another speaker.
- **Pools:** rows that share a moment, faction and speaker are interchangeable, and the game picks one at random.
- **IDs** are never reused, even after a row is cut.
- **Moment** must name a line slot on `CompanionLines.asset`. A row naming an unknown moment, or a reply that can never play, fails the load, and the line tests catch it.
- **sector-entered** lines are the companion's alone. Enemies don't know the player has arrived yet (owner, 2026-11-28).
- **rival-introduced** plays over a sector's first-wave close-up until the player has earned that faction's ship. After that, the same close-up plays a **combat-start** exchange instead, so rival hails live only in combat-start, never copied. Later waves roll for combat-start (`laterWaveLineChance` on the companion feel), and combat-start is once-per-run: a heard line waits for the next run (owner, 2026-11-29).

The file is plain CSV: a cell with a comma, a quote or a line break is wrapped in double quotes, and a quote inside is doubled. Any `.csv` change runs the game's tests before it lands; the merge gate skips the run only for `.md` changes.

## Syncing with the Claude Sheet

"Sync the lines" means:
1. A session reads the sheet and diffs it against the CSV on main, row by row and matched by ID.
2. It shows the owner the changed rows: added, removed, and changed cells.
3. Sheet edits land as a one-file PR to the CSV after the line tests pass.
4. CSV changes that landed some other way (an agent's PR, a Muse or Neon pass the owner accepted) are written back to the sheet after they merge.

When the same row changed on both sides since the last sync, the session asks the owner which side wins. It never picks one quietly.

Line-writing taste and the tone rules live in the owner's grades and grade notes and in the `lore-writing` skill → Line and copy taste. They aren't repeated here.
