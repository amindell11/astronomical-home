# Shoal capital wrecks and wreck field refit

[Flight-scale render](capital-flight.png) · [Blender flight scene](capital-flight.blend) · [Capital wreck detail views](Capital%20wrecks.jpg) · [Updated lineup](../shoal-lineup/Shoal%20parts.jpg)

The split thrust saddle spans 23.94 units from the detached core to its flared exhaust. The sheared keel fin spans 25.37 units including its cast mounting shoe. The Vanguard measures 2.00 units long. Both pieces have a straight transverse crossing between their detached and main bodies. With each collection at identity, follow local Y at z=0. The saddle route is at x=-9.76 and the fin route is at x=-8.90.

[Mirror before and after](Mirror%20comparison.jpg). The 18.72-unit aperture and its detached petal share a single paraboloid. [Editable mirror](../shoal-capital-wrecks/props/blend/mirror.blend).

[Six field pieces before and after](Wreck%20field%20comparison.jpg) · [Editable wreck field](field.blend). Each pair uses the same lighting, scale and view. Each refitted collection can be appended independently.

Rebuild the capital models with the existing props/scripts/build.py entry point and tags stern and fin. Run field.py, compare.py and capital-flight.py in Blender 5.1, then run sheets.py with Pillow for the labeled comparison sheets.

## ImageGen references

[Split thrust saddle](stern-concept.png) · [Sheared keel fin](fin-concept.png)

### stern

Generate a fresh wide landscape Shoal capital ship wreck concept painting for a stylized 3D space game. Match the attached illustration's faded sea-green and dark bone armor, rust-red fracture ribs, blue-black metal, amber accents. Single isolated wreck assembly in dark navy space, 3/4 view showing the top. No captions. Wide, ship-like asymmetrical silhouette, two or three large fragments thrown slightly apart, one navigable gap wide enough for the white Vanguard fighter; tiny white fighter outside for scale about one twelfth the length. No floor, no symmetrical procession of rings, no crowded flotsam. Forms legible at gameplay zoom. A split thrust saddle ripped out of a capital ship: a cranked transverse box-truss yoke torn at one knee, with a massive flattened rectangular flared exhaust in a thick angular teal cheek and a smaller displaced dark exhaust core drifting opposite. Horizontal louvers inside the big flared mouth, broken thrust struts and snapped braided fuel feed at the break, broad asymmetrical fork and an open lane between broken halves. Heavy blunt silhouette.

### fin

Generate a fresh wide landscape Shoal capital ship wreck concept painting for a stylized 3D space game. Match the attached illustration's faded sea-green and dark bone armor, rust-red fracture ribs, blue-black metal, amber accents. Single isolated wreck assembly in dark navy space, 3/4 view showing the top. No captions. Wide, ship-like asymmetrical silhouette, two or three large fragments thrown slightly apart, one navigable gap wide enough for the white Vanguard fighter; tiny white fighter outside for scale about one twelfth the length. No floor, no symmetrical procession of rings, no crowded flotsam. Forms legible at gameplay zoom. A sheared ventral keel fin torn off a capital ship. One tall swept triangular armored fin with its skin peeled diagonally to expose three thick hollow triangular bracing bays, a blunt socket/root block with sheared mounting pins floating sideways, one separate smaller delaminated plate. A long forked stringer at the trailing corner. A single massive swept blade silhouette with weight and depth, obliquely rolled in space so the triangular windows and detached socket read from overhead. No feathers or solar panels.
