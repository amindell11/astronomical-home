---
name: lore-writing
description: Ground, interview and record lore for Andromeda — factions, story, characters, sector stories, companion/enemy lines and flavour copy. Use when writing or interviewing on lore, drafting lines or copy, or briefing Muse Wonder on any of these.
metadata:
  project: astronomical-home
---

# Lore writing

Lore is canon the owner rules on. A lore session does three things in order: reads the canon, interviews the owner, and records every confirmed answer where the next session will read it. The failure this skill exists for (audit of 13 Wonder sessions, 2026-12-05): sessions skipped the canon and reinvented or contradicted it, and confirmed answers stayed in chat where no later session found them.

## 1. Read the canon

Read these before your first idea or question. Read them from `origin/main` (`git show origin/main:<path>`), because a slot or the primary tree can be days behind, and open each file by its path (a `doc\design\*.md` glob does not recurse).

- `doc/design/Design/World/Factions.md`: each faction, the lore of its sector, the companion, the open questions, and **Proposed, not ruled**.
- `doc/design/Design/Story/Story.md` and `Themes and Motivation.md`.
- `doc/design/OVERVIEW.md` and `doc/design/Design/World/Sectors.md`.
- `doc/Glossary.md`: grep the faction or character name. AI tempers and the run-order ruling live there.
- The tracker: `gh issue list --state all --search "<faction or topic>"`, then the body and the owner's comments of each hit. Sector issues are #1830 (Shoal), #1831 (Veil), #1832 (Bastion); the companion arc is #1321.
- What the player already sees: the faction's and speaker's rows in `src/Asteroids3D/Assets/Settings/Game/Companion/LineSheet.csv`, including the Grade and Grade notes columns.
- Anything the brief hands you: a just-finished interview, an image, a PR body. Canon on main lags the owner's newest answers.

**Done when** your first message to the owner opens with a short "Canon I'm building on" list, each item cited as `file:line` or `#issue`, and names any conflict between your idea and canon. Canon wins unless the owner re-rules it.

## 2. Interview the owner

- **Ground before inventing.** Start from what is in the game and in canon, and offer options to pick from. Finished stories read "too neat with a bow"; the owner asked for "closer to what we already have in game".
- **Batched rounds.** Send 3 to 5 numbered questions per round, each a concrete situation with your recommended answer worded so "yes" takes it. A question whose prerequisite is unanswered waits for the next round. One-question rounds ran to 20 rounds before the owner asked for stages.
- **Stay on the brief's subject.** Park a tangent (often the companion) in a list for later.
- **For copy, ask the space first.** Ask how many characters the UI gives before drafting.
- **Track each answer's status** as you go: the owner's own words, the owner's "yes" to your pitch, or open. Call something confirmed only when the owner answered it.
- **Numbers and layout claims get measured.** Sizes, counts and distances you propose go to whoever builds, marked unchecked.

## 3. Record

Before your final reply, write every confirmed answer into the vault. The owner ruled on 2026-12-05 that agents may write lore prose in `doc/design/` when it is strictly unslopped (the `unslop` skill's rules apply).

| What | Where |
| --- | --- |
| Faction, sector or clan lore | `Factions.md`, under that faction |
| The companion | `Factions.md` → The companion |
| The clone, the creator, memory | `Story.md` → Rulings since |
| Run structure | `Sectors.md` |
| The game's purpose and feel | `OVERVIEW.md` |
| Pitches the owner never heard, or that you decided under creative authority | `Factions.md` or `Story.md` → Proposed, not ruled |
| A system or mechanic to build | a tracker issue, per `doc/agents/design-docs.md` |
| Dialogue lines | `LineSheet.csv` as `Draft`, per `doc/agents/line-sheet.md` |

- Date each entry: `(owner, YYYY-MM-DD)`. Quote the owner where their wording matters.
- Edit the existing line a new answer changes. Owner-written text stays unless the owner re-ruled it.
- Work from a pool slot, never the primary tree. A session that cannot write files ends its final reply with a **Write-up** block: each entry with its status, target file and section, ready for the parent to land.

**Done when** every confirmed answer from the session is in a vault diff or the Write-up block, and every unheard pitch is under Proposed, not ruled.

## Line and copy taste

From the owner's grades (2026-11-21) and the lines pass (2026-11-23 to 28):

- A line turns on one plain, concrete detail (scratched paint, a ship nearly paid off). Wordplay, neat parallels, triplets, aphorisms and stacked three-word sentences grade C or D: "sounds like slop".
- It parses on first read and fits its moment. A reply needs its setup line.
- The companion's voice is loose, goofy and warm, with a smirk but not too much.
- Show, don't tell. Pilots are heard, not seen: they are voices on comms. Emotion comes through dark gallows humor.
- Death lines are short stings, because the player is mashing buttons to get back in. Reflection belongs in the hangar.
- Menu copy is about 100 characters and says what the thing does. Lore goes in companion lines; the menu keeps a short faction mention.
- Lore checks: the Veil keep pilots; the Bastion use a slur for robots, never "robot".
- Graded examples: the Grade and Grade notes columns of `LineSheet.csv`.

## Briefing Wonder

For the session that spawns Muse Wonder (`model-routing`):

- Name this skill and the canon files for the subject in the brief. A brief that named no files produced Veil lore that banned the jump gate `Sectors.md` requires.
- Paste the owner's newest answers from your own thread that main doesn't have yet.
- Tell Wonder where its Write-up goes, and land it (step 3) before your own session ends.
