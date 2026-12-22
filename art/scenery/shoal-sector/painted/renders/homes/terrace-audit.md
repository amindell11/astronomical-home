# Terrace geometry audit

All 30 saved grey scenes were opened. The inventory counts the named quarry meshes in the sources before this pass. The round cut sockets and spoil share the basalt material with the bench floor. The separate metal rock-anchor bearing plates and bolts created by the older bench recipe were absent from these scenes.

| Piece | Drill sockets | Spoil stones | Chipped bench noses | Pre-existing overlapping rock triangle pairs¹ | Action |
|---|---:|---:|---:|---:|---|
| 01 Lantern Rock | 0 | 0 | 0 | 690 | Inspected only |
| 02 Meeting Hall | 0 | 0 | 0 | 0 | Inspected only |
| 03 Hab Rock A | 10 | 12 | 2 | 380 | Removed dressing |
| 04 Hab Rock B | 18 | 24 | 4 | 712 | Removed dressing and clipped overlapping skins |
| 05 Hab Rock C | 16 | 24 | 4 | 449 | Removed dressing |
| 06 Grow Terrace | 20 | 24 | 4 | 304 | Removed dressing |
| 07 Play Yard | 0 | 0 | 0 | 0 | Inspected only |
| 08 Headframe Rock | 10 | 12 | 2 | 62 | Inspected only |
| 09 Ore Sorter Barge | 0 | 0 | 0 | 0 | Inspected only |
| 10 Drill Rock A | 10 | 12 | 2 | 168 | Inspected only |
| 11 Drill Rock B | 10 | 12 | 2 | 212 | Inspected only |
| 12 Ore Drum String | 0 | 0 | 0 | 0 | Inspected only |
| 13 Scrap Hauler | 0 | 0 | 0 | 0 | Inspected only |
| 14 Houseboat | 0 | 0 | 0 | 0 | Inspected only |
| 15 Tug | 0 | 0 | 0 | 0 | Inspected only |
| 16 Ore Skiff | 0 | 0 | 0 | 0 | Inspected only |
| 18 Chain Ferry | 0 | 0 | 0 | 0 | Inspected only |
| 19 Peel-open Berth | 0 | 0 | 0 | 0 | Inspected only |
| 20 Rib-cage Hulk | 0 | 0 | 0 | 0 | Inspected only |
| 21 Hull Fragment A | 0 | 0 | 0 | 0 | Inspected only |
| 22 Hull Fragment B | 0 | 0 | 0 | 0 | Inspected only |
| 23 Hull Fragment C | 0 | 0 | 0 | 0 | Inspected only |
| 24 Hull Fragment D | 0 | 0 | 0 | 0 | Inspected only |
| 25 Tank Cluster | 0 | 0 | 0 | 0 | Inspected only |
| 26 Lantern String | 0 | 0 | 0 | 0 | Inspected only |
| 27 Buoy A | 0 | 0 | 0 | 0 | Inspected only |
| 28 Buoy B | 0 | 0 | 0 | 0 | Inspected only |
| 29 Crew Banner | 0 | 0 | 0 | 0 | Inspected only |
| 30 Netted Cargo | 0 | 0 | 0 | 0 | Inspected only |
| 31 Scrap Bales | 0 | 0 | 0 | 0 | Inspected only |

¹ Distinct basalt bodies with same-facing triangles sharing more than 0.00005 projected square units, normal dot product above 0.99994 and maximum plane separation below 0.0025 units. These pair counts locate coincident surfaces. Visibility depends on what covers them. Hab Rock B is the piece whose Unity capture showed hatching.

## Homes cleanup

Excavation sockets, loose spoil and mostly buried chipped lips were removed from the four bench-built homes. These were independent pieces from the quarry cut, carried forward when the habitat layouts retained every object with a basalt material.

| Piece | Previous triangles | Removed dressing triangles | Net reduction from trimming rock | Final triangles |
|---|---:|---:|---:|---:|
| Hab Rock A | 6,400 | 1,104 | 0 | 5,296 |
| Hab Rock B | 9,148 | 2,088 | 365 | 6,695 |
| Hab Rock C | 9,486 | 1,968 | 0 | 7,518 |
| Grow Terrace | 11,370 | 2,208 | 0 | 9,162 |

Hab Rock B’s excavation cutter had cut the same ledge into intersecting basalt bodies. This left 21.90 square units of duplicate skin. The cleanup kept the first surface and clipped only the overlap on the others. Across 147 original polygons, 444 covered triangles dropped out and 77 partly covered triangles became 156 surviving fragments. Positions and UVs at cut edges were interpolated from the original triangle. A repeat scan found zero qualifying overlaps anywhere on Hab Rock B.

The exact deleted object names, mesh-by-mesh counts and triangle remainders are in the [cleanup record](terrace-cleanup.json). Grey regeneration from a historical layout can carry its dressing forward again. Audit the resulting source before painting.
