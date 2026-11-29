"""Paint pilot, step 5: render the generator with the station paint layers, the way the drawn shader composes them.

Flat palette colour per hull key, a region mask for the livery (chevrons and tally marks in bone), then the three
masks station_paint baked: Shadow and Light from the brush tile, Ink from the hatching and the mark meshes.
Two looks share everything but the Ink mask: "clean" (hatching and patch bolts) and "worn" (plus scorches, pocks
and worn plate edges).

  blender -b --factory-startup --python pilot_render.py -- <out dir> <dir with Vanguard + Asteroid blends> <pilot dir>
"""
from pathlib import Path

_pilot = Path(__file__).resolve()
_r6_path = _pilot.parents[2] / "bastion-fable-r6-wear" / "scripts" / "bastion_fable_r6.py"
_r6_text = _r6_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r6_path)
exec(compile(_r6_text, str(_r6_path), "exec"), globals())
__file__ = str(_pilot)

PILOT = Path(WANT[0])
SETTINGS = json.loads((PILOT / "outpost-colour.json").read_text())
REGION_COLOUR = PALETTE["ivory"]


def mask(path):
    im = bpy.data.images.load(str(path), check_existing=False)
    im.colorspace_settings.name = "Non-Color"
    return im


def layered(key, images):
    """The drawn shader's paint-layer albedo for one hull colour, under the station cel ramp."""
    m = bpy.data.materials.new(f"paint layers {key}")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "PaintUV"

    def sample(name):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image, tex.name = images[name], f"mask {name}"
        nt.links.new(uv.outputs[0], tex.inputs[0])
        return tex.outputs["Color"]

    def mix(kind, fac, a, b, scale=None):
        node = nt.nodes.new("ShaderNodeMix")
        node.data_type, node.blend_type = "RGBA", kind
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

    brush = SETTINGS["brush"]
    base = mix("MIX", sample("Region"), srgb(SETTINGS["hull"][key]), srgb(REGION_COLOUR))
    shaded = mix("MIX", sample("Shadow"), base, (0, 0, 0, 1), scale=brush)
    lifted = nt.nodes.new("ShaderNodeMix")
    lifted.data_type, lifted.blend_type, lifted.clamp_result = "RGBA", "ADD", True
    lifted.inputs[0].default_value = 1.0
    la, lb = colour_sockets(lifted.inputs)[:2]
    nt.links.new(base, la)
    nt.links.new(base, lb)
    lit = mix("MIX", sample("Light"), shaded, colour_sockets(lifted.outputs)[0], scale=brush)
    inked = mix("MIX", sample("Ink"), lit, srgb(SETTINGS["ink"]))
    _cel_from(m, inked)
    return m


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    MATS.update(materials())
    for key in ("shield", "beam", "hot", "lamp"):
        MATS[key] = glow(key, GLOW[key])
    before = set(bpy.data.objects)
    with bpy.data.libraries.load(str(PILOT / "worn" / "generator.blend")) as (src, dst):
        dst.objects = list(src.objects)
    for ob in [o for o in bpy.data.objects if o not in before]:
        if ob.type in ("CAMERA", "LIGHT") or "set" in ob:
            bpy.data.objects.remove(ob, do_unlink=True)
        else:
            scene.collection.objects.link(ob)
    root = next(o for o in scene.objects if o.type == "EMPTY" and o.parent is None)
    root.rotation_mode = "QUATERNION"
    images = {"Shadow": mask(PILOT / "worn/layers/Shadow.png"), "Light": mask(PILOT / "worn/layers/Light.png"),
              "Region": mask(PILOT / "region/layers/Ink.png"), "Ink": mask(PILOT / "clean/layers/Ink.png")}
    inks = {"clean": images["Ink"], "worn": mask(PILOT / "worn/layers/Ink.png")}
    mats = {key: layered(key, images) for key in SETTINGS["hull"]}
    for ob in root.children_recursive:
        if ob.type == "MESH" and ob.get("key") in mats:
            ob.data.materials[0] = mats[ob["key"]]

    def look(name):
        for m in mats.values():
            m.node_tree.nodes["mask Ink"].image = inks[name]

    spec = SPEC["generator"]
    hero = (Quaternion((0, 1, 0), radians(spec["turn"])) @ Quaternion((1, 0, 0), radians(spec["tilt"]))
            @ Quaternion((0, 0, 1), radians(spec["yaw"])))
    for name in inks:
        look(name)
        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = hero
        centre(root)
        render(scene, f"{OUT}/generator-{name}-hero.png")
        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = PIECES["generator"][1]
        for label, q in (("top", Quaternion()), ("placed", GAME_TILT)):
            root.rotation_quaternion = q
            centre(root)
            render(scene, f"{OUT}/generator-{name}-{label}.png")
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    scene.camera.data.ortho_scale = 2 * 25 * GAME_W / GAME_H
    root.rotation_quaternion = GAME_TILT
    root.location = (-9.0, 0, 0)
    a = Builder(1.0)
    with a.push(T(9.0, 0, 0) @ R("Z", 30) @ R("X", -25)):
        turret_float(a, None)
    a.finish("Gun buoy (scale reference)", MATS, scene)
    ship(scene, (0, -3.0, 6.0), heading=-35)
    for name in inks:
        look(name)
        render(scene, f"{OUT}/generator-{name}-game-z25.png")
    print("PILOT RENDERED")


main()
