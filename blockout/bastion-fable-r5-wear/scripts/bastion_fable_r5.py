"""Bastion props round 5: the wear and paint pass on the eight round 4 / 4b props, then a UV unwrap and bake.

Wear is authored, bold and flat, in the drawn style; there is no grime noise:
- plates whose paint has worn back to dark steel along an edge or at a corner, and dented panels (painted);
- chipped bone faces, scorches, blast pocks and scratches (painted marks placed by hand);
- crooked bolted patch plates (small geometry with painted bolts);
- clutter from the concepts, kept sparse: a few slack cables, hanging lanterns and tags.

Each prop is then joined into one mesh, unwrapped, and its flat colour and paint baked to a single atlas
(`<tag>-atlas.png`), so the look no longer depends on the projector empties. Lamps stay separate emissive parts.

Runs on top of ../../bastion-fable-r4b-props/scripts/bastion_fable_r4b.py:
  blender -b --factory-startup --python bastion_fable_r5.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [vignette] [quick]
"""
from pathlib import Path

_r5 = Path(__file__).resolve()
_r4b_path = _r5.parents[2] / "bastion-fable-r4b-props" / "scripts" / "bastion_fable_r4b.py"
_r4b_text = _r4b_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r4b_path)
exec(compile(_r4b_text, str(_r4b_path), "exec"), globals())
__file__ = str(_r5)

SOOT, BARE, LIGHTS = "#2B2024", "#45404A", ("win", "lamp", "hot", "shield", "beam", "svc", "core", "ship", "ring", "foot")


# ---------------------------------------------------------------- painters

def _hash(t, seed):
    return np.modf(np.abs(np.sin(np.floor(t) * 12.9898 + seed * 78.233) * 43758.5453))[0]


def _edge(u, v, seed, sides, grow=0.0):
    """Where paint has worn off along the named sides (b, t, l, r): a band of uneven, blocky depth."""
    m = np.zeros(u.shape, bool)
    for i, side in enumerate(sides):
        d, t = {"b": (v, u), "t": (1 - v, u), "l": (u, v), "r": (1 - u, v)}[side]
        width = 0.035 + 0.12 * (_hash(t * 5, seed + i) > 0.5) + 0.1 * (_hash(t * 11, seed + i + 5) > 0.72)
        m |= d < width + grow
    return m


def _blot(u, v, seed=0.0, cx=0.5, cy=0.5, size=1.0, spiky=1.0):
    """Signed distance to an irregular blob; spiky=1 is a soot burst, lower values a rounder chip."""
    r, th = np.hypot(u - cx, v - cy) / size, np.arctan2(v - cy, u - cx)
    lobes = 4 + int(seed) % 3
    return r - (0.25 + spiky * 0.08 * np.sin(lobes * th + 1 + seed) + 0.045 * np.sin((2 * lobes - 1) * th + 2.3 * seed)
                + (1 - spiky) * 0.05 * np.sin(2 * th + seed))


def _pocks(u, v):
    return np.min([np.hypot(u - x, v - y) / r for x, y, r in ((0.3, 0.62, 0.075), (0.62, 0.38, 0.1), (0.7, 0.72, 0.055))],
                  axis=0)


def _scratches(u, v):
    return sum(((np.abs((v - 0.5) - 0.7 * (u - 0.5) - off) < 0.016) & (np.abs(u - 0.5) < span))
               for off, span in ((-0.2, 0.3), (0.0, 0.42), (0.17, 0.25))) > 0


def _mul(hexcol, k):
    c = _rgb(hexcol)
    return "#" + "".join(f"{int(min(1, x * k) * 255):02X}" for x in c[:3])


def _bolts(u, v):
    return np.min([np.hypot(u - x, v - y) for x in (0.14, 0.86) for y in (0.16, 0.84)], axis=0) < 0.07


# kind -> painter(u, v, base colour): layers over the base, later ones on top.
WORN = {
    "worna": lambda u, v, c: (c, [(_mul(c, 0.62), _edge(u, v, 1, "bl", 0.035)), (BARE, _edge(u, v, 1, "bl"))]),
    "wornb": lambda u, v, c: (c, [(_mul(c, 0.62), _edge(u, v, 2, "tr", 0.035)), (BARE, _edge(u, v, 2, "tr"))]),
    "wornc": lambda u, v, c: (c, [(_mul(c, 0.62), _edge(u, v, 3, "b", 0.03) | (u + v < 0.5)),
                                   (BARE, _edge(u, v, 3, "b") | (u + v < 0.43))]),
    "dent": lambda u, v, c: (c, [(_mul(c, 1.28), _blot(u, v, 1, 0.47, 0.53, 1.25) < 0),
                                  (_mul(c, 0.66), _blot(u, v, 1, 0.52, 0.48, 1.2) < 0)]),
    "chip": lambda u, v, c: (c, [("#8C7B68", (_blot(u, v, 4, 0.3, 0.68, 0.9, 0.2) < 0) | (_blot(u, v, 6, 0.72, 0.3, 0.6, 0.2) < 0)),
                                  ("#5F5450", _blot(u, v, 4, 0.27, 0.7, 0.42, 0.2) < 0)]),
    "chip2": lambda u, v, c: (c, [("#8C7B68", (_blot(u, v, 3, 0.62, 0.62, 1.0, 0.2) < 0) | (_blot(u, v, 8, 0.25, 0.25, 0.5, 0.2) < 0)),
                                   ("#5F5450", _blot(u, v, 3, 0.66, 0.6, 0.45, 0.2) < 0)]),
    "patch": lambda u, v, c: (c, [(_mul(c, 0.72), _edge(u, v, 9, "b", -0.01)), ("#221F25", _bolts(u, v))]),
}
_r4b_painters = _painters


class _Painters(dict):
    def __missing__(self, key):
        kind, mat = key.split(":")
        return lambda u, v: WORN[kind](u, v, PALETTE[mat])


def _painters():
    d = _Painters(_r4b_painters())
    d["scorch_red"] = lambda u, v: (RED, [("#4F1820", _blot(u, v) < 0.1), (SOOT, _blot(u, v) < 0)])
    d["scorch_red2"] = lambda u, v: (RED, [("#4F1820", _blot(u, v, 5, 0.52, 0.48) < 0.09), (SOOT, _blot(u, v, 5, 0.52, 0.48) < 0)])
    d["scorch_bone"] = lambda u, v: (BONE, [("#8A7966", _blot(u, v, 2) < 0.1), (SOOT, _blot(u, v, 2) < 0)])
    d["pocks_bone"] = lambda u, v: (BONE, [("#9C8B76", _pocks(u, v) < 1.5), ("#3A3336", _pocks(u, v) < 1.0)])
    d["pocks_red"] = lambda u, v: (RED, [(BARE, _pocks(u, v) < 1.5), ("#221B1E", _pocks(u, v) < 0.95)])
    d["scratch_red"] = lambda u, v: (RED, [("#C4B198", _scratches(u, v))])
    return d


def paint(key, size=256):
    """Painters return (base, ink, mask) or (base, [(colour, mask), ...]) with later layers on top."""
    name = f"paint-{key}"
    if name in bpy.data.images:
        return bpy.data.images[name]
    v, u = np.mgrid[0:size, 0:size].astype(np.float32) / (size - 1)
    got = _painters()[key](u, v)
    layers = got[1] if len(got) == 2 else [(got[1], got[2])]
    px = np.broadcast_to(_rgb(got[0]), (size, size, 4)).copy()
    for colour, mask in layers:
        px[mask] = _rgb(colour)
    im = bpy.data.images.new(name, size, size)
    im.pixels.foreach_set(px.astype(np.float32).ravel())
    im.pack()
    return im


# ---------------------------------------------------------------- wear helpers

_plain_facet, _facet_count = facet, [0]
_PICK = {0: "worna", 3: "wornb", 5: "dent", 8: "wornc"}


def facet(b, mat, r0, z0, r1, z1, k, n=8, phase=0.5, su=0.85, sv=0.85, proud=0.1, thick=0.15):
    """Hull plates as before, except that about four in ten red, oxblood and bone plates carry painted wear."""
    _facet_count[0] += 1
    kind = _PICK.get(_facet_count[0] * 7 % 10) if mat in ("red", "oxblood", "ivory") else None
    if kind is None or abs(r0 - r1) + abs(z0 - z1) < 0.3:
        return _plain_facet(b, mat, r0, z0, r1, z1, k, n=n, phase=phase, su=su, sv=sv, proud=proud, thick=thick)
    if mat == "ivory":
        kind = "chip"
    facet_paint(b, f"{kind}:{mat}", r0, z0, r1, z1, k, n=n, phase=phase, su=su, sv=sv, proud=proud, thick=thick)


def facet_mark(b, key, r0, z0, r1, z1, k, su=0.5, sv=0.5, slide=(0.0, 0.0), proud=0.112, n=8, phase=0.5, turn=0.0,
               plate=False):
    """An authored mark on a facet: paper-thin and ink-free, or with plate=True a bolted-on patch with an ink edge."""
    def at(r, z, j):
        a = 2 * math.pi * (j + phase) / n
        return Vector((r * math.cos(a), r * math.sin(a), z))

    quad = [at(r0, z0, k), at(r0, z0, k + 1), at(r1, z1, k + 1), at(r1, z1, k)]
    mid = sum(quad, Vector()) / 4
    u = (quad[1] - quad[0]).normalized()
    nrm = (quad[1] - quad[0]).cross(quad[3] - quad[0]).normalized()
    w = nrm.cross(u)
    hu, hw = (quad[1] - quad[0]).length * su / 2, (quad[3] - quad[0]).dot(w) * sv / 2
    c = mid + u * slide[0] + w * slide[1] + nrm * (proud + (0.06 if plate else 0))
    q = Matrix.Rotation(radians(turn), 3, nrm)
    eu, ew = q @ u * hu, q @ w * hw
    painted(b, key, [c - eu - ew, c + eu - ew, c + eu + ew, c - eu + ew], thick=0.07 if plate else 0.02, ink=plate)


def patch(b, mat, centre, u, v, turn=8.0):
    """A crooked bolted patch plate on a flat face: centre on the face, u and v its edges."""
    u, v = Vector(u), Vector(v)
    n = u.cross(v).normalized()
    q = Matrix.Rotation(radians(turn), 3, n)
    c, u, v = Vector(centre) + n * 0.07, q @ u, q @ v
    painted(b, f"patch:{mat}", [c - u / 2 - v / 2, c + u / 2 - v / 2, c + u / 2 + v / 2, c - u / 2 + v / 2], thick=0.07)


def lantern(b, hook, drop=0.6, sway=(0.08, 0.05)):
    """A small caged lantern hanging on a line from `hook`."""
    h = Vector(hook)
    foot = h + Vector((sway[0], sway[1], -drop))
    tube(b, "steeldk", [h, h.lerp(foot, 0.5) + Vector((sway[0] * 0.4, 0, 0)), foot], 0.025, smooth=3)
    box(b, "steeldk", tuple(foot + Vector((0, 0, -0.04))), (0.2, 0.2, 0.08), 0.04)
    box(b, "lamp", tuple(foot + Vector((0, 0, -0.2))), (0.16, 0.16, 0.24), 0.05)
    box(b, "steeldk", tuple(foot + Vector((0, 0, -0.35))), (0.12, 0.12, 0.05), 0.03)


def slack(b, p0, p1, sag=0.6, r=0.04, side=0.0):
    """A slack cable between two points."""
    p0, p1 = Vector(p0), Vector(p1)
    tube(b, "steeldk", [p0, p0.lerp(p1, 0.33) + Vector((0, side, -sag * 0.85)), p0.lerp(p1, 0.66) + Vector((0, side, -sag)), p1],
         r)


# ---------------------------------------------------------------- the eight props, worn

_buoy_a, _buoy_b, _standard, _caltrops = buoy_a, buoy_b, clan_standard, caltrops
_conduit_run, _generator, _half_slab, _relay = conduit_run, generator, half_slab, relay


def buoy_a(b, rocks=None):
    """Buoy A, worn: scorch on the waist, pocks, a crooked patch, chipped fins, an extra slack cable."""
    _buoy_a(b)
    b.begin("Buoy A")
    facet_mark(b, "scorch_red", 0.98, -0.4, 0.98, 0.3, 4, su=0.7, sv=0.85)
    facet_mark(b, "pocks_red", 0.98, 0.3, 0.52, 1.15, 6, su=0.6, sv=0.5, slide=(0, -0.1))
    facet_mark(b, "patch:steel", 0.98, -0.4, 0.98, 0.3, 6, su=0.55, sv=0.6, turn=11, plate=True)
    b.begin("Fins A")
    for a, kind, side in ((15, "chip", 1), (135, "chip2", -1), (250, "chip2", 1)):
        t, r = polar(1, a + 90) * side, polar(1, a) * -side
        mark(b, f"{kind}:ivory", polar(1.42, a, -0.1) + t * 0.122, r * 0.92, Vector((0, 0, 0.9)))
    b.begin("Cables A")
    slack(b, (0.2, -1.0, -0.45), (-0.9, -0.3, 0.2), sag=0.9, side=-0.3)


def buoy_b(b, rocks=None):
    """Buoy B, worn: scorch low on the hull, pocks, a crooked patch, chipped bone fin, two striped tags, a lantern."""
    _buoy_b(b)
    b.begin("Buoy B")
    facet_mark(b, "scorch_red2", 0.8, -0.8, 0.96, -0.22, 5, su=0.75, sv=0.95)
    facet_mark(b, "pocks_red", 0.96, 0.22, 0.5, 1.3, 4, su=0.6, sv=0.4)
    facet_mark(b, "patch:steel", 0.34, -1.65, 0.8, -0.8, 6, su=0.75, sv=0.5, turn=-9, plate=True)
    b.begin("Fins B")
    t, r = polar(1, 245), polar(1, 335)
    mark(b, "chip:ivory", polar(1.6, 335, -0.3) + t * 0.142, r * 0.75, Vector((0, 0, 1.05)))
    mark(b, "chip2:ivory", polar(1.6, 335, -0.3) - t * 0.142, r * -0.75, Vector((0, 0, 1.05)))
    b.begin("Tags B", parent="Buoy B")
    for x, drop in ((-0.75, 0.75), (-0.5, 1.05)):
        top = Vector((x, -0.62, -0.55))
        tube(b, "steeldk", [top, top + Vector((0, -0.02, -drop * 0.4))], 0.02, smooth=0)
        painted(b, "stripe_red", [top + Vector((-0.09, -0.03, -drop)), top + Vector((0.09, -0.03, -drop)),
                                  top + Vector((0.09, -0.03, -drop * 0.4)), top + Vector((-0.09, -0.03, -drop * 0.4))],
                thick=0.03)
    lantern(b, (0.7, 0.0, -0.9), 0.55)


def clan_standard(b, rocks=None):
    """Standard, worn: a crooked patch on the spar, a second slack rope and a hanging lantern."""
    _standard(b)
    b.begin("Spar")
    patch(b, "steel", (1.05, -0.22, 0.75), (0.34, 0, 0), (0, 0, 0.5), turn=7)
    patch(b, "ivory", (1.05, -0.22, -0.55), (0.34, 0, 0), (0, 0, 0.36), turn=-10)
    b.begin("Ropes")
    slack(b, (-0.3, 0.1, -0.6), (1.0, 0.2, -1.5), sag=0.5)
    lantern(b, (-1.0, 0.0, 0.2), 0.7)


def caltrops(b, rocks=None):
    """Caltrops, worn: patches on the two crated cores. The spikes carry no authored marks."""
    _caltrops(b)
    b.begin("Caltrop A")
    with b.push(T(-1.7, -0.2, 0) @ R("Z", 20) @ R("X", 15)):
        patch(b, "steel", (0.475, 0, 0.25), (0, 0.5, 0), (0, 0, 0.36), turn=12)
        patch(b, "ivory", (0, 0.475, -0.25), (-0.5, 0, 0), (0, 0, 0.34), turn=-8)


def conduit_run(b, rocks=None):
    """Conduit, worn: scorch, pocks, two crooked patches, a second slack cable and lantern."""
    _conduit_run(b)
    b.begin("Conduit run")
    with b.push(R("Y", 90)):
        facet_mark(b, "scorch_red", 0.5, 0.85, 0.5, 2.05, 4, su=0.9, sv=0.42, proud=0.072)
        facet_mark(b, "pocks_red", 0.5, -0.65, 0.5, 0.55, 3, su=0.85, sv=0.4, proud=0.072, slide=(0, 0.2))
        facet_mark(b, "patch:steel", 0.5, -2.15, 0.5, -0.95, 5, su=0.8, sv=0.4, proud=0.072, turn=9, plate=True)
        facet_mark(b, "patch:ivory", 0.5, 0.85, 0.5, 2.05, 3, su=0.7, sv=0.3, proud=0.072, turn=-12, slide=(0, -0.2),
                   plate=True)
    b.begin("Lantern drop")
    slack(b, (0.9, 0.35, -0.75), (2.2, 0.3, -0.8), sag=0.5)
    lantern(b, (-2.0, -0.3, -0.8), 0.5)


def generator(b, rocks=None):
    """Generator, worn: scorches on dome and belt, pocks, two crooked patches, a lantern and a slack cable."""
    _generator(b)
    b.begin("Generator")
    facet_mark(b, "scorch_red", 1.45, 0.6, 0.72, 1.45, 4, su=0.55, sv=0.65, proud=0.062)
    facet_mark(b, "scorch_red2", 1.85, -0.75, 1.85, -0.05, 5, su=0.5, sv=0.8, proud=0.062)
    facet_mark(b, "pocks_red", 1.3, -1.35, 1.85, -0.75, 4, su=0.5, sv=0.7, proud=0.062)
    facet_mark(b, "patch:steel", 1.45, 0.6, 0.72, 1.45, 6, su=0.5, sv=0.45, proud=0.062, turn=10, plate=True)
    facet_mark(b, "patch:ivory", 1.85, -0.75, 1.85, -0.05, 2, su=0.5, sv=0.6, proud=0.062, turn=-8, plate=True)
    b.begin("Cable coil")
    slack(b, (-1.9, -0.3, -0.5), (-0.6, -1.6, -0.9), sag=0.8)
    lantern(b, (-1.0, -1.3, -1.25), 0.5)


def half_slab(b, rocks=None):
    """Half slab, worn: scorches, scratches, chipped end blocks and caps, two crooked patches, a lantern."""
    _half_slab(b)
    b.begin("Armour plates")
    mark(b, "scorch_red", (0.25, -0.692, -0.3), (0.65, 0, 0), (0, 0, 0.65))
    mark(b, "scratch_red", (-1.45, -0.732, -0.35), (0.75, 0, 0), (0, 0, 0.6))
    mark(b, "scorch_red2", (0.2, 0.712, -0.4), (-0.6, 0, 0), (0, 0, 0.6))
    patch(b, "ivory", (-0.75, -0.72, 0.62), (0.55, 0, 0), (0, 0, 0.32), turn=-9)
    patch(b, "steel", (1.3, 0.72, -0.3), (-0.6, 0, 0), (0, 0, 0.45), turn=12)
    b.begin("End blocks")
    mark(b, "chip:ivory", (-2.5, -0.888, 0.05), (1.0, 0, 0), (0, 0, 1.5))
    mark(b, "chip2:ivory", (2.45, -0.812, -0.2), (0.9, 0, 0), (0, 0, 1.3))
    mark(b, "chip2:ivory", (-2.5, 0.888, 0.05), (-1.0, 0, 0), (0, 0, 1.5))
    mark(b, "pocks_bone", (-2.5, -0.9, 0.5), (0.5, 0, 0), (0, 0, 0.5))
    b.begin("Underside")
    lantern(b, (1.5, 0.3, -1.35), 0.5)


def relay(b, rocks=None):
    """Relay, worn: a crooked patch on the armoured arc, a lantern under the ring. Its curved parts carry no marks."""
    _relay(b)
    b.begin("Relay ring")
    with b.push(R("X", 14)):
        r, t = polar(1, 205), polar(1, 295)
        patch(b, "steel", polar(1.88, 205, 0.44), r * 0.36, t * 0.5, turn=14)
    b.begin("Cables")
    lantern(b, (1.6, 0.3, -0.25), 0.6)


PIECES = {
    "buoy-a": (buoy_a, 6.0, "BASTION PROP  /  APPROACH BUOY A", buoy_a.__doc__),
    "buoy-b": (buoy_b, 6.5, "BASTION PROP  /  APPROACH BUOY B", buoy_b.__doc__),
    "clan-standard": (clan_standard, 9.0, "BASTION PROP  /  CLAN STANDARD", clan_standard.__doc__),
    "caltrops": (caltrops, 10.0, "BASTION PROP  /  CHAINED CALTROPS", caltrops.__doc__),
    "conduit-run": (conduit_run, 7.5, "BASTION PROP  /  CONDUIT RUN", conduit_run.__doc__),
    "generator": (generator, 7.0, "BASTION PROP  /  GENERATOR POD", generator.__doc__),
    "half-slab": (half_slab, 8.5, "BASTION PROP  /  HALF SLAB", half_slab.__doc__),
    "relay": (relay, 7.0, "BASTION PROP  /  RELAY", relay.__doc__),
}
SPEC = {
    "buoy-a": dict(ink=0.045, yaw=-20, tilt=-62, turn=18, ortho=5.6),
    "buoy-b": dict(ink=0.045, yaw=-25, tilt=-64, turn=-12, ortho=6.2),
    "clan-standard": dict(ink=0.05, yaw=-18, tilt=-68, turn=10, ortho=8.5),
    "caltrops": dict(ink=0.05, yaw=8, tilt=-42, turn=0, ortho=9.5),
    "conduit-run": dict(ink=0.05, yaw=-14, tilt=-50, turn=12, ortho=7.0),
    "generator": dict(ink=0.055, yaw=-25, tilt=-58, turn=8, ortho=6.5),
    "half-slab": dict(ink=0.06, yaw=-16, tilt=-48, turn=14, ortho=8.4),
    "relay": dict(ink=0.05, yaw=-30, tilt=-66, turn=0, ortho=6.5),
}


# ---------------------------------------------------------------- unwrap and bake

def _cel_from(m, colour_from):
    """The station cel ramp over an arbitrary colour socket."""
    nt = m.node_tree
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    to_rgb = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, (0, 0, 0, 1)
    cr.elements[1].position, cr.elements[1].color = SHADE_MID, (0.55, 0.55, 0.55, 1)
    top = cr.elements.new(SHADE_LIT)
    top.color = (1, 1, 1, 1)
    shade = nt.nodes.new("ShaderNodeMix")
    shade.data_type, shade.blend_type = "RGBA", "MULTIPLY"
    shade.inputs[0].default_value = 1.0
    sa, sb = colour_sockets(shade.inputs)[:2]
    sb.default_value = (0.40, 0.40, 0.62, 1.0)
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a, b_ = colour_sockets(mix.inputs)[:2]
    emit = nt.nodes.new("ShaderNodeEmission")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    for src, dst in ((colour_from, sa), (colour_sockets(shade.outputs)[0], a), (colour_from, b_), (diff.outputs[0], to_rgb.inputs[0]),
                     (to_rgb.outputs[0], ramp.inputs[0]), (ramp.outputs[0], mix.inputs[0]),
                     (colour_sockets(mix.outputs)[0], emit.inputs[0]), (emit.outputs[0], out.inputs[0])):
        nt.links.new(src, dst)


def bake(tag, root, scene, size=2048):
    """Join the hull parts, unwrap, bake flat colour and paint to one atlas, and leave a baked twin in the file."""
    bpy.context.view_layer.update()   # part pivots must be resolved before their meshes are moved into root space
    kit = [ob for ob in root.children_recursive if ob.type == "MESH" and not ob.name.endswith("/ ink")
           and ob.data.materials and ob.data.materials[0].name not in LIGHTS]
    slots, bm = [], bmesh.new()
    for ob in kit:
        mat = ob.data.materials[0]
        if mat not in slots:
            slots.append(mat)
        tmp = ob.data.copy()
        tmp.transform(root.matrix_world.inverted() @ ob.matrix_world)
        for p in tmp.polygons:
            p.material_index = slots.index(mat)
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    me = bpy.data.meshes.new(f"{tag} baked")
    bm.to_mesh(me)
    bm.free()
    for mat in slots:
        me.materials.append(mat)
    twin = bpy.data.objects.new(f"{tag} baked", me)
    col = bpy.data.collections.new("Baked (export)")
    scene.collection.children.link(col)
    col.objects.link(twin)
    twin.parent = root
    bpy.context.view_layer.update()
    for ob in bpy.context.view_layer.objects:
        ob.select_set(False)
    twin.select_set(True)
    bpy.context.view_layer.objects.active = twin
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=0.012)
    bpy.ops.object.mode_set(mode="OBJECT")

    atlas = bpy.data.images.new(f"{tag}-atlas", size, size)
    undo = []
    for mat in slots:
        nt = mat.node_tree
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        old = out.inputs[0].links[0].from_socket
        target = nt.nodes.new("ShaderNodeTexImage")
        target.image = atlas
        nt.nodes.active = target
        flat_emit = nt.nodes.new("ShaderNodeEmission")
        tex = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.name != target.name), None)
        if tex:
            nt.links.new(tex.outputs["Color"], flat_emit.inputs[0])
        else:
            mix = next(n for n in nt.nodes if n.type == "MIX")
            flat_emit.inputs[0].default_value = colour_sockets(mix.inputs)[1].default_value
        nt.links.new(flat_emit.outputs[0], out.inputs[0])
        undo.append((nt, out, old, target, flat_emit))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.render.bake.margin = 12
    bpy.ops.object.bake(type="EMIT")
    scene.render.engine = "BLENDER_EEVEE"
    for nt, out, old, target, flat_emit in undo:
        nt.links.new(old, out.inputs[0])
        nt.nodes.remove(target)
        nt.nodes.remove(flat_emit)
    atlas.filepath_raw, atlas.file_format = f"{OUT}/{tag}-atlas.png", "PNG"
    atlas.save()
    atlas.pack()

    baked = bpy.data.materials.new(f"{tag} baked")
    baked.use_nodes = True
    baked.node_tree.nodes.clear()
    tex = baked.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = atlas
    _cel_from(baked, tex.outputs["Color"])
    me.materials.clear()
    me.materials.append(baked)
    for p in me.polygons:
        p.material_index = 0
    shell = bpy.data.objects.new(f"{tag} baked / ink", me)
    col.objects.link(shell)
    shell.parent = root
    d = shell.modifiers.new("ink", "DISPLACE")
    d.direction, d.strength, d.mid_level = "NORMAL", SPEC[tag]["ink"], 0.0
    shell.material_slots[0].link = "OBJECT"
    shell.material_slots[0].material = MATS["ink"]
    shell.visible_shadow = False
    kit_all = kit + [bpy.data.objects[ob.name + " / ink"] for ob in kit if ob.name + " / ink" in bpy.data.objects]
    return [twin, shell], kit_all


def show_baked(baked, kit, on):
    for ob in baked:
        ob.hide_render = not on
    for ob in kit:
        ob.hide_render = on


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    MATS.update(materials())
    for key in ("shield", "beam", "hot", "lamp"):
        MATS[key] = glow(key, GLOW[key])
    facts = {}
    for tag in [t for t in (WANT or list(PIECES)) if t != "vignette"]:
        _, ortho, title, sub = PIECES[tag]
        spec = SPEC[tag]
        clear_scene()
        b, root, tris = build(tag, scene, MATS)
        baked, kit = bake(tag, root, scene)
        hero = (Quaternion((0, 1, 0), radians(spec["turn"])) @ Quaternion((1, 0, 0), radians(spec["tilt"]))
                @ Quaternion((0, 0, 1), radians(spec["yaw"])))
        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = hero
        centre(root)
        show_baked(baked, kit, True)
        render(scene, f"{OUT}/{tag}-hero.png")     # the hero is rendered from the baked mesh and its atlas
        show_baked(baked, kit, False)
        if not QUICK:
            render(scene, f"{OUT}/{tag}-hero-kit.png")
        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        show_baked(baked, kit, True)
        for label, q in (("top", Quaternion()), ("underside", Quaternion((1, 0, 0), math.pi)), ("placed", GAME_TILT)):
            root.rotation_quaternion = q
            centre(root)
            render(scene, f"{OUT}/{tag}-{label}.png")
        show_baked(baked, kit, False)
        root.rotation_quaternion = Quaternion()
        root.location = (0, 0, 0)
        size = b.high - b.low
        facts[tag] = {"title": title, "sub": " ".join(sub.split()), "size_u": [round(x, 1) for x in size], "tris": tris,
                      "paints": len(getattr(b, "paints", [])), "atlas": f"{tag}-atlas.png",
                      "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris} paints={facts[tag]['paints']}")
        if QUICK:
            continue
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        for sz in (25, 15):
            game_frame(scene, MATS, tag, sz, f"{OUT}/{tag}-game-z{sz}.png")
    if not QUICK:
        old = Path(f"{OUT}/facts.json")
        merged = json.loads(old.read_text()) if old.exists() else {}
        merged.update(facts)
        old.write_text(json.dumps(merged, indent=1), encoding="utf-8")
    if not WANT or "vignette" in WANT:
        vignette(scene, f"{OUT}/vignette.png")


main()
