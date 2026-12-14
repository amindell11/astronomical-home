# Scattergun: Scrap Flak Shrapnel

The scattergun's muzzle blast, the wake behind each pellet, and the crunch where a pellet
lands: apricot and cream fire, slate smoke curls and steel chips. The 3D flak chunk is the
pellet; these effects sit around it. The sizes were judged against the weapon as the
prefabs have it: 8 pellets (6 on the Shoal variant) across a 20° fan, 60 u/s, 18 u range.

## Files

| File | Role |
|---|---|
| `source/muzzle.jpg`, `streak.jpg`, `impact.jpg` | The approved paintings, kept unchanged. Four muzzle keys, three wake frames, four impact keys, on a flat dark backdrop. |
| `settings.json` | Sizes in world units, durations, opacities. Nothing in it changes the textures. |
| `bake.py` | Recovers alpha from the paintings, builds the atlases and `values.json`, and writes a ready-to-open tuner. |
| `tuner.template.html` | The tuner page without its atlases. `bake.py` fills it in as `out/tuner.html`. |
| `out/` | Default bake output. Ignored by git. |

## Regenerate

```bash
python art/vfx/scattergun/bake.py [output-directory]
```

The output directory defaults to `art/vfx/scattergun/out`. The script needs Python with
Pillow and numpy, and no browser.

Success prints one JSON line on stdout, `{"outDir", "values", "textures", "tuner"}`, with
absolute paths, and exits 0. It exits 1, with the reason on stderr, when a source or
setting is missing or out of range, when paint crosses out of its sprite's column in a
source strip, or when a baked frame touches the edge of its cell.

Alpha recovery reads the paint two ways. Fire and glow are read as `../cannon/bake.py`
reads them: each pixel is the brightest colour that could have produced it over the
backdrop, at the lowest alpha, so halos stay soft and carry no navy. That reading turns
grey paint into a pale haze, so smoke and steel are read as an opaque body in their
painted colour instead, and the thin dark seams between their faces are closed. A body has
to be more than about four pixels wide, which keeps the blended rim around a flame from
turning into a dark hairline. `BODY_LIFT`, `BROAD` and `SEAM` in `bake.py` set this.

Frames are composed premultiplied at twice size and box-filtered down. The PNGs are
straight alpha, with colour bled into the clear pixels beside the paint so filtering never
pulls in black.

## Atlases

Every cell is 256×256. Frames run left to right, then top to bottom. Texture +Y is the shot
direction. Pivots in `values.json` are UV fractions from the bottom left.

| Texture | Layout | Pivot | Content |
|---|---|---|---|
| `ScatterMuzzle.png` | 4×2, 8 frames | Nose: bottom centre, `pivotY` ≈ 0.09 | Blast rising along +Y, smoke curling round the nose. Plays once. |
| `ScatterStreak.png` | 3×1, 3 frames | Top of the collar: top centre, `pivotY` ≈ 0.97 | Wake trailing along −Y. A horizontal strip for `CrackleFlipbook` with `_Frames = 3`. |
| `ScatterImpact.png` | 4×2, 8 frames | Hit point: cell centre | Radial burst with chips and smoke. It reads the same whichever way the quad is turned. Plays once. |

The eight muzzle and impact frames come from four painted keys each. A key holds for two or
three frames while it grows about its pivot, then the next key cuts in. The muzzle also
lengthens slightly along the shot; the impact grows evenly. The timelines are `MUZZLE_KEYS`
and `IMPACT_KEYS` in `bake.py`.

The muzzle and impact keys are placed by the middle of their columns in the source strip,
so a repaint has to keep each key centred in its quarter. The wake frames are placed by
their own collars and can sit anywhere inside their thirds.

## values.json

Each effect carries its layout, pivot, timing and opacity from `settings.json`, plus two
kinds of size:

- `worldSize` is the size of the square quad or particle. Use this in Unity.
- `visible…` is the size of the painted art inside it, which is what the setting names:
  blast height, wake length, burst width. `artFraction` is the ratio between them.

The other fields:

- `muzzle`, `impact`: `durationSeconds` and `fps` play the eight frames once.
- `streak`: `fps` cycles the three frames.
- `streakOverlapWorld`: how far ahead of the chunk's centre, along +Y, the streak's pivot
  sits, so the collar tucks in behind the chunk.
- `chunkSizeWorld`: the chunk size the sizes were judged against.

## Tune

Open `out/tuner.html`. It plays the baked atlases with the same pivots and sizes the game
will use, around spinning chunks, at combat scale or zoomed in. `Every size ×` scales the
muzzle, wake and impact at once. `Pellets` switches between the player's 8 and the Shoal's
6. `Stopping Power` adds what `StoppingPowerTell` plays: the impact again, unturned, 35%
larger for every pellet the hull has already taken. Copy the settings block into
`settings.json` and bake again. To publish the page, publish `out/tuner.html` with the
Artifact tool.

The chunks in the tuner are drawn stand-ins. Put renders of the real ones at
`source/flak_chunk_a.png`, `flak_chunk_b.png` and `flak_chunk_c.png` and the next bake
uses those instead. The two hulls, the target distance slider and the hull reactions are
preview stand-ins too.
