"""Bake the heavy cannon's Graphic Shockwave atlases from the painted source strips.

usage: python art/vfx/cannon/bake.py [output-directory]     (default: art/vfx/cannon/out)

Needs Pillow and numpy. Reads source/*.jpg, settings.json and tuner.template.html beside this file.
Writes CannonMuzzle.png, CannonBowShock.png, CannonPressureHoop.png, CannonImpact.png, values.json and tuner.html.
stdout is one JSON line: {"outDir", "values", "textures": [...], "tuner"}, all absolute paths. Everything else goes to stderr.
Exit 0 on success. Exit 1 if a source or setting is missing or invalid, paint crosses out of its sprite's column,
or a baked frame touches the edge of its cell.
"""
import base64, io, json, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parent
CELL, SUPERSAMPLE, MARGIN = 256, 2, 4
# Where each strip's sprites sit, as fractions of the sheet width: four sprites in quarters, three on the quarter lines.
COLUMNS = {'muzzle': [0, .25, .5, .75, 1], 'flight': [0, .375, .625, 1], 'slam': [0, .25, .5, .75, 1]}
# A painted key on the flipbook's 0..1 timeline: fade-in starts, fully in, fade-out starts, gone, scale at first sight, scale at last.
# Sampled at eight frames, each key holds for two or three frames while it grows and the next key cuts in crisply, with
# no ghost of the last one left behind: spark, blast, blast, blast, breakup, breakup, remnant, remnant fading.
MUZZLE_KEYS = [(0, 0, .06, .14, .84, 1.00), (.08, .14, .44, .56, .80, 1.06), (.44, .54, .74, .84, .92, 1.08), (.72, .82, .92, 1.12, .96, 1.10)]
IMPACT_KEYS = [(0, 0, .05, .14, .88, 1.00), (.06, .12, .46, .56, .80, 1.06), (.46, .56, .74, .84, .92, 1.08), (.74, .84, .94, 1.14, .96, 1.10)]
STRETCH = 0.04  # extra growth along the shot axis as a key ages, so the blast lengthens more than it widens
SETTINGS = {  # key: (lowest allowed, highest allowed)
    'muzzleSize': (.2, 20), 'muzzleSeconds': (.02, 2), 'muzzleAlpha': (.01, 1),
    'bowWidth': (.1, 10), 'bowFps': (1, 60), 'bowAlpha': (.01, 1), 'bowGap': (-1, 1),
    'hoopStart': (.05, 10), 'hoopEnd': (.05, 10), 'hoopSeconds': (.02, 2), 'hoopInterval': (.02, 2), 'hoopAlpha': (.01, 1),
    'impactSize': (.2, 20), 'impactSeconds': (.02, 2), 'impactAlpha': (.01, 1), 'slugLength': (.1, 10),
}


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def recover(path):
    """Foreground-colour alpha recovery, as art/vfx/weapon-explosions/effects.js ships it: the strip is light painted
    over a flat dark backdrop, so each pixel is read as the brightest colour that could have produced it, at the lowest
    alpha. Returns premultiplied float RGBA."""
    px = np.asarray(Image.open(path).convert('RGB'), np.float64)
    border = np.concatenate([px[:6].reshape(-1, 3), px[-6:].reshape(-1, 3), px[:, :6].reshape(-1, 3), px[:, -6:].reshape(-1, 3)])
    backdrop = np.median(border, axis=0)
    lift = px - backdrop
    alpha = np.clip((lift / (255 - backdrop)).max(axis=2), 0, 1) * np.clip((lift.max(axis=2) - 4) / 7, 0, 1)  # JPEG noise sits under 4 levels
    # compression specks far from any real paint are dropped; glow next to paint is kept whole
    near = np.asarray(Image.fromarray(((alpha > .3) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))) > 1
    alpha = alpha * near
    return np.dstack([px - backdrop * (1 - alpha[..., None]), alpha * 255]) * (alpha[..., None] > 0) / 255


def sprites(name):
    """Cut one strip into its sprites. Each carries its premultiplied pixels, its paint box and its solid box, in sheet px."""
    sheet = recover(HERE / 'source' / f'{name}.jpg')
    alpha, width = sheet[..., 3], sheet.shape[1]
    cuts = [round(f * width) for f in COLUMNS[name]]
    for cut in cuts[1:-1]:
        if alpha[:, max(0, cut - 1):cut + 1].max() > .02:
            raise ValueError(f'{name}.jpg: paint crosses the column boundary at x={cut}; the sprites must stay in their columns')
    out = []
    for x0, x1 in zip(cuts, cuts[1:]):
        column = alpha[:, x0:x1]
        ys, xs = np.nonzero(column > .012)
        hy, hx = np.nonzero(column > .5)
        if not len(hy):
            raise ValueError(f'{name}.jpg: no paint found between x={x0} and x={x1}')
        box = (x0 + xs.min() - 2, ys.min() - 2, x0 + xs.max() + 3, ys.max() + 3)
        out.append({'pixels': sheet[box[1]:box[3], box[0]:box[2]], 'box': box,
                    'solid': (x0 + hx.min(), hy.min(), x0 + hx.max() + 1, hy.max() + 1), 'alpha': alpha})
    return out


def anchored(sprite, x, y):
    """Extents of a sprite's paint around an attach point: left, right, up, down, in sheet px."""
    x0, y0, x1, y1 = sprite['box']
    sprite['anchor'] = (x - x0, y - y0)
    return x - x0, x1 - x, y - y0, y1 - y


def stamp(canvas, sprite, pivot, scale_x, scale_y, opacity):
    """Composite a premultiplied sprite over a premultiplied canvas, scaled about its attach point."""
    h, w = sprite['pixels'].shape[:2]
    size = (max(1, round(w * scale_x)), max(1, round(h * scale_y)))
    planes = [np.asarray(Image.fromarray(np.ascontiguousarray(sprite['pixels'][..., c], np.float32), 'F').resize(size, Image.LANCZOS)) for c in range(4)]
    layer = np.clip(np.dstack(planes), 0, 1) * opacity
    layer[..., :3] = np.minimum(layer[..., :3], layer[..., 3:])  # resampling must not leave colour brighter than its coverage
    left, top = round(pivot[0] - sprite['anchor'][0] * scale_x), round(pivot[1] - sprite['anchor'][1] * scale_y)
    if left < 0 or top < 0 or left + size[0] > canvas.shape[1] or top + size[1] > canvas.shape[0]:
        raise ValueError('a frame reaches outside its cell')
    region = canvas[top:top + size[1], left:left + size[0]]
    region[:] = layer + region * (1 - layer[..., 3:])


def finish(cell, name, index):
    """Premultiplied box downsample to the final cell, with the edge check."""
    s = SUPERSAMPLE
    cell = cell.reshape(CELL, s, CELL, s, 4).mean(axis=(1, 3))
    edge = max(cell[0, :, 3].max(), cell[-1, :, 3].max(), cell[:, 0, 3].max(), cell[:, -1, 3].max())
    if edge > 6 / 255:
        raise ValueError(f'{name} frame {index} touches the edge of its cell')
    return cell


def flipbook(name, keys, timeline, frames, pivot, fit):
    """Synthesise the frames of a one-shot flipbook from its painted keys."""
    cells = []
    for i in range(frames):
        u, cell = i / (frames - 1), np.zeros((CELL * SUPERSAMPLE, CELL * SUPERSAMPLE, 4))
        for sprite, (start, full, fade, gone, s0, s1) in zip(keys, timeline):
            if u < start or u >= gone:
                continue
            opacity = (smooth((u - start) / (full - start)) if full > start else 1) * (1 - smooth((u - fade) / (gone - fade)))
            age = (u - start) / (gone - start)
            grow = s0 + (s1 - s0) * (1 - (1 - age) ** 2)
            if opacity > .01:
                stamp(cell, sprite, (pivot[0] * SUPERSAMPLE, pivot[1] * SUPERSAMPLE), fit * grow * SUPERSAMPLE, fit * grow * (1 + STRETCH * age) * SUPERSAMPLE, opacity)
        cells.append(finish(cell, name, i))
    return cells


def still(name, sprite, pivot, fit):
    cell = np.zeros((CELL * SUPERSAMPLE, CELL * SUPERSAMPLE, 4))
    stamp(cell, sprite, (pivot[0] * SUPERSAMPLE, pivot[1] * SUPERSAMPLE), fit * SUPERSAMPLE, fit * SUPERSAMPLE, 1)
    return finish(cell, name, 0)


def atlas(cells, columns):
    """Lay the cells out and convert to straight alpha. Colour is bled into the clear pixels around the paint, so
    bilinear sampling never pulls in black at an edge."""
    rows = -(-len(cells) // columns)
    sheet = np.zeros((rows * CELL, columns * CELL, 4))
    for i, cell in enumerate(cells):
        sheet[(i // columns) * CELL:(i // columns + 1) * CELL, (i % columns) * CELL:(i % columns + 1) * CELL] = cell
    alpha = sheet[..., 3]
    known = alpha > 1 / 510
    colour = np.where(known[..., None], sheet[..., :3] / np.where(known, alpha, 1)[..., None], 0)
    for _ in range(8):
        total, count = np.zeros_like(colour), np.zeros(known.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            total += np.roll(colour * known[..., None], (dy, dx), axis=(0, 1))
            count += np.roll(known, (dy, dx), axis=(0, 1))
        grow = ~known & (count > 0)
        colour[grow] = total[grow] / count[grow][:, None]
        known = known | grow
    rgba = np.dstack([np.clip(colour, 0, 1), np.where(alpha > 1 / 510, alpha, 0)])
    return Image.fromarray((rgba * 255).round().astype(np.uint8), 'RGBA'), rows


def bake(settings):
    muzzle, flight, slam = sprites('muzzle'), sprites('flight'), sprites('slam')
    room = CELL - 2 * MARGIN

    # Muzzle: every key shares the nose, the bottom of the blast's bright core. The blast rises along +Y.
    nose_y = max(k['solid'][3] for k in muzzle[:2])
    reach = [anchored(k, (k['solid'][0] + k['solid'][2]) / 2, nose_y) for k in muzzle]
    grown = [t[5] for t in MUZZLE_KEYS]
    side = max(max(l, r) * g for (l, r, _, _), g in zip(reach, grown))
    up = max(u * g * (1 + STRETCH) for (_, _, u, _), g in zip(reach, grown))
    below = max(d * g * (1 + STRETCH) for (_, _, _, d), g in zip(reach, grown))
    m_fit = min(room / (2 * side), room / (up + below))
    m_pivot = (CELL / 2, CELL - MARGIN - below * m_fit)
    m_cells = flipbook('CannonMuzzle.png', muzzle, MUZZLE_KEYS, 8, m_pivot, m_fit)

    # Impact: every key shares the contact line, the flat top the peak burst is painted against. The fan points along -Y.
    contact_y = slam[1]['solid'][1]
    reach = [anchored(k, (k['solid'][0] + k['solid'][2]) / 2, contact_y) for k in slam]
    grown = [t[5] for t in IMPACT_KEYS]
    i_side = max(max(l, r) * g for (l, r, _, _), g in zip(reach, grown))
    i_down = max(d * g * (1 + STRETCH) for (_, _, _, d), g in zip(reach, grown))
    i_up = max(u * g * (1 + STRETCH) for (_, _, u, _), g in zip(reach, grown))
    i_fit = (CELL / 2 - MARGIN) / max(i_side, i_down, i_up)
    i_cells = flipbook('CannonImpact.png', slam, IMPACT_KEYS, 8, (CELL / 2, CELL / 2), i_fit)

    # Bow shock: both frames share their outer apex, and the attach point is the first frame's inner apex, where the slug's nose goes.
    bows, hoop = flight[:2], flight[2]
    centre = round((bows[0]['solid'][0] + bows[0]['solid'][2]) / 2)
    inner = np.nonzero(bows[0]['alpha'][:, centre - 5:centre + 6].max(axis=1) > .5)[0]
    drop = inner.max() + 1 - bows[0]['solid'][1]
    reach = [anchored(k, (k['solid'][0] + k['solid'][2]) / 2, k['solid'][1] + drop) for k in bows]
    b_side, b_up, b_down = max(max(l, r) for l, r, _, _ in reach), max(u for _, _, u, _ in reach), max(d for _, _, _, d in reach)
    b_fit = min(room / (2 * b_side), room / (b_up + b_down))
    b_pivot = (CELL / 2, MARGIN + b_up * b_fit)
    b_cells = [still('CannonBowShock.png', k, b_pivot, b_fit) for k in bows]

    # Pressure hoop: centred on its own middle, long axis across the shot.
    hx0, hy0, hx1, hy1 = hoop['solid']
    l, r, u, d = anchored(hoop, (hx0 + hx1) / 2, (hy0 + hy1) / 2)
    h_fit = (CELL / 2 - MARGIN) / max(l, r, u, d)
    h_cells = [still('CannonPressureHoop.png', hoop, (CELL / 2, CELL / 2), h_fit)]

    images = {}
    for name, cells, columns in (('CannonMuzzle.png', m_cells, 4), ('CannonBowShock.png', b_cells, 2), ('CannonPressureHoop.png', h_cells, 1), ('CannonImpact.png', i_cells, 4)):
        images[name] = atlas(cells, columns)[0]

    # World sizes. Each setting is the size of the painted art; the quad is larger by the share of the cell the art fills.
    s, r4 = settings, lambda v: round(float(v), 4)
    m_tall = (up + below) * m_fit / CELL
    i_long = i_down * i_fit / CELL
    b_wide = (bows[0]['box'][2] - bows[0]['box'][0]) * b_fit / CELL
    h_wide = (hx1 - hx0) * h_fit / CELL
    layout = lambda texture, columns, rows, frames: {'texture': texture, 'columns': columns, 'rows': rows, 'frames': frames, 'cellWidth': CELL, 'cellHeight': CELL}
    values = {
        'shotAxis': '+Y', 'slugLengthWorld': s['slugLength'],
        'muzzle': {**layout('CannonMuzzle.png', 4, 2, 8), 'durationSeconds': s['muzzleSeconds'], 'fps': r4(8 / s['muzzleSeconds']), 'alpha': s['muzzleAlpha'],
                   'worldSize': r4(s['muzzleSize'] / m_tall), 'pivotX': .5, 'pivotY': r4(1 - m_pivot[1] / CELL),
                   'visibleWorldHeight': s['muzzleSize'], 'visibleWorldWidth': r4(s['muzzleSize'] * 2 * side / (up + below)), 'artFraction': r4(m_tall)},
        'bowShock': {**layout('CannonBowShock.png', 2, 1, 2), 'fps': s['bowFps'], 'alpha': s['bowAlpha'],
                     'worldSize': r4(s['bowWidth'] / b_wide), 'pivotX': .5, 'pivotY': r4(1 - b_pivot[1] / CELL),
                     'visibleWorldWidth': s['bowWidth'], 'noseGapWorld': s['bowGap'], 'artFraction': r4(b_wide)},
        'pressureHoop': {**layout('CannonPressureHoop.png', 1, 1, 1), 'lifetimeSeconds': s['hoopSeconds'], 'intervalSeconds': s['hoopInterval'], 'alpha': s['hoopAlpha'],
                         'startWorldSize': r4(s['hoopStart'] / h_wide), 'endWorldSize': r4(s['hoopEnd'] / h_wide), 'pivotX': .5, 'pivotY': .5,
                         'visibleStartWorldWidth': s['hoopStart'], 'visibleEndWorldWidth': s['hoopEnd'], 'artFraction': r4(h_wide)},
        'impact': {**layout('CannonImpact.png', 4, 2, 8), 'durationSeconds': s['impactSeconds'], 'fps': r4(8 / s['impactSeconds']), 'alpha': s['impactAlpha'],
                   'worldSize': r4(s['impactSize'] / i_long), 'pivotX': .5, 'pivotY': .5, 'fanAxis': '-Y',
                   'visibleWorldLength': s['impactSize'], 'visibleWorldWidth': r4(s['impactSize'] * 2 * i_side / i_down), 'artFraction': r4(i_long)},
    }
    return images, values


def load_settings():
    settings = json.loads((HERE / 'settings.json').read_text(encoding='utf-8'))
    for key, (low, high) in SETTINGS.items():
        value = settings.get(key)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not low <= value <= high:
            raise ValueError(f'settings.json: {key} must be a number from {low} to {high}, got {value!r}')
    unknown = sorted(set(settings) - set(SETTINGS))
    if unknown:
        raise ValueError(f'settings.json: unknown keys {unknown}')
    return settings


def inline(html, marker, payload):
    start = html.index(f'/*{marker}*/')
    end = html.index('/*END*/', start)
    return html[:start] + payload + html[end + len('/*END*/'):]


def main():
    out = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / 'out').resolve()
    settings = load_settings()
    images, values = bake(settings)
    out.mkdir(parents=True, exist_ok=True)
    textures, uris = [], {}
    for name, image in images.items():
        buffer = io.BytesIO()
        image.save(buffer, 'PNG', optimize=True)
        (out / name).write_bytes(buffer.getvalue())
        textures.append(str(out / name))
        uris[name] = 'data:image/png;base64,' + base64.b64encode(buffer.getvalue()).decode('ascii')
    (out / 'values.json').write_text(json.dumps(values, indent=1) + '\n', encoding='utf-8')
    html = (HERE / 'tuner.template.html').read_text(encoding='utf-8')
    for marker, payload in (('ATLASES', json.dumps(uris)), ('VALUES', json.dumps(values)), ('SETTINGS', json.dumps(settings))):
        html = inline(html, marker, payload)
    (out / 'tuner.html').write_text(html, encoding='utf-8', newline='\n')
    print(json.dumps({'outDir': str(out), 'values': str(out / 'values.json'), 'textures': textures, 'tuner': str(out / 'tuner.html')}))


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError, KeyError) as error:
        print(f'bake failed: {error}', file=sys.stderr)
        sys.exit(1)
