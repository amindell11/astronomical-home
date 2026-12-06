# Sectors

Sectors are star systems on the map with multiple [[Encounters]] inside them. Each sector has unique lore, atmosphere, difficulty, and a set of possible encounters.

Difficulty is suggested (not enforced): you can attempt anything, and you can leave if it is too hard and come back later.

## Sector win condition (baseline design)
A sector is considered “won” when the player:
1) **Acquires the Sector Objective (Key)** (intel/artifact required for progress), then
2) **Extracts** by leaving the sector through a **jump gate**.

This is designed to make **flee/extract meaningful** (not “kill everything”).

## Sector Objective (Key)
- The player’s goal in each sector is to locate a person of interest, retrieve an artifact, or acquire some piece of information.
- Sometimes the player may know exactly where to find the objective; other times they must explore and gather leads.

## Extraction rules
- Sectors have **jump gates** that allow leaving the sector.
- Extraction can be gated behind an **Extraction Challenge** (often triggered after completing the Sector Objective).
- When eligible and inside the jump gate, press **F** to commit. The ship turns and charges while its momentum decays, then leaves enemies and projectiles behind.
- Between sectors, the extracted recap holds in hyperspace. The destination blends in before Continue, which starts arrival with momentum.
- Launching from the hangar into the first sector does not use hyperspace.

## Semi-open world
- Sectors are fully open and explorable continuous spaces.
- The map is filled with [[Points of Interest]].
- A map shows where certain encounters can be found (store, escort mission, etc.), but some encounters happen organically as you pass through an area.
## The run for Dec 18
- You are crossing hostile space. Each sector's elite guards its jump gate, and you stop along the way to get your ship ready for that fight (owner, 2026-12-01).
- The run flies its sectors in a fixed order: Shoal, then Bastion, then Veil (owner, 2026-12-03, replacing an any-order wish from 2026-12-01). Details in `doc/Glossary.md`.
- Each faction's sector lore is under its section in [[Factions]].

## Open questions
- Early exit (before completing the sector objective): what carries forward (loot retention, story state, failure state)?
