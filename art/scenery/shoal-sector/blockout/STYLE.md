# Shoal scenery scale and shape

Use the capital warship as the Shoal reference. Judge geometry in one matte grey before assigning paint. Compare against the inhabited Bastion hangar from its player-facing side (+Y in its FBX); the warship and Shoal sources face +Z. The 30-unit vertical frame is the game test. At 1080 pixels high it shows 36 pixels per unit. Use the 9-unit frame to inspect the transitions between parts.

## Crew dimensions

The Vanguard is 2.00026 units long in the source. At its 2-unit game length the canopy is 0.158 wide, 0.463 long and 0.158 high. Allowing 0.72 m across a single-seat enclosure gives **0.22 game units per metre**. Keep clearances at this scale even when paint carries the small details.

| Part | Working dimension in game units |
|---|---|
| Person | 0.385 standing height, 0.105 across shoulders |
| Pressure door | 0.20 clear width × 0.44 clear height |
| Service hatch | 0.17 clear opening |
| Individual sight port | 0.045 clear diameter, conveyed in paint |
| Handrail | 0.23 high, 0.009 tube diameter, conveyed in paint |
| Walkway | 0.30 clear width plus its edge structure |
| Ladder | 0.10 clear width, 0.065 rung spacing, conveyed in paint |
| Freight container | 1.34 long × 0.54 wide × 0.57 high |

## Shape hierarchy

Give each ship or building group two to four main shapes. A pressure hall can share one large armoured roof, with lower pressure galleries and a diagonal enclosed access trunk. Give a working bay one repeated medium-sized part, such as the same cradle under successive bottles. Concentrate smaller equipment at a few places where systems meet. Leave broad plate between those groups for paint.

Model features about **0.12 units or larger**. Smaller elements belong in the bake unless they read together as one larger strip or truss. Omit individual handrails, ladder rungs, rivets and isolated portholes from the game mesh. Group sight ports behind an armoured recessed strip approximately 1–3 units long with a 0.2–0.3-unit clear band. Allow the frame and brow to occupy additional width.

On large structures, use shoulder chamfers around 0.1–0.25 units wide. Scale them down where a smaller ship needs the same edge treatment. Cut the corners, taper a load-bearing end, or turn a structure to meet a real docking or access route. Give a principal plate a raised lip or a genuinely recessed face. Use height differences that cast a shadow from overhead.

## Working purpose and wear

Banded tanks sit on cradles. An open rib bay exposes the remaining load path. A box girder terminates at a pivot, bulkhead or mounting shoe. A replacement section follows the old mounting pitch, with a flange or a broad overlapping plate at the splice. Reserve deep wells, exposed machinery and grouped vents for service points. Put fine wear, weld marks, numbering and fasteners into paint. Use the warship’s construction language and leave faction emblems and organic forms with their own factions.

Keep Lantern Rock’s basalt outline and central hollow. Embed the large district envelopes in cut seats. Give the west wall, freight quay and small remote stations different silhouettes, with bare rock separating them. At game height the site should read through its roof masses, access trunks and working bays.

The current review covers **01 Lantern Rock, 13 Scrap Hauler and 18 Chain Ferry**. Rebuild those sources and the matched reference sheet from the slot root with `blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/world_standard.py`. Round-five group work on the rest of the kit is paused.
