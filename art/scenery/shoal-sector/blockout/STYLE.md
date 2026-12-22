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

Run `blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/style_test.py` from the slot root to rebuild the test and its images. This uses Blender 5.1, system Python with Pillow and the committed round-two sources for the original basalt and comparison views.
