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

## Shape and edge treatment

At 30 units tall, the purpose of a site or vessel should be visible through two to four large shapes. Keep the clipped bow, a change in deck height, an open bay or a diagonal access route. At 9 units tall, the eye should find the next level of construction at the joints. The inhabited Bastion hangar is the density reference: its diagonal arm has a vent and a panel step, its landing has an exposed truss, and broad neighbouring plates are quiet.

Give large plates a **flat 0.05–0.10-unit edge break**. The plan outline can still have a much larger clipped corner. On a small ship, use roughly 0.025–0.065 at a plate edge. Use a heavy rim on at most one or two parts of a piece, such as a capstan well or a transfer pallet. Other faces can end in a plain sheared edge, a flush lid, a partial overlap or a narrow step. Keep a drum face flat with a distinct shoulder between the web, wear band and bearing.

## Occupied structures

Give a home a 0.20 × 0.44-unit clear door, a threshold and a walk that reaches it. Step neighbouring roofs in length and elevation. A short pressure connection can join the ends of two houses, while a gallery and stair give access to the shared yard. Reserve a small part of that yard for stores and services. Use the rock to shelter the backs of the buildings; keep the occupied faces visible from the hollow.

Cut a common window reveal into a pitched shoulder facing the walk. A typical strip spans 1–3 units with roughly 0.2–0.3 units of exposed glazing across the slope. A head flashing, recessed glazing and a few mullions give the row depth in plain clay. The source glazing can carry a modest neutral emission. The comparison uses the same matte grey across glazing and armour.

## Working detail

Group middle-sized features, mostly **0.12–1.0 units**, at a few functional points: louvres beside a motor, a cover at a gearbox, a pair of pipes between a manifold and its consumer, a short truss between load-bearing joints. A thinner seam, flashing or strap is useful where its length describes a larger assembly. Leave lone portholes, handrails, bolts, scratches and small welds for paint.

Leave an open view of a working vessel’s load. Stow a lifting boom beside the loading rectangle, support the case on transverse bearers and secure the long stock separately. For a hauling chain, alternate the plane of adjacent forged links so their eyes interlock in three dimensions. A closed drum, wear bands and a bearing cover should share one axis.

The current review covers **01 Lantern Rock, 13 Scrap Hauler and 18 Chain Ferry**. Rebuild those three and their comparison sheets from the slot root with `blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/world_standard.py`. The history sheet renders the committed sources from `e64cf9e60` and `636117e08` at a fixed scale within each row. The earlier Ferry cell is intentionally empty. The other 27 pieces remain at their committed versions.
