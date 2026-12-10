# Heavy cannon: Graphic Shockwave

The cannon's muzzle blast, flight dressing and kinetic slam, in clean white-gold light: a
concussive flash with a shock ring at the nose, a bow shock on the shell with pressure
hoops shed behind it, and a shove-fan at the hit. The slug is unpowered, so nothing burns
behind it in flight. The 3D heat-scored slug is the shell; these effects sit around it.
Weapon numbers come from [#1963](https://github.com/amindell11/astronomical-home/issues/1963)
and [#1992](https://github.com/amindell11/astronomical-home/issues/1992).

## Files

| File | Role |
|---|---|
| `source/muzzle.jpg`, `flight.jpg`, `slam.jpg` | The approved paintings, kept unchanged. Four muzzle keys, two bow-shock frames and a hoop, four slam keys, on a flat dark backdrop. |
| `settings.json` | Sizes in world units, durations, opacities. Nothing in it changes the textures. |
| `bake.py` | Recovers alpha from the paintings, builds the atlases and `values.json`, and writes a ready-to-open tuner. |
| `tuner.template.html` | The tuner page without its atlases. `bake.py` fills it in as `out/tuner.html`. |
| `out/` | Default bake output. Ignored by git. |

## Regenerate

```bash
python art/vfx/cannon/bake.py [output-directory]
```

The output directory defaults to `art/vfx/cannon/out`. The script needs Python with Pillow
and numpy, and no browser.

Success prints one JSON line on stdout, `{"outDir", "values", "textures", "tuner"}`, with
absolute paths, and exits 0. It exits 1, with the reason on stderr, when a source or
setting is missing or out of range, when paint crosses out of its sprite's column in a
source strip, or when a baked frame touches the edge of its cell.

Alpha recovery is the one `../weapon-explosions/effects.js` uses: each pixel is read as the
brightest colour that could have produced it over the backdrop, at the lowest alpha, so
glows stay soft and carry no navy with them. Frames are composed premultiplied at twice
size and box-filtered down. The PNGs are straight alpha, with colour bled into the clear
pixels beside the paint so filtering never pulls in black.

## Atlases

Every cell is 256×256. Frames run left to right, then top to bottom. Texture +Y is the shot
direction. Pivots in `values.json` are UV fractions from the bottom left.

| Texture | Layout | Pivot | Content |
|---|---|---|---|
| `CannonMuzzle.png` | 4×2, 8 frames | Nose: bottom centre, `pivotY` ≈ 0.066 | Blast rising along +Y. Plays once. |
| `CannonBowShock.png` | 2×1, 2 frames | The slug's nose: the inside of the arch, `pivotY` ≈ 0.80 | Bow shock opening toward −Y. Swap the two frames at `fps`. |
| `CannonPressureHoop.png` | 1 frame | Centre | One hoop, long axis across the shot. |
| `CannonImpact.png` | 4×2, 8 frames | Contact point: cell centre | Shove-fan along −Y, as in `LaserImpact.png` and `RipperImpact.png`. Frame 0 is the hit-stop flash. Plays once. |

The eight muzzle and impact frames come from four painted keys each. A key holds for two or
three frames while it grows about its pivot and lengthens slightly along the shot, then the
next key cuts in. The timelines are `MUZZLE_KEYS` and `IMPACT_KEYS` in `bake.py`.

The impact art fills only the lower half of its cell, because the contact point sits at the
centre and the fan points one way.

## values.json

Each effect carries its layout, pivot, timing and opacity from `settings.json`, plus two
kinds of size:

- `worldSize` is the size of the square quad or particle. Use this in Unity.
- `visible…` is the size of the painted art inside it, which is what the setting names:
  blast height, bow width, hoop width, fan length. `artFraction` is the ratio between them.

The other fields:

- `muzzle`, `impact`: `durationSeconds` and `fps` play the eight frames once.
- `bowShock`: `noseGapWorld` moves the pivot ahead of the slug's nose along +Y.
- `pressureHoop`: one hoop every `intervalSeconds`, left where the slug's tail was. Over
  `lifetimeSeconds` it grows from `startWorldSize` to `endWorldSize` and fades from `alpha` to 0.
- `slugLengthWorld`: the slug length the sizes were judged against.

## Tune

Open `out/tuner.html`. It plays the baked atlases with the same pivots and sizes the game
will use, around the heat-scored slug, at combat scale or zoomed in. `Every size ×` scales
the whole effect at once. Copy the settings block into `settings.json` and bake again. To
publish the page, publish `out/tuner.html` with the Artifact tool.

The slug render in the tuner, the two hulls and the stage timings are preview stand-ins.
