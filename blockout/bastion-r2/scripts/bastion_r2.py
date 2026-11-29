"""Bastion line pilot, massing round 2: the asteroid turret only, smaller, flat in the play plane, in Bastion red.

Reuses bastion_blockout.py (round 1) for the builder, rocks, ship, armory and game-size frames.

Run: blender -b --factory-startup --python bastion_r2.py -- <outdir> <src dir with .blend copies> [tag ...]
"""
from pathlib import Path

_r1 = (Path(__file__).resolve().parent / "bastion_blockout.py").read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
exec(compile(_r1, "bastion_blockout.py", "exec"), globals())

# Bastion red-hull clay, from the station dress (fd7-dress-colour.json): no brass anywhere.
PALETTE.update({"bone": "#7A2734", "canvas": "#561A26", "slate": "#241F22", "ochre": "#EBCB9E",
                "brick": "#4A1520", "blue": "#B8A07E"})
PALETTE_WIN = "#D7E6FF"
AIMS = (0, 120, 235)


def flat_turret(b, rocks, shape, rot):
    """Gun head on the play plane (z = 0), turning about the camera axis on the `Turret head` pivot."""
    rocks.add(b, shape, (0.5, -0.4, -3.4), 9.0, rot)
    b.begin("Mount")
    box(b, "slate", (0, 0, -0.95), (5.0, 5.0, 1.0), 1.1)
    box(b, "ochre", (0, 0, -0.38), (5.4, 5.4, 0.24), 1.2)
    for a in (45, 135, 225, 315):
        with b.push(R("Z", a)):
            box(b, "win", (2.71, 0, -0.75), (0.04, 0.9, 0.14), 0.01)
    b.begin("Turret head")
    box(b, "bone", (0, 0, 0.05), (3.8, 3.8, 0.9), 0.85)
    box(b, "canvas", (-0.3, 0, 0.64), (2.6, 2.4, 0.3), 0.4)
    xbar(b, "bone", -2.6, -1.4, 0, 0.05, 2.4, 0.8, 0.3)
    xbar(b, "ochre", -2.75, -2.55, 0, 0.05, 1.8, 0.5, 0.1)
    xbar(b, "canvas", 1.5, 2.5, 0, 0.1, 2.2, 0.8, 0.25, taper=0.85, tlen=0.4)
    for d in (-0.55, 0.55):
        xbar(b, "slate", 2.2, 6.2, d, 0.1, 0.42, 0.42, 0.08)
        xbar(b, "ochre", 5.7, 6.4, d, 0.1, 0.62, 0.62, 0.1)
    box(b, "win", (0.9, 0, 0.8), (0.18, 1.2, 0.05), 0.02)
    box(b, "slate", (-1.0, 1.1, 0.95), (0.5, 0.5, 0.4), 0.1)
    box(b, "win", (-1.0, 1.1, 1.2), (0.25, 0.25, 0.1), 0.04)


ROCKS = {"turret-rock-a": ("Asteroid5", (15, -20, 40)), "turret-rock-b": ("Asteroid3", (5, 10, 110)),
         "turret-rock-c": ("Asteroid9", (-10, 25, 300))}
PIECES = {tag: ((lambda s, r: (lambda b, rocks: flat_turret(b, rocks, s, r)))(*spec), 14.0,
                f"ASTEROID TURRET  /  ROCK {tag[-1].upper()} ({spec[0]})",
                "Gun head flat on the play plane, turning about the camera axis; mount sunk into a 9 u asteroid. "
                "Top views at three aims.")
          for tag, spec in ROCKS.items()}


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    mats = materials()
    facts = {}
    for tag in WANT or list(PIECES):
        build, ortho, title, sub = PIECES[tag]
        clear_scene()
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        b, root, tris = build_piece(tag, scene, mats)
        head = bpy.data.objects["Turret head"]
        for aim in AIMS:
            head.rotation_euler = (0, 0, radians(aim))
            root.rotation_quaternion = Quaternion()
            render(scene, f"{OUT}/{tag}-aim{aim}.png")
        head.rotation_euler = (0, 0, radians(AIMS[1]))
        views = VIEWS[1:] + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(2, seed=1832))] + [("tilt", TILT)]
        for label, q in views:
            root.rotation_quaternion = q
            render(scene, f"{OUT}/{tag}-{label}.png")
        root.rotation_quaternion = Quaternion()
        head.rotation_euler = (0, 0, 0)
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        size = b.high - b.low
        facts[tag] = {"title": title, "sub": sub, "size_u": [round(v, 1) for v in size],
                      "size_ship_lengths": round(max(size.x, size.y) / SHIP_LEN, 1), "tris": tris,
                      "head_span_u": 9.0, "gun_plane_z": 0.1,
                      "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        for sz, tilt in ((25, False), (15, True)):
            game_frame(scene, mats, tag, sz, tilt, f"{OUT}/{tag}-game-z{sz}{'-tilt' if tilt else ''}.png")
        scene.render.resolution_x = scene.render.resolution_y = RES
    Path(f"{OUT}/facts.json").write_text(json.dumps(facts, indent=1), encoding="utf-8")


main()
