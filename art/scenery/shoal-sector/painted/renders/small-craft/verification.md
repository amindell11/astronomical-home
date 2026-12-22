# Small Craft verification

Eight sources and eight reimported FBXs share five 2048 × 2048 maps. All manufactured surfaces and the three ore fragments use a chart scale of 56 px/unit. Each source retained the grey object transforms, vertex coordinates and triangulation, and resolved all five image paths relative to the saved file.

| Piece | Original triangles | Manifest / FBX triangles | Measured density, 5th percentile / median | Max round-trip vertex error (u) |
|---|---:|---:|---:|---:|
| Scrap Hauler | 3,936 | 3,990 / 3,990 | 47.94 / 56.00 | 1.19e-07 |
| Tug | 3,360 | 3,373 / 3,373 | 47.09 / 56.00 | 8.94e-08 |
| Ore Skiff | 1,092 | 1,098 / 1,098 | 47.09 / 56.00 | 4.21e-08 |
| Lantern String | 1,636 | 1,636 / 1,636 | 47.09 / 54.62 | 8.43e-08 |
| Buoy A | 704 | 714 / 714 | 47.09 / 56.00 | 8.43e-08 |
| Buoy B | 792 | 792 / 792 | 47.59 / 54.73 | 8.43e-08 |
| Crew Banner | 900 | 908 / 908 | 47.94 / 56.00 | 1.49e-07 |
| Netted Cargo | 4,944 | 4,970 / 4,970 | 42.20 / 56.00 | 8.43e-08 |

Measured density is area weighted. Reimport checks covered world dimensions, player-facing axes, UV triangle coordinates, one PaintUV set and a single Shoal Small Craft Paint material slot.

## Surface cleanup

The scan used a normal dot product above 0.99994, maximum plane gap of 0.0025 units and projected overlap above 0.00005 square units. Each correction kept the outer skin and clipped only the overlapping part of the other face. Small increases in triangle count come from triangulating the irregular remainders. A repeat scan of the saved sources found zero qualifying pairs. No quarry dressing was present.

| Piece | Pairs before / after | Affected contacts |
|---|---:|---|
| Scrap Hauler | 44 / 0 | Pocket truss diagonals and flange/web contacts on recovered beams |
| Tug | 14 / 0 | Aft drive cowling against hull and fairlead blocks against their foundation |
| Ore Skiff | 2 / 0 | Cab and skip latch |
| Lantern String | 0 / 0 | — |
| Buoy A | 8 / 0 | Beacon cage ears against the lens guard |
| Buoy B | 0 / 0 | — |
| Crew Banner | 8 / 0 | Sign backing-channel flange and web |
| Netted Cargo | 80 / 0 | Container/casting sides and bottoms, sling crossings and lower webbing |

## Player-side and game-height checks

N4 and C were read from the player side of the reimported FBXs. Both had positive UV handedness, and a 13 × 9 grid over the full glyph and margin cleared intervening hardware. [Marking proof](stencils.png)

From left to right, the visible lens surfaces on Lantern String have 90th-percentile red emission-mask levels of 0.0, 224.0, 181.0, 55.0, 235.0 on a 0–255 scale. The dead fitting also has zero emission on its reflector. Buoy A has a single lit Fresnel lens. Buoy B’s recorder and aerial remain unlit.

The cargo diamond pattern uses the existing strands. The 30-unit native render pair shifts the camera by half a pixel on each axis. After registering the two images, the central 102 × 22 pixels of cargo had mean absolute luma differences of 2.89/255 in Coral Sunset and 2.79/255 in Copper Turquoise. [Lamp and cargo proof](game-detail.png)

## Frozen files

The 15 earlier painted sources, 15 FBXs and 15 textures matched their pre-work SHA-256 digests. The three existing materials also matched.

| File | Matching SHA-256 before and after |
|---|---|
| Chain Ferry.blend | `545a591df2eac7c3612f5c440f630d9a960d89e96ffbf60b6a2b2596baca2e04` |
| Drill Rock A.blend | `29da55d18dc34f091254614e409c3b8119cce220d523bc5adbd53675ac8070fe` |
| Drill Rock B.blend | `8018aeccf5bf11ed67e3d6827c6c182e6c8e42a923ab79f7561022060ee5b3f5` |
| Grow Terrace.blend | `94ed8e1d1deeaed12acefa1ffde5a1813a24fd043399b8233ac9e00ed3af2867` |
| Hab Rock A.blend | `0e20f5643f9ef6b3ab510eb73cc4380c7fa63f81a69122f1ffeba1235f04143f` |
| Hab Rock B.blend | `084b1282f12bd8ae85c5ef0cd3d89145c90ea6c1cf3aa9caac038f390623aaa9` |
| Hab Rock C.blend | `35a2726137d0f9ac5e4781d76d0c6a58d47cac455636a8ccad6d2b08f23f3ccd` |
| Headframe Rock.blend | `50bfca8f3be4f44e0837d1f223ae5e50d9675f804989745e4cc71f714a5f7592` |
| Houseboat.blend | `699cde9127e0b554d2440bb6de22444fd2635d87abef8d9a9951b48180fcfdbd` |
| Lantern Rock.blend | `f23231afe96538ba25a46651e45579029f63b167e2e337d339b7e0bd7bc67eae` |
| Meeting Hall.blend | `7288bcda98b3abc0d954e106999f5824a78a9047c80aa7ecbba292b7d02b3fc1` |
| Ore Drum String.blend | `5801687470dc0961b769776a28139b25b723743c0086e91277a63bb127be6e2b` |
| Ore Sorter Barge.blend | `38918beeabe2251631f62f757daf3cdf9ce1075165ec191090501790188e448b` |
| Play Yard.blend | `b14d66e8172e919a1da4feabfe50206c9162c27abdb7422eac007f40e3bfeafe` |
| Scrap Bales.blend | `44f628f7b1a55f4e20a12978c6ff2eb7148393db2c0b69cd5c5cea315d38735f` |
| Chain Ferry.fbx | `b2b034be5ff2dc3844f18e810940b62ec10ce554a18b3cb9586bad7c4cdc9c59` |
| Drill Rock A.fbx | `e84820b0b21c9c56090e7e61f7f23e1ea92df7b19a297b677fb723b829784e46` |
| Drill Rock B.fbx | `c3ace7ed1faa654728efd32ed7c6b5520460a159f24080c30852a0e00d3f0caa` |
| Grow Terrace.fbx | `2a21dac45ef6e053f3960efa2fc37618c21cbb392c579284db1c78743b4c8e1b` |
| Hab Rock A.fbx | `d257730be3c9dca215225cd81437caa91463017254e34c1f242793a8354a22d1` |
| Hab Rock B.fbx | `f4f363fd0150f1f030d46d2ede7b01a94fb601fcaacba431ee064399144dceab` |
| Hab Rock C.fbx | `62c0cd8d2a85f604ddc87fb1a6beab1c1bfca17f2c924ef819feef293fe5c14a` |
| Headframe Rock.fbx | `51a37ef70398ec20fe58a462cf60c89d8e9306701dd56994d65902d264de4360` |
| Houseboat.fbx | `6aaaed24e530a0daf9cc6d98ceae23ea5323a1a86796a683f0bcee870bbc1cad` |
| Lantern Rock.fbx | `12e24f689ce03b3a26a50f15fd257473578ba5c6a1a0fd123b9009777e69cdff` |
| Meeting Hall.fbx | `fd232bf22061007fd562b9c40ebbd4560527fc4a41a9f218d8adde5f6db7b133` |
| Ore Drum String.fbx | `fac68f38ae9d6e836e5a68de6d5d6a9110370c2f6803c4a3709cc7af8d19f40a` |
| Ore Sorter Barge.fbx | `10a9fbde0f38fa6302b87a0c8fb03c72d30a51c5434f4bda983225a1a92c832e` |
| Play Yard.fbx | `2ab5be16befee0e41e6f2e369f61533e0a708d9276b2a5b5beaa17cd9b8f8edd` |
| Scrap Bales.fbx | `7739d8af142bf9ae2530b8906ea99968f571bfeeec803e0ca3b96f40c855620e` |
| Shoal Homes Paint.mat | `6a3ee6e483eba0c517916347773a13860186a5575ed1cd1367ace3bff5693892` |
| Shoal Homestead Paint.mat | `8eb831e2255e5799b25d633c31ade1ee151dbfb8817f79bf64474578416b46de` |
| Shoal Mining Paint.mat | `49386f250b36d3cfb27d0018210d408833ea7812b002c474559864cbb181d8bd` |
| Shoal_Homes_Base.png | `f143306ef969634bbcb2dce11a8aed037f8b39ca4fad796b8e2baed61e158c50` |
| Shoal_Homes_Emission.png | `92cb735405364e6537bac11b3fd4bd5049f2cd9266a72716e1f536c998b55916` |
| Shoal_Homes_Ink.png | `adcc8acd8e6b5b50cb2900e32d47e725fa25e80487499b1dbe7ba2badb1d33e5` |
| Shoal_Homes_Light.png | `bc978bcedc3527e44e6daa4c095149fda3796fb26077c88f2a0c0708a5623db1` |
| Shoal_Homes_Shadow.png | `9717ba1cad02419b95e26daf98ab36abe3f5041a230eb62f013221e9ccf75a3a` |
| Shoal_Homestead_Base.png | `ef999d8dfd71e7dfeb65fd1b76eae8d22e867d1ffbf9040d336a80a6bb44ccc5` |
| Shoal_Homestead_Emission.png | `c5b9aa29c1258a3b8659f3a1876911856517472882bbf8d0888aee49fa41a0ba` |
| Shoal_Homestead_Ink.png | `fafd988257cd535c0a736c0c31f9c5db58fd9698ef3c770e14270f547ab7a431` |
| Shoal_Homestead_Light.png | `641d663ada439dfbd460ad75595a67546a8c86f4df6131c47fc18321ea78ffa0` |
| Shoal_Homestead_Shadow.png | `fee7a38563f56d47c955f8c138268752f4a38384f9cb58a1c99e42a065e5a92a` |
| Shoal_Mining_Base.png | `86555e6d4be828071414886868ff50e5641381d74f2a162996cd4c7390527a2c` |
| Shoal_Mining_Emission.png | `c9953db74d1aa97ce5bcfe2b4a6723d9151aad76ee6ab527e15c1ce3a3b23985` |
| Shoal_Mining_Ink.png | `eb527649ed37395239ee2c4e38f7f39eab1a52f3d53dbe2fbb786f8b9af0633c` |
| Shoal_Mining_Light.png | `6e37fb4613f38f88896d34b15673146c4616c44feb41a73719bc0fbe4f3460f0` |
| Shoal_Mining_Shadow.png | `34e88ca10e67b5340849be363aa3a279219a19d4f8f166dda8fcd2137d10a702` |
