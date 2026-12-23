# Homes verification

All six painted sources reopened and retained the grey sourcesâ€™ object transforms, vertex coordinates and triangulation. Each source resolved all five maps through relative paths. Each FBX reimported as a centred mesh with one PaintUV set and one Shoal Homes Paint slot. Its triangle count and world dimensions matched the manifest. The UV triangles matched the export.

The 4096 × 4096 atlas retains the existing UV layout and the former locations of deleted fittings. Chart scale is 52 px/unit on manufactured surfaces and 14 on basalt. Values below are the area-weighted 5th percentile and median.

| Piece | Manifest / FBX triangles | Metal px/unit | Rock px/unit |
|---|---:|---:|---:|
| Meeting Hall | 8,612 / 8,612 | 47.16 / 52.00 | — |
| Hab Rock A | 5,296 / 5,296 | 43.73 / 52.00 | 11.59 / 13.43 |
| Hab Rock B | 6,695 / 6,695 | 43.73 / 52.00 | 11.49 / 13.22 |
| Hab Rock C | 7,518 / 7,518 | 43.73 / 52.00 | 11.57 / 13.27 |
| Grow Terrace | 9,162 / 9,162 | 43.73 / 52.00 | 11.64 / 13.50 |
| Play Yard | 12,928 / 12,928 | 44.99 / 50.46 | — |

The four geometry edits were re-exported. Maximum measured export/reimport vertex displacement was 6.75 × 10⁻⁷ units. Meeting Hall and Play Yard use the identical FBXs from the previous capture. All six were reimported and checked against the updated manifest, material slot and UV set. The repaired rock retained the original corner UVs to within 0.00013 atlas pixels. [Geometry audit](terrace-audit.md)

## Paint and lettering checks

A pixel comparison against the starting PNGs found zero changes outside the selected UV rectangles (10,289,417 protected atlas locations). All basalt, domestic window, tank and household stencils retained their original texture pixels. The emission PNG matched byte-for-byte.

The household stencils A3, R4 and C5 were checked from +Y on reimported FBXs. The final HALL stencil is square to its forward deck; its current clearance and orientation check is recorded with the mining set. [Household markings](stencils.png) · [Meeting Hall stencil](../mining/stencils.png) · [Clearance and orientation checks](../mining/verification.md#markings-and-hall-correction)

## Frozen files

SHA-256 digests were recorded before the work and matched after the final export and review.

| File | Matching before and after SHA-256 |
|---|---|
| Lantern Rock.blend | `f23231afe96538ba25a46651e45579029f63b167e2e337d339b7e0bd7bc67eae` |
| Houseboat.blend | `699cde9127e0b554d2440bb6de22444fd2635d87abef8d9a9951b48180fcfdbd` |
| Chain Ferry.blend | `545a591df2eac7c3612f5c440f630d9a960d89e96ffbf60b6a2b2596baca2e04` |
| Scrap Bales.blend | `44f628f7b1a55f4e20a12978c6ff2eb7148393db2c0b69cd5c5cea315d38735f` |
| Lantern Rock.fbx | `12e24f689ce03b3a26a50f15fd257473578ba5c6a1a0fd123b9009777e69cdff` |
| Houseboat.fbx | `6aaaed24e530a0daf9cc6d98ceae23ea5323a1a86796a683f0bcee870bbc1cad` |
| Chain Ferry.fbx | `b2b034be5ff2dc3844f18e810940b62ec10ce554a18b3cb9586bad7c4cdc9c59` |
| Scrap Bales.fbx | `7739d8af142bf9ae2530b8906ea99968f571bfeeec803e0ca3b96f40c855620e` |
| Shoal_Homestead_Base.png | `ef999d8dfd71e7dfeb65fd1b76eae8d22e867d1ffbf9040d336a80a6bb44ccc5` |
| Shoal_Homestead_Emission.png | `c5b9aa29c1258a3b8659f3a1876911856517472882bbf8d0888aee49fa41a0ba` |
| Shoal_Homestead_Ink.png | `fafd988257cd535c0a736c0c31f9c5db58fd9698ef3c770e14270f547ab7a431` |
| Shoal_Homestead_Light.png | `641d663ada439dfbd460ad75595a67546a8c86f4df6131c47fc18321ea78ffa0` |
| Shoal_Homestead_Shadow.png | `fee7a38563f56d47c955f8c138268752f4a38384f9cb58a1c99e42a065e5a92a` |
| Shoal Homestead Paint.mat | `8eb831e2255e5799b25d633c31ade1ee151dbfb8817f79bf64474578416b46de` |
