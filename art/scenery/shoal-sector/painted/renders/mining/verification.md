# Mining verification

The five pieces share a 4096 × 4096 atlas with 3,468 charts. Inclined braces and cables use a long-axis projection on side faces. All five painted Blender sources match the grey geometry and resolve the five PNGs through relative paths.

| Piece | Grey before | Manifest / FBX now | Metal density, P05 / median | Rock density, P05 / median | Max vertex displacement (u) |
|---|---:|---:|---:|---:|---:|
| Headframe Rock | 25,198 | 24,091 / 24,091 | 47.40 / 54.61 | 11.56 / 12.95 | 1.35e-06 |
| Ore Sorter Barge | 3,620 | 3,620 / 3,620 | 51.14 / 56.00 | — | 2.38e-07 |
| Drill Rock A | 8,704 | 7,581 / 7,581 | 47.41 / 56.00 | 11.53 / 13.22 | 3.58e-07 |
| Drill Rock B | 8,436 | 7,270 / 7,270 | 47.77 / 56.00 | 11.67 / 13.36 | 3.37e-07 |
| Ore Drum String | 5,152 | 5,152 / 5,152 | 47.09 / 56.00 | — | 1.69e-07 |

Chart scale is 56 pixels per unit on manufactured surfaces and 14 on basalt. The table gives measured, surface-area-weighted density after projection. Reimport checked centred size, player-facing axes, triangle count, UV triangle coordinates, one PaintUV set and a single Shoal Mining Paint slot. Only the headframe control-room glazing samples nonzero emission.

## Excavation cleanup

Each of the three mine rocks lost **10 drill sockets, 12 loose spoil stones and two buried bench lips** (1,104 triangles per rock). Rock clipping cuts away only the covered part of matching quarry surfaces on overlapping bodies. Vertex positions on the remaining polygons were interpolated from the original faces. The overall dimensions matched the manifest.

| Rock | Duplicate pairs before → after | Duplicate surface removed (u²) | Additional net triangles removed |
|---|---:|---:|---:|
| Headframe Rock | 62 → 0 | 2.421 | 3 |
| Drill Rock A | 168 → 0 | 5.366 | 19 |
| Drill Rock B | 212 → 0 | 5.364 | 62 |

The scan counted same-facing triangle pairs on separate basalt bodies with normal dot product above 0.99994, maximum plane separation below 0.0025 units and projected overlap above 0.00005 square units. The other two mining grey sources matched their starting hashes.

## Markings and Hall correction

H8, S2, 17 and 42 were rendered from the player side of reimported FBXs. Each passed a 13 × 9 visibility grid over its glyph rectangle and margin, with positive handedness. [Marking crops](stencils.png)

The existing Meeting Hall FBX and painted source retain their original hashes. Its sign now reads left to right on the centre of the forward plate. The on-axis sampled glyph footprint matched a level HALL template at 94.9% intersection-over-union. All 117 sightlines over the sign and margin cleared the deck fittings.

The Homes comparison found 375,864 changed Base pixels confined to the eight shoulder pieces and forward hold plate. The other four Homes maps matched pixel-for-pixel.

## Frozen set

Each SHA-256 value below matched the pre-work snapshot.

| File | Matching SHA-256 |
|---|---|
| Lantern Rock.blend | `f23231afe96538ba25a46651e45579029f63b167e2e337d339b7e0bd7bc67eae` |
| Houseboat.blend | `699cde9127e0b554d2440bb6de22444fd2635d87abef8d9a9951b48180fcfdbd` |
| Chain Ferry.blend | `545a591df2eac7c3612f5c440f630d9a960d89e96ffbf60b6a2b2596baca2e04` |
| Scrap Bales.blend | `44f628f7b1a55f4e20a12978c6ff2eb7148393db2c0b69cd5c5cea315d38735f` |
| Meeting Hall.blend | `7288bcda98b3abc0d954e106999f5824a78a9047c80aa7ecbba292b7d02b3fc1` |
| Hab Rock A.blend | `0e20f5643f9ef6b3ab510eb73cc4380c7fa63f81a69122f1ffeba1235f04143f` |
| Hab Rock B.blend | `084b1282f12bd8ae85c5ef0cd3d89145c90ea6c1cf3aa9caac038f390623aaa9` |
| Hab Rock C.blend | `35a2726137d0f9ac5e4781d76d0c6a58d47cac455636a8ccad6d2b08f23f3ccd` |
| Grow Terrace.blend | `94ed8e1d1deeaed12acefa1ffde5a1813a24fd043399b8233ac9e00ed3af2867` |
| Play Yard.blend | `b14d66e8172e919a1da4feabfe50206c9162c27abdb7422eac007f40e3bfeafe` |
| Lantern Rock.fbx | `12e24f689ce03b3a26a50f15fd257473578ba5c6a1a0fd123b9009777e69cdff` |
| Houseboat.fbx | `6aaaed24e530a0daf9cc6d98ceae23ea5323a1a86796a683f0bcee870bbc1cad` |
| Chain Ferry.fbx | `b2b034be5ff2dc3844f18e810940b62ec10ce554a18b3cb9586bad7c4cdc9c59` |
| Scrap Bales.fbx | `7739d8af142bf9ae2530b8906ea99968f571bfeeec803e0ca3b96f40c855620e` |
| Meeting Hall.fbx | `fd232bf22061007fd562b9c40ebbd4560527fc4a41a9f218d8adde5f6db7b133` |
| Hab Rock A.fbx | `d257730be3c9dca215225cd81437caa91463017254e34c1f242793a8354a22d1` |
| Hab Rock B.fbx | `f4f363fd0150f1f030d46d2ede7b01a94fb601fcaacba431ee064399144dceab` |
| Hab Rock C.fbx | `62c0cd8d2a85f604ddc87fb1a6beab1c1bfca17f2c924ef819feef293fe5c14a` |
| Grow Terrace.fbx | `2a21dac45ef6e053f3960efa2fc37618c21cbb392c579284db1c78743b4c8e1b` |
| Play Yard.fbx | `2ab5be16befee0e41e6f2e369f61533e0a708d9276b2a5b5beaa17cd9b8f8edd` |
| Shoal_Homestead_Base.png | `ef999d8dfd71e7dfeb65fd1b76eae8d22e867d1ffbf9040d336a80a6bb44ccc5` |
| Shoal_Homestead_Emission.png | `c5b9aa29c1258a3b8659f3a1876911856517472882bbf8d0888aee49fa41a0ba` |
| Shoal_Homestead_Ink.png | `fafd988257cd535c0a736c0c31f9c5db58fd9698ef3c770e14270f547ab7a431` |
| Shoal_Homestead_Light.png | `641d663ada439dfbd460ad75595a67546a8c86f4df6131c47fc18321ea78ffa0` |
| Shoal_Homestead_Shadow.png | `fee7a38563f56d47c955f8c138268752f4a38384f9cb58a1c99e42a065e5a92a` |
| Shoal Homestead Paint.mat | `8eb831e2255e5799b25d633c31ade1ee151dbfb8817f79bf64474578416b46de` |
