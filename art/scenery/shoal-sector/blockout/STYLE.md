# Shoal crew scale

The Vanguard is 2.00026 units long in the source. At its 2-unit game length, the clear canopy (`MVP Canopy`) measures 0.158 wide, 0.463 long and 0.158 high. The larger cockpit mesh includes the bodywork. For this study, allow 0.72 m across the single-seat enclosure for a seated pilot, clearance and framing. This gives **0.22 game units per metre**. The human dimensions below are authoring assumptions.

| Part | Working dimension in game units |
|---|---|
| Person | 0.385 standing height, 0.105 across shoulders |
| Pressure door | 0.20 clear width × 0.44 clear height |
| Service hatch | 0.17 clear opening with a raised coaming |
| Porthole | 0.045 clear diameter |
| Handrail | 0.23 above deck, 0.009 tube diameter |
| Walkway | 0.30 clear width, plus edge structure |
| Ladder | 0.10 clear width, 0.065 between rungs |
| Freight container | 1.34 long × 0.54 wide × 0.57 high |

Size the pressure envelope for people first. Group valves with their pump, tie the cooling loop into the radiator root and carry crane reactions into the longitudinal girders. Leave the middle of easy-access covers clear. A replacement plate can differ in value or edge shape. A bridge has a few narrow sight ports in an armoured face. The crew scale stays fixed across ships and terraces.

The Lantern Rock berth count assumes six people per long hab, two per crew container and four per converted fuselage. Utility units have no berths. The walkways are exterior suited access routes.

## Worked basalt

Choose the access route and floor elevation before cutting the rock. Cut benches back into the slope in irregular lifts. Open the approach to a door or dock through the cliff face. Leave a roof over short galleries where the original rock is thick enough. Seat the skid on the bench with short cross-bearers and rock bolts. At a stacked hab, carry the upper skid down around the lower pressure hull to the sill.

Keep drill sockets in short lines where a crew split the bench. Put loose spoil at the toe of those cuts and face anchors on the broken shoulders. Follow the inner wall with occasional parted ledges. Reduce the fractures and omit the hardware as the rock moves away from a working face. From overhead the untouched perimeter should still read as one mass.

## Repairs and wear

Start at a load or service point. A replacement push arm exposes its web, a cracked runway gets a doubler across the joint, and a substituted engine needs a flange to fit its old mounting. Use broad pieces of donor plate with a clipped corner or scarf edge. Let one plate overlap its neighbour. Use thickness and grey value to show the order of repair. Keep the bearing faces, crane runway and pressure seals clear.

An open cover reveals a tray with ribs and a line that enters and leaves at specific fittings. Carry external stores on bearers with straps that return to the rack. Reuse these details between modules, varying the barrel length, end closure or service pack as the module's history calls for it. Keep sight ports, doors and people at the same scale. Leave untouched skin between repairs. Scratches, weld marks and small fasteners belong in the later bake.

Run `blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/style_test.py` from the slot root to rebuild the test and its images. This uses Blender 5.1, system Python with Pillow and the committed round-three sources for the original basalt and comparison views.
