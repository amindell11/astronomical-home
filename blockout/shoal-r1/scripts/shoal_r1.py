"""Shoal wreck field, massing round 1: broken hull section (free and rammed into an asteroid), engine block,
and a lit salvage pod harpooned into a hull section.

Runs on top of bastion_blockout.py (builder, asteroid anchors, ship, game-size frames) and lib_gate2_stations.py.
The wrecks are dead and dark; only the pod carries lights. Big chunks are solid cover: the top view draws
their collider footprint, the convex outline of everything but the pod.

Run: blender -b --factory-startup --python shoal_r1.py -- <outdir> <src dir with .blend copies> [tag ...]
"""
import random as _random
from pathlib import Path

from mathutils import geometry as _geometry

_r1 = (Path(__file__).resolve().parent / "bastion_blockout.py").read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
exec(compile(_r1, "bastion_blockout.py", "exec"), globals())

# Shoal station dress (fd7-dress-colour.json): rust hull, dark rust, near-black, orange trim, pale plate, verdigris.
PALETTE.update({"bone": "#A8714A", "canvas": "#6E4B36", "slate": "#261E1B", "ochre": "#E8862A",
                "brick": "#D8C29A", "blue": "#5F7468"})
PALETTE_WIN = "#FF9548"
FOOTPRINT = "#7FE0FF"

# The game-size frames show the repair station (gate 2 gimbal, 29 u) for scale.
drum = gimbal
ARMORY_SCALE = 1.02


def ragged_end(b, x, w, h, out, seed=0, mats=("bone", "canvas", "blue")):
    """Torn plates sticking past a hull break at x; `out` is +1 or -1 along X."""
    rng = _random.Random(seed)
    for k in range(10):
        a = radians(k * 36 + rng.uniform(-10, 10))
        y, z = (w / 2 - 0.3) * math.cos(a), (h / 2 - 0.3) * math.sin(a)
        reach = rng.uniform(0.3, 1.6)
        b.prism(mats[k % len(mats)], (x - out * 0.4, y, z), (x + out * reach, y, z), rng.uniform(1.0, 1.9), 0.3,
                0.06, up=(0, math.cos(a), math.sin(a)), taper=0.55, tlen=reach * 0.5)


def cut_face(b, x, w, h, out, seed):
    """A sliced end: dark interior plug, torn plating, and two bare ribs standing past the cut on a keel."""
    box(b, "slate", (x - out * 0.1, 0, 0), (0.3, w - 1.0, h - 1.0), 0.6)
    ragged_end(b, x, w, h, out, seed=seed)
    for i, step in enumerate((0.9, 2.0)):
        with b.push(T(x + out * step, 0, 0) @ R("Y", 90)):
            b.arc("canvas", min(w, h) / 2 - 0.35, -30 + 25 * i, 215 - 40 * i, 0.5, 0.55, 0.1, taper=0.7, step=15)
    b.prism("slate", (x - out * 0.2, 0, -h / 2 + 0.45), (x + out * 2.4, 0, -h / 2 + 0.6), 0.8, 0.6, 0.12,
            taper=0.5, tlen=0.6)


def hull_body(b, x0, x1, w=6.2, h=4.8, seed=0):
    """Slab-sided armoured hull: an old warship's chunky belt and deck, rusted, one sliced end at each side."""
    b.begin("Hull section")
    b.prism("bone", (x0, 0, 0), (x1, 0, 0), w, h, 1.1)
    rng = _random.Random(seed)
    n = 3
    span = (x1 - x0 - 1.0) / n
    for s in (1, -1):
        for i in range(n):
            a = x0 + 0.5 + i * span
            xbar(b, "canvas", a + 0.12, a + span - 0.12, s * (w / 2 + 0.12), -0.2, 0.32, 2.4, 0.08, taper=0.92,
                 tlen=0.2)
    for i, (a, c, m) in enumerate(((x0 + 1.0, x0 + 4.6, "blue"), (x1 - 4.2, x1 - 1.4, "blue"))):
        xbar(b, m, a, c, -0.8 + 1.6 * i, h / 2 + 0.06, 2.0, 0.14, 0.05)
    for a, c in ((x0 + 0.8, x0 + 3.2), (x0 + 4.0, x1 - 3.6), (x1 - 2.8, x1 - 1.0)):
        xbar(b, "ochre", a, c, w / 2 - 0.7, h / 2 + 0.08, 0.35, 0.14, 0.04)
    tx = (x0 + x1) / 2 + 1.0
    box(b, "canvas", (tx, -0.8, h / 2 + 0.55), (2.6, 2.4, 1.1), 0.4)
    b.prism("slate", (tx + 1.2, -0.8, h / 2 + 0.6), (tx + 2.6, -0.8, h / 2 + 0.6), 0.45, 0.45, 0.08, taper=0.5,
            tlen=0.4)
    cut_face(b, x1, w, h, 1, seed + 1)
    cut_face(b, x0, w, h, -1, seed + 2)


def hull_free(b, rocks):
    hull_body(b, -6.0, 5.0, seed=10)


def hull_rammed(b, rocks):
    """The same section driven end-first into an asteroid: rock swallows one cut face, the other stays open."""
    rocks.add(b, "Asteroid5", (7.4, 0.6, -0.4), 8.5, (-10, 20, 140))
    with b.push(R("Z", 10) @ R("Y", 8)):
        hull_body(b, -6.0, 5.0, seed=20)


def engine_block(b, rocks):
    """A detached twin-bell engine: armoured housing, torn mounting stubs at the front, bells at the back."""
    b.begin("Engine block")
    box(b, "bone", (0.6, 0, 0), (5.0, 4.4, 3.0), 0.7)
    for s in (1, -1):
        xbar(b, "canvas", -1.6, 2.8, s * 2.32, 0, 0.28, 2.0, 0.08)
    xbar(b, "ochre", -1.4, 1.2, 1.2, 1.56, 0.4, 0.14, 0.04)
    xbar(b, "blue", 0.2, 2.6, -1.0, 1.56, 1.6, 0.14, 0.04)
    box(b, "slate", (3.1, 0, 0), (0.25, 3.4, 2.0), 0.4)
    for y, z, length in ((1.3, 0.6, 1.4), (-1.2, 0.5, 0.8), (0.1, -0.8, 1.9)):
        b.prism("slate", (3.0, y, z), (3.0 + length, y, z), 0.6, 0.6, 0.12)
        b.prism("canvas", (3.0 + length - 0.1, y, z), (3.0 + length + 0.35, y + 0.15, z), 0.9, 0.25, 0.05,
                taper=0.5, tlen=0.2)
    for y in (-1.15, 1.15):
        with b.push(T(-1.9, y, 0) @ R("Y", -90)):
            b.lathe("slate", [(0.6, 0), (0.85, 0.6), (1.2, 1.6), (1.25, 1.85)], sides=10)
            b.lathe("canvas", [(1.32, 1.55), (1.32, 1.85)], sides=10)


def pod_and_harpoon(b, rocks):
    """A lit Shoal work pod tethered by cable to a harpoon driven into a free hull section."""
    hull_body(b, -6.0, 5.0, seed=30)
    b.begin("Salvage pod", frame=T(3.0, -7.0, 0.8))
    with b.push(T(3.0, -7.0, 0.8)):
        with b.push(R("Z", 25) @ R("Y", 90)):
            b.lathe("brick", [(0.45, -1.9), (1.05, -1.3), (1.05, 1.2), (0.55, 1.9)], sides=8)
            b.lathe("ochre", [(1.12, -0.3), (1.12, 0.3)], sides=8)
        box(b, "win", (0.8, -0.65, 0.65), (1.0, 0.04, 0.22), 0.01)
        box(b, "win", (-0.4, -1.0, 0.45), (0.5, 0.04, 0.22), 0.01)
        b.prism("slate", (1.4, 0.7, 0.2), (2.9, 1.9, 0.0), 0.2, 0.2, 0.04)
        box(b, "svc", (3.0, 2.0, 0.0), (0.3, 0.3, 0.3), 0.08)
        for k in range(6):
            a = radians(k * 60 + 15)
            box(b, "win", (3.0 + 0.6 * math.cos(a), 2.0 + 0.6 * math.sin(a), 0.2 * (k % 2)), (0.12, 0.12, 0.12), 0.03)
    b.begin("Harpoon cable")
    pts = [Vector((2.0, -5.9, 0.5)), Vector((1.6, -4.6, 1.8)), Vector((1.0, -3.6, 2.6)), Vector((0.6, -2.6, 2.75))]
    for p0, p1 in zip(pts, pts[1:]):
        b.prism("slate", p0, p1, 0.12, 0.12, 0.02)
    b.prism("ochre", (0.6, -2.6, 2.75), (0.3, -1.6, 2.2), 0.3, 0.3, 0.05, taper=0.2, tlen=0.6)
    box(b, "slate", (0.6, -2.6, 2.75), (0.5, 0.5, 0.25), 0.08)


PIECES = {
    "hull-free": (hull_free, 18.0, "SHOAL WRECK  /  BROKEN HULL SECTION, FREE",
                  "An 11 u slice of an old armoured warship (5.5 ship lengths, 16 u with the bare ribs): belt plates, "
                  "deck patches, a dead turret, ribs past both cuts. Dark."),
    "hull-rammed": (hull_rammed, 22.0, "SHOAL WRECK  /  BROKEN HULL SECTION, RAMMED INTO AN ASTEROID",
                    "The same section driven cut-first into an 8.5 u asteroid; the open cut faces out."),
    "engine-block": (engine_block, 12.0, "SHOAL WRECK  /  DETACHED ENGINE BLOCK",
                     "An 8 u twin-bell engine (4 ship lengths): armoured housing, torn mounting stubs, bells. Dark."),
    "pod-harpoon": (pod_and_harpoon, 22.0, "SHOAL WRECK  /  SALVAGE POD HARPOONED INTO A HULL SECTION",
                    "A 4 u lit work pod (2 ship lengths) with a cutting light, cabled to a harpoon in the hull's deck."),
}

NO_COVER = ("Salvage pod", "Harpoon cable")


def footprint(root, mats):
    """Convex outline of the solid parts as seen by the top camera, drawn just above them."""
    pts = []
    for ob in root.children_recursive:
        if ob.type != "MESH" or ob.name.endswith("/ ink") or any(ob.name.startswith(n) for n in NO_COVER):
            continue
        if ob.parent and any(ob.parent.name.startswith(n) for n in NO_COVER):
            continue
        mw = ob.matrix_world
        pts += [(mw @ v.co).to_2d() for v in ob.data.vertices]
    hull_idx = _geometry.convex_hull_2d(pts)
    ring = [pts[i] for i in hull_idx]
    bm = bmesh.new()
    n = len(ring)
    for i in range(n):
        p0, p1 = ring[i], ring[(i + 1) % n]
        d = (p1 - p0).normalized()
        nrm = Vector((-d.y, d.x)) * 0.09
        vs = [bm.verts.new((*(p + o), 30.0)) for p, o in ((p0, -nrm), (p1, -nrm), (p1, nrm), (p0, nrm))]
        bm.faces.new(vs)
    me = bpy.data.meshes.new("Collider footprint")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mats["foot"])
    ob = bpy.data.objects.new("Collider footprint (top view only)", me)
    ob.visible_shadow = False
    return ob


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    mats = materials()
    mats["foot"] = glow("foot", FOOTPRINT)
    facts = {}
    for tag in WANT or list(PIECES):
        build, ortho, title, sub = PIECES[tag]
        clear_scene()
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        b, root, tris = build_piece(tag, scene, mats)
        bpy.context.view_layer.update()
        foot = footprint(root, mats)
        ref = bpy.data.collections.new("Reference")
        scene.collection.children.link(ref)
        ref.objects.link(foot)
        views = VIEWS + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(3, seed=1830))] + [("tilt", TILT)]
        for label, q in views:
            root.rotation_quaternion = q
            foot.hide_render = label != "top"
            render(scene, f"{OUT}/{tag}-{label}.png")
        root.rotation_quaternion = Quaternion()
        foot.hide_render = False
        size = b.high - b.low
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        facts[tag] = {"title": title, "sub": sub, "size_u": [round(v, 1) for v in size],
                      "size_ship_lengths": round(max(size.x, size.y) / SHIP_LEN, 1), "tris": tris,
                      "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        for sz, tilt in ((25, False), (15, True)):
            game_frame(scene, mats, tag, sz, tilt, f"{OUT}/{tag}-game-z{sz}{'-tilt' if tilt else ''}.png")
        scene.render.resolution_x = scene.render.resolution_y = RES
    Path(f"{OUT}/facts.json").write_text(json.dumps(facts, indent=1), encoding="utf-8")


main()
