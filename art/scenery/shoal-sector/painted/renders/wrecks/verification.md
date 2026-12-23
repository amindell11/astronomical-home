# Wrecks and small craft verification

A 4096 × 4096 atlas packs 3,143 charts at 56 px/unit. All seven painted scenes reopened with their five linked images and matched their grey sources’ transforms, vertices and triangle topology. All FBXs reimported at manifest dimensions in the established player-facing basis, with one PaintUV set and one Shoal Wrecks Paint slot. UV triangle coordinates matched the exports.

| Wreck | Previous triangles | Manifest / FBX now | Density P05 / median (px/unit) | Max vertex error (u) |
|---|---:|---:|---:|---:|
| Peel-open Berth | 12,836 | 12,856 / 12,856 | 47.09 / 52.11 | 7.15e-07 |
| Rib-cage Hulk | 10,184 | 10,287 / 10,287 | 48.11 / 55.65 | 3.58e-07 |
| Hull Fragment A | 288 | 288 / 288 | 46.65 / 55.10 | 8.43e-08 |
| Hull Fragment B | 1,780 | 1,780 / 1,780 | 47.00 / 53.80 | 1.19e-07 |
| Hull Fragment C | 1,120 | 1,120 / 1,120 | 47.96 / 55.69 | 2.15e-07 |
| Hull Fragment D | 804 | 804 / 804 | 48.59 / 55.84 | 1.69e-07 |
| Tank Cluster | 3,788 | 3,874 / 3,874 | 47.09 / 55.58 | 1.69e-07 |

Density percentiles are surface-area weighted. B3 had positive player-side handedness and clear sightlines on a 13 × 9 grid over the glyph rectangle. Only the existing emergency-launch cabin glazing has nonzero wreck emission. [Place marking](stencils.png) · [Hulk at 9 units](hulk.png)

## Overlap scan

All seven saved grey sources were scanned. The matching-surface test used a normal dot product above 0.99994, a plane gap below 0.0025 units and more than 0.00005 square units of projected overlap. Cut remainders retain the outer surface. Triangulating them increased the triangle counts. No quarry dressing was found.

| Piece | Pairs before / after | Removed surface (u²) |
|---|---:|---:|
| Peel-open Berth | 8 / 0 | 0.001013 |
| Rib-cage Hulk | 50 / 0 | 0.040459 |
| Hull Fragments A–D | 0 / 0 | 0 |
| Tank Cluster | 195 / 0 | 0.662067 |

## Small Craft corrections

Each lamp uses its original housing, lens and folded shade. The housing and rear lip now expose the broad glass face. The grey and painted sources retain the original cable, yokes and other fittings. Lantern String remains 1,636 triangles and its overall dimensions are unchanged. [Native game-height comparison](../small-craft/game-detail.png)

| Lens, left to right | Visible face | Lit footprint (u) | Red emission level, P90 / 255 |
|---|---:|---:|---:|
| 1 | 100.00% | 0.000 × 0.000 | 0 |
| 2 | 100.00% | 0.460 × 0.405 | 221 |
| 3 | 100.00% | 0.460 × 0.405 | 181 |
| 4 | 100.00% | 0.460 × 0.405 | 54 |
| 5 | 99.82% | 0.460 × 0.405 | 235 |

The projected glass is 0.480 × 0.423 units. The lit footprint measures samples above 16% of each active lens’s 90th-percentile mask level. All five were checked with an 81 × 81 ray grid.

All five revised SmallCraft PNGs were compared with starting copies verified by SHA-256. The allowed rectangles were the lamp housings, banner field and hem, and cargo containers and castings. Zero changed pixels occurred outside those 152 charts. 3,897,562 atlas positions, including all five approved small craft, matched across every channel.

| Map | Changed texels | Changed outside allowed charts |
|---|---:|---:|
| Base | 46,763 | 0 |
| Emission | 823 | 0 |
| Ink | 14,164 | 0 |
| Light | 1,664 | 0 |
| Shadow | 21,126 | 0 |

## Frozen files

All 20 frozen painted sources, 20 FBXs, 15 earlier atlas PNGs and four material files matched their starting SHA-256 digests. The Crew Banner and Netted Cargo Blender and FBX files also matched; only their shared paint changed.

| File | Matching digest before and after |
|---|---|
| Buoy A.blend | `a89f64d1356a906d2d0a51c8094c1c3f722103680c02694df7f1acc28291b253` |
| Buoy B.blend | `a884c8762e7340e1c6af17c5f5ae049fdacee89f0854e142f1329dd91c265338` |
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
| Ore Skiff.blend | `9a4853339a61c45accef6f571dfd3fe0d03c8db669927ed783ceb1ad52abfc4b` |
| Ore Sorter Barge.blend | `38918beeabe2251631f62f757daf3cdf9ce1075165ec191090501790188e448b` |
| Play Yard.blend | `b14d66e8172e919a1da4feabfe50206c9162c27abdb7422eac007f40e3bfeafe` |
| Scrap Bales.blend | `44f628f7b1a55f4e20a12978c6ff2eb7148393db2c0b69cd5c5cea315d38735f` |
| Scrap Hauler.blend | `0eba796c71cefefee228357fcb266f139bfc3f59b88de18f3206a3a19bd6c899` |
| Tug.blend | `4c5f5d19fd38a37d2acb11ecb947656d09f96e18a50c43f7c65d3b7e960dcd87` |
| Buoy A.fbx | `d77103fff08b8c434e559a6d0bd0650a0fd576f2c1cc1f0be373f264ff202ec5` |
| Buoy B.fbx | `f00060e9a31fc21ff70752170ec75fc71a8a1e902e70c4f0f3db10b138b547a8` |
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
| Ore Skiff.fbx | `ee9ddae00994bb847ad9dada104f8bc790af873135aefdebf1565e27579b6884` |
| Ore Sorter Barge.fbx | `10a9fbde0f38fa6302b87a0c8fb03c72d30a51c5434f4bda983225a1a92c832e` |
| Play Yard.fbx | `2ab5be16befee0e41e6f2e369f61533e0a708d9276b2a5b5beaa17cd9b8f8edd` |
| Scrap Bales.fbx | `7739d8af142bf9ae2530b8906ea99968f571bfeeec803e0ca3b96f40c855620e` |
| Scrap Hauler.fbx | `5b35d5534ba67131c324d097be1f962990cbf796091c81fb9c4d0122b748666c` |
| Shoal Homes Paint.mat | `6a3ee6e483eba0c517916347773a13860186a5575ed1cd1367ace3bff5693892` |
| Shoal Homestead Paint.mat | `8eb831e2255e5799b25d633c31ade1ee151dbfb8817f79bf64474578416b46de` |
| Shoal Mining Paint.mat | `49386f250b36d3cfb27d0018210d408833ea7812b002c474559864cbb181d8bd` |
| Shoal Small Craft Paint.mat | `474f44970bd804c4fb39cec48e570c27ba821e839e6ba2e4cc14f9f501fda52d` |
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
| Tug.fbx | `72393560f5d35bc2254bf4e893c7bdd61a633177ec0a934e2f726a581743aee6` |

Median Base luminance on the surviving outer paint was 106.7 / 255 and on the inner faces 59.4 / 255, measured inside the polygon edges.

All 7,834 Small Craft polygon UV mappings used to establish chart ownership matched the saved layout within 0.000061 atlas pixels.
