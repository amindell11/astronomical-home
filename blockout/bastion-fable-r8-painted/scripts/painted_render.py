"""Bastion props, round 8, step 5: render each prop with its station paint layers, then the vignette.

Each hull mesh shows its flat palette colour, the livery region masks mixed in, then the three masks station_paint
baked, composed the way the tool's own preview does: Shadow and Light from the brush, Ink from hatching and marks.
The stand-in cel ramp and outline sit on top; this is a Blender preview, not the game's drawn shader.

  blender -b --factory-startup --python painted_render.py -- <out dir> <dir with Vanguard + Asteroid blends> <work dir> [tag ...] [vignette]
"""
from pathlib import Path

_p8me = Path(__file__).resolve()
_r6_path = _p8me.parents[2] / "bastion-fable-r6-wear" / "scripts" / "bastion_fable_r6.py"
_r6_text = _r6_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r6_path)
exec(compile(_r6_text, str(_r6_path), "exec"), globals())
__file__ = str(_p8me)

WORK, TAGS = Path(WANT[0]), [t for t in WANT[1:] if t != "vignette"]
PAL = json.loads((_p8me.parents[1] / "bastion-prop-palette.json").read_text())
COLOUR = {r["station_key"]: r["colour"] for r in PAL["regions"]}
_sets = {}


def mask(path):
    if not path.is_file():
        if "no mask" not in bpy.data.images:
            bpy.data.images.new("no mask", 4, 4).generated_color = (0, 0, 0, 1)
        return bpy.data.images["no mask"]
    im = bpy.data.images.load(str(path), check_existing=True)
    im.colorspace_settings.name = "Non-Color"
    return im


def layered(tag, key, images):
    m = bpy.data.materials.new(f"{tag} {key}")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "PaintUV"

    def sample(name):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = images[name]
        nt.links.new(uv.outputs[0], tex.inputs[0])
        return tex.outputs["Color"]

    def mix(fac, a, b, scale=None, kind="MIX"):
        node = nt.nodes.new("ShaderNodeMix")
        node.data_type, node.blend_type, node.clamp_result = "RGBA", kind, True
        sa, sb = colour_sockets(node.inputs)[:2]
        for sock, val in ((sa, a), (sb, b)):
            if isinstance(val, tuple):
                sock.default_value = val
            else:
                nt.links.new(val, sock)
        if isinstance(fac, float):
            node.inputs[0].default_value = fac
        else:
            if scale is not None:
                mul = nt.nodes.new("ShaderNodeMath")
                mul.operation = "MULTIPLY"
                mul.inputs[1].default_value = scale
                nt.links.new(fac, mul.inputs[0])
                fac = mul.outputs[0]
            nt.links.new(fac, node.inputs[0])
        return colour_sockets(node.outputs)[0]

    brush = PAL["brush"]
    base = mix(sample("bone"), srgb(COLOUR[key]), srgb(PAL["livery"]["bone"]))
    base = mix(sample("red"), base, srgb(PAL["livery"]["red"]))
    shaded = mix(sample("Shadow"), base, (0, 0, 0, 1), scale=brush)
    lit = mix(sample("Light"), shaded, mix(1.0, base, base, kind="ADD"), scale=brush)
    _cel_from(m, mix(sample("Ink"), lit, srgb(PAL["ink"])))
    return m


def load_prop(tag, scene):
    """Append a painted prop and return its root. Materials are made once per prop."""
    before = set(bpy.data.objects)
    with bpy.data.libraries.load(str(WORK / tag / "ink" / f"{tag}.blend")) as (src, dst):
        dst.objects = list(src.objects)
    fresh = [o for o in bpy.data.objects if o not in before]
    for ob in fresh:
        if ob.type in ("CAMERA", "LIGHT") or "set" in ob:
            bpy.data.objects.remove(ob, do_unlink=True)
        else:
            scene.collection.objects.link(ob)
    fresh = [o for o in bpy.data.objects if o not in before]
    root = next(o for o in fresh if o.type == "EMPTY" and o.parent is None)
    root.rotation_mode = "QUATERNION"
    if tag not in _sets:
        layers = WORK / tag
        images = {"Shadow": mask(layers / "ink/layers/Shadow.png"), "Light": mask(layers / "ink/layers/Light.png"),
                  "Ink": mask(layers / "ink/layers/Ink.png"), "bone": mask(layers / "bone/layers/Ink.png"),
                  "red": mask(layers / "red/layers/Ink.png")}
        _sets[tag] = {key: layered(tag, key, images) for key in COLOUR}
    for ob in fresh:
        if ob.type == "MESH" and ob.get("key") in _sets[tag]:
            ob.data.materials[0] = _sets[tag][ob["key"]]
    return root


def kit(scene, build_fn, name):
    a = Builder(1.0)
    build_fn(a)
    root, _ = a.finish(name, MATS, scene)
    bind_paints(a, root)
    return a, root


def vignette(scene, path):
    """Concept scene p8 with the painted props; the round 2 gun buoy and dock, tanks and feed conduit are plain kit."""
    global INK
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = 1536, 1024
    scene.camera.data.ortho_scale = 50
    v = Builder(1.0)
    rocks = Rocks()
    spot = lambda x, y, z=0.0, turn=0.0, tip=(0, 0): T(x, y, z) @ R("Z", turn) @ R("X", tip[0]) @ R("Y", tip[1])
    for fn, m in ((turret_float, spot(5, 5, 0, -20, (-8, 6))), (garrison_dock_float, spot(14, -9, -1.0, 160, (6, 8))),
                  (fuel_tanks, spot(20.5, -3.5, -0.5, 60, (20, 10))), (fuel_tanks, spot(21, -14, -1.5, 15, (-15, 25)))):
        with v.push(m):
            fn(v, None)
    conduit(v, "Feed", [(16.2, 13.0, 1.6), (13.0, 10.5, -1.0), (10.5, 8.5, -1.6), (8.3, 6.8, -1.9)])
    for shape, x, y, z, size in (("Asteroid5", -22, -3, -7, 8), ("Asteroid3", 22, 22, -7, 7), ("Asteroid9", 9, -24, -8, 9),
                                 ("Asteroid8", -3, 24, -6, 4), ("Asteroid2", -23, 24, -8, 5), ("Asteroid7", 23, -24, -6, 5)):
        rocks.add(v, shape, (x, y, z), size, (x * 7 % 60, y * 5 % 60, x * y % 180))
    INK = 0.08
    root, _ = v.finish("Vignette", MATS, scene)
    rocks.make(root, MATS, scene)
    INK = STATION_INK
    root.rotation_mode = "QUATERNION"
    bind_paints(v, root)
    placed = {"generator": [spot(18, 14, 2.0, 30, (12, -10))],
              "half-slab": [spot(2, -14, 0.5, 18, (-30, 8)), spot(-6, 8, -0.5, -25, (-20, -12))],
              "relay": [spot(7, 19, 1.0, 10, (-35, 10))], "clan-standard": [spot(-21, 12, 1.0, -10, (-40, -8))],
              "buoy-a": [spot(x - 1.4, y + 2.4, 0.4 * i, 40 * i, (-20, 12)) for i, (x, y) in enumerate(((-19, -13), (-12.5, -9), (-6, -5)))],
              "buoy-b": [spot(x + 1.4, y - 2.4, -0.3 * i, 70 * i, (-25, -10)) for i, (x, y) in enumerate(((-19, -13), (-12.5, -9), (-6, -5)))],
              "caltrops": [T(-12, 18, 0.5) @ R("Z", 30) @ R("X", -20), T(-6, -21, -0.5) @ R("Z", 200) @ R("X", 25) @ Matrix.Scale(0.9, 4)]}
    for tag, spots in placed.items():
        for m in spots:
            prop = load_prop(tag, scene)
            prop.rotation_mode = "XYZ"
            prop.parent = root
            prop.matrix_basis = m
    sh = ship(scene, (0.8, -12.2, 1.2), heading=-70)
    sh.parent = root
    root.rotation_quaternion = Quaternion((1, 0, 0), radians(-50))
    aim_sun(SUN_CONCEPT)
    render(scene, path)


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    MATS.update(materials())
    for key in ("shield", "beam", "hot", "lamp"):
        MATS[key] = glow(key, GLOW[key])
    for tag in TAGS or list(PIECES):
        clear_scene()
        root = load_prop(tag, scene)
        spec = SPEC[tag]
        hero = (Quaternion((0, 1, 0), radians(spec["turn"])) @ Quaternion((1, 0, 0), radians(spec["tilt"]))
                @ Quaternion((0, 0, 1), radians(spec["yaw"])))
        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = hero
        centre(root)
        render(scene, f"{OUT}/{tag}-hero.png")
        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = PIECES[tag][1]
        for label, q in (("top", Quaternion()), ("underside", Quaternion((1, 0, 0), math.pi)), ("placed", GAME_TILT)):
            root.rotation_quaternion = q
            centre(root)
            render(scene, f"{OUT}/{tag}-{label}.png")
        scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
        root.rotation_quaternion = GAME_TILT
        root.location = (-9.0, 0, 0)
        kit(scene, lambda a: a.stack.append(T(9.0, 0, 0) @ R("Z", 30) @ R("X", -25)) or turret_float(a, None), "Gun buoy")
        ship(scene, (0, -3.0, 6.0), heading=-35)
        for size in (25, 15):
            scene.camera.data.ortho_scale = 2 * size * GAME_W / GAME_H
            render(scene, f"{OUT}/{tag}-game-z{size}.png")
        print("RENDERED", tag)
    if not TAGS or "vignette" in WANT:
        vignette(scene, f"{OUT}/vignette.png")
        print("RENDERED vignette")


main()
