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
- **Jump gates (owner, 2026-12-13).** Jump gates are pre-split human rail accelerators that grab a ship, charge along the rails, and throw it into hyperspace. Every sector inherits the same universal core: twin parallel rails, an open boxy mouth frame with no doors, and modular relay sockets along the rails in worn bare metal and dark rail ceramic, scarred at the mouth and never repainted. Each faction builds its own wrapper around that core. Only a jump gate moves a ship between sectors.
- **One-way arrival pair (owner, 2026-12-13).** Exit and receiving jump gates form a one-way pair, and a receiving jump gate cannot refuse a thrown ship. Exit jump gates run larger than receiving jump gates (unchecked starting targets for the builder to measure: exit mouth about 10 to 12 ship lengths across, receiving about 6 to 7).
- **States and motion (owner, 2026-12-13).** Four states read from the flight camera: dead or stripped, charging, locked, and open and pulling. Charge pulses race from tail to mouth while dust pulls toward the lane. Launch throws the ship along the rail axis and vents light sideways as the rails go dark mouth to tail. Arrival flashes once, releases the ship at speed, cools dark, and never reopens.

## Semi-open world
- Sectors are fully open and explorable continuous spaces.
- The map is filled with [[Points of Interest]].
- A map shows where certain encounters can be found (store, escort mission, etc.), but some encounters happen organically as you pass through an area.
## The run for Dec 18
- You are crossing hostile space. Each sector's elite guards its jump gate, and you stop along the way to get your ship ready for that fight (owner, 2026-12-01).
- The run flies its sectors in a fixed order: Shoal, then Bastion, then Veil (owner, 2026-12-03, replacing an any-order wish from 2026-12-01). Details in `doc/Glossary.md`.
- Sector 1 launches from the hangar side into bare space at cruise speed with no arrival jump gate; the first jump gate seen is the stripped Shoal exit jump gate. Bastion and Veil open with a drop at speed through a smaller, heat-scarred receiving jump gate. Bastion watchtowers announce arrival, and Veil tracks arrival in silence with a distant listening vane (owner, 2026-12-13).
- Each faction's sector lore is under its section in [[Factions]].

## Open questions
- Early exit (before completing the sector objective): what carries forward (loot retention, story state, failure state)?
