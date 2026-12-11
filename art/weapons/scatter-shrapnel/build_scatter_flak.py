"""Build the ScatterFlak FBX, packed Blender source and DrawnPaint maps with Blender 5.1.
Append -- --preview-dir PATH to render the turnaround and three transparent thumbnails.
"""

import argparse
import json
import math
import struct
import sys
import zlib
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

SOURCE = Path(__file__).resolve().parent
UNITY = SOURCE.parents[2] / "src/Asteroids3D/Assets/Visuals/Gameplay/ScatterFlak"
PARAMS = json.loads((SOURCE / "material_params.json").read_text())
SIZE = 1024
PAD = 8


class Fragment:
    def __init__(self):
        self.points = []
        self.faces = []
        self.hot_vertices = set()

    def vertex(self, point):
        self.points.append(np.asarray(point, dtype=float))
        return len(self.points) - 1

    def join(self, bottom, top):
        sides = []
        for i, a in enumerate(bottom):
            j = (i + 1) % len(bottom)
            side = (a, bottom[j], top[j], top[i])
            self.faces.append(side)
            sides.append(side)
        return sides

    def cap(self, ring, point):
        end = self.vertex(point)
        for i, a in enumerate(ring):
            self.faces.append((a, ring[(i + 1) % len(ring)], end))
        return end

    def spur(self, face, vector, crook):
        self.faces.remove(face)
        root = np.array([self.points[i] for i in face])
        center = root.mean(axis=0)
        direction = np.asarray(vector)
        shoulder = [self.vertex(center + (p - center) * scale + direction * reach)
                    for p, scale, reach in zip(root, (.69, .83, .46, .65), (.28, .36, .53, .32))]
        self.join(face, shoulder)
        tip = self.cap(shoulder, center + direction + crook)
        self.hot_vertices.update((shoulder[1], tip))

    def finish(self, name, size, crater_floor=()):
        points = np.array(self.points)
        points = (points - (points.min(0) + points.max(0)) / 2) * size / np.ptp(points, axis=0)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(points.tolist(), [], self.faces)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY")
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        if bm.calc_volume(signed=True) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        if not all(e.is_manifold and e.is_contiguous for e in bm.edges):
            raise ValueError(f"{name} needs a closed, outward-wound shell")
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        print(name, len(mesh.polygons), "triangles", tuple(size))
        return obj, self.hot_vertices, crater_floor


def folded_section(fragment, left, right, z, gauge, twist, ridge, slip):
    left, right = np.array(left), np.array(right)
    # A peeled lip, a displaced crown and a crushed underside meet at different widths.
    section = [(0, .12), (.18, .53), (ridge, 1), (.82, .49), (1, .04),
               (.84, -.36), (ridge + .09, -.71), (.12, -.34)]
    ids = []
    for t, h in section:
        xy = left * (1 - t) + right * t + np.array(slip) * h
        ids.append(fragment.vertex((*xy, z + gauge * h + twist * (t - .5))))
    return ids


def razor():
    f = Fragment()
    # The x coordinate of the torn lip doubles back at the long teeth.
    stations = [
        (-.258, -.223, .032, -.042, .005, .022, -.018),
        (-.247, -.190, .081, -.069, .011, .028, -.028),
        (-.148, -.153, .024, -.050, .020, .025, -.048),
        (-.180, -.114, .112, -.062, .026, .028, -.039),
        (-.080, -.084, .036, -.065, .030, .026, -.022),
        (-.133, -.050, .140, -.066, .024, .032, -.008),
        (-.019, -.018, .028, -.088, .007, .025, .017),
        (-.041,  .024, .099, -.072, -.004, .024, .039),
        ( .049,  .057, .018, -.064, -.018, .019, .055),
        ( .049,  .092, .041, -.054, -.026, .014, .062),
        ( .131,  .141, .004, -.042, -.030, .011, .039),
        ( .196,  .195, -.008, -.026, -.015, .006, .019),
    ]
    rings = []
    for i, (lx, rx, ly, ry, z, gauge, twist) in enumerate(stations):
        ring = folded_section(f, (lx, ly), (rx, ry), z, gauge, twist,
                              .52 + .10 * math.sin(i * .64), (.006 * math.cos(i), .003))
        if rings:
            f.join(rings[-1], ring)
        rings.append(ring)
    f.cap(rings[0], (-.290, -.016, .016))
    end = f.cap(rings[-1], (.271, -.049, .011))
    f.hot_vertices.update((rings[3][0], rings[5][0], rings[5][1], rings[7][0], rings[-1][2], end))
    return f.finish("FlakChunkA", (.52, .22, .11))


def hook():
    f = Fragment()
    # Each crosscut is placed across the bend, including the compressed inside corner.
    cuts = [
        ((-.161, .041), (-.183, .019), -.009, .011, -.036),
        ((-.137, .053), (-.150, -.013), .010, .024, -.058),
        ((-.111, .025), (-.149, -.027), .021, .031, -.052),
        ((-.058, .020), (-.110, -.071), -.008, .036, -.055),
        ((-.023, -.004), (-.052, -.119), -.030, .035, -.040),
        (( .016, -.017), ( .041, -.143), -.041, .046, -.003),
        (( .047, -.001), ( .120, -.103), -.015, .034, .054),
        (( .073,  .031), ( .150, -.014), .018, .029, .060),
        (( .088,  .069), ( .153,  .080), .041, .019, .037),
        (( .076,  .104), ( .130,  .124), .049, .011, .020),
        (( .054,  .142), ( .078,  .153), .050, .006, .014),
    ]
    rings, bands = [], []
    for i, (left, right, z, gauge, twist) in enumerate(cuts):
        ring = folded_section(f, left, right, z, gauge, twist, .44 + .08 * math.sin(i),
                              (.003, .007 * math.cos(i * .7)))
        if rings:
            bands.append(f.join(rings[-1], ring))
        rings.append(ring)
    tail = f.cap(rings[0], (-.193, .050, -.025))
    end = f.cap(rings[-1], (-.004, .162, .028))
    f.hot_vertices.update((tail, rings[0][0], rings[-1][2], end))
    f.spur(bands[2][4], (-.048, -.034, -.014), (-.032, .008, .012))
    f.spur(bands[5][4], (.035, -.060, .016), (.043, -.014, .029))
    f.spur(bands[7][4], (.068, -.012, -.006), (.018, .018, .004))
    return f.finish("FlakChunkB", (.45, .34, .16))


def slag():
    f = Fragment()
    # A shelf survives on one side of the impact; the floor breaks through on the other.
    rim = np.array([(.112,.018), (.089,.057), (.063,.086), (.024,.078), (-.018,.100),
                    (-.052,.067), (-.102,.062), (-.093,.021), (-.125,-.012),
                    (-.076,-.047), (-.050,-.091), (-.006,-.078), (.043,-.094),
                    (.069,-.054), (.112,-.046)])
    rng = np.random.default_rng(791)
    phases = np.arctan2(rim[:, 1], rim[:, 0])
    height = np.array([.051,.069,.057,.092,.078,.099,.047,.062,.031,.046,.060,.034,.014,.038,.045])
    def ring(xy, z):
        return [f.vertex((*p, h)) for p, h in zip(xy, z)]
    sole = ring(.65 * rim + [-.013,-.005], -.074 + rng.uniform(-.020,.014,len(rim)))
    lower = ring(.95 * rim + rng.uniform(-.013,.013,rim.shape),
                 -.039 + .021*np.sin(phases + .7) + rng.uniform(-.012,.011,len(rim)))
    lip = ring(rim, height)
    ledge = ring(rim * rng.uniform(.55,.73,(len(rim),1)) + [.011,-.004],
                 height - rng.uniform(.005,.021,len(rim)))
    floor = ring(rim * rng.uniform(.22,.43,(len(rim),1)) + [.021,-.011],
                 -.005 + .021 * np.sin(phases-.65) + rng.uniform(-.009,.009,len(rim)))
    f.cap(sole, (-.018, .010, -.101))
    f.join(sole, lower)
    side = f.join(lower, lip)
    f.join(lip, ledge)
    f.join(ledge, floor)
    basin = f.cap(floor, (.022,-.015,-.022))
    f.spur(side[7], (-.061, .024, .062), (-.019, .028, .019))
    f.spur(side[1], (.055, .069, .047), (.035, .009, .016))
    f.hot_vertices.update((lip[3], ledge[3], lip[5], lip[10], lip[11]))
    return f.finish("FlakChunkC", (.36, .28, .24), set(floor) | {basin})


PALETTE = np.array([(108, 116, 130), (123, 132, 148), (70, 75, 86),
                    (179, 109, 69), (201, 130, 86), (158, 168, 184)], np.uint8)


def unwrap(objects):
    for obj in objects:
        bpy.ops.object.select_all(action="DESELECT")
        obj.data.uv_layers.new(name="PaintUV")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        # The hull shard folds back between its teeth and needs a tighter projection angle.
        angle = 35 if obj.name == "FlakChunkA" else 58
        bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=0)
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(shape_method="AABB", margin_method="FRACTION", margin=PAD / SIZE)
    bpy.ops.object.mode_set(mode="OBJECT")


def edge_profile(points, start, end):
    side = end - start
    along = np.clip((points - start) @ side / (side @ side), 0, 1)
    distance = np.linalg.norm((points - start) - along[:, None] * side, axis=1)
    return along, distance


def paint_face(name, face, vertices, weights, adjacent, hot_vertices, floor):
    normal = np.array(face.normal)
    points = weights @ vertices
    x, y = points[:, :2].T
    facing = normal @ [-.44, .56, .70]
    # The bands follow each parent hull's paint direction across the broken mesh.
    if name == "FlakChunkA":
        across = x + .40 * y
        copper = ((across > -.120) & (across < -.074)) | ((across > -.067) & (across < -.057))
        copper |= face.center.x < -.15 and face.center.y > .032
        rivets = ((-.138, -.023), (-.132, .018))
        scratches = (((.020, -.038), (.063, -.026)),)
    elif name == "FlakChunkB":
        across = x - .55 * y
        copper = (across < -.139) | ((across > -.047) & (across < -.017))
        rivets = ((.031, -.077), (.057, -.061))
        scratches = (((.108, .049), (.124, .078)),)
    else:
        shelf = face.center.x + .4 * face.center.y < -.10 and normal[2] > .1
        wall = face.center.x > .105 and normal[2] < .45
        copper = np.full(len(x), (shelf or wall) and not floor)
        rivets = ((-.084, .033), (-.068, .062))
        scratches = (((-.029, -.065), (-.011, -.084)),)

    iron = floor or facing < (-.49 if name == "FlakChunkC" else -.58)
    steel = normal[2] > .40 and facing > (.67 if name == "FlakChunkC" else .77)
    tone = 2 if iron else 5 if steel else int(facing > .42)
    pigment = np.full(len(x), tone, np.uint8)
    pigment[copper] = 4 if facing > .48 else 3

    shadow = np.full(len(x), 165 if floor else 111 if iron else 53 if facing < .1 else 14, np.uint8)
    ink = np.zeros(len(x), np.uint8)
    light = np.zeros(len(x), np.uint8)
    for i, key in enumerate(face.edge_keys):
        neighbor = adjacent[key][0] if adjacent[key][1].index == face.index else adjacent[key][1]
        bend = normal @ np.array(neighbor.normal)
        if bend > .82:
            continue
        start, end = vertices[i], vertices[(i + 1) % 3]
        along, distance = edge_profile(points, start, end)
        taper = 1 - np.abs(2 * along - 1)
        width = (.0011 + .0029 * taper) * (1.20 if bend < .15 else .80)
        ink[distance < width] = 226 if bend < .45 else 166
        if facing > np.array(neighbor.normal) @ [-.44, .56, .70] and facing > -.18:
            rim = (distance >= width) & (distance < width + .0030 * taper)
            light[rim] = 156 if bend < .55 else 102

    if normal[2] > .30 and not floor:
        for center in rivets:
            dx, dy = x - center[0], y - center[1]
            radius = np.hypot(dx, dy)
            ink[radius < .0041] = 230
            light[(radius < .0024) & (dy > -.0006)] = 168
            ink[(radius < .0024) & (dy > -.0006)] = 0
        for start, end in scratches:
            along, distance = edge_profile(points[:, :2], np.array(start), np.array(end))
            nib = .0018 * (1 - np.abs(2 * along - 1))
            ink[distance < nib] = 206
            light[(distance >= nib) & (distance < 1.7 * nib) & (along < .72)] = 134

    # Barycentric clipping gives each selected tip a straight, tapered cut face.
    heat = weights @ [float(v in hot_vertices) for v in face.vertices]
    return pigment, ink, light, shadow, heat


def bake(parts):
    unwrap([obj for obj, _, _ in parts])
    resolution = 2 * SIZE
    atlas = np.zeros((resolution, resolution, 7), np.uint8)
    occupied = np.zeros((resolution, resolution), bool)
    for obj, hot_vertices, crater_floor in parts:
        mesh = obj.data
        uv = mesh.uv_layers.active.data
        adjacent = {}
        for face in mesh.polygons:
            for edge in face.edge_keys:
                adjacent.setdefault(edge, []).append(face)
        heat_tiles = []
        for face in mesh.polygons:
            corners = np.array([uv[i].uv for i in face.loop_indices]) * resolution
            lo = np.floor(corners.min(axis=0)).astype(int)
            hi = np.ceil(corners.max(axis=0)).astype(int)
            yy, xx = np.mgrid[lo[1]:hi[1], lo[0]:hi[0]]
            offset = np.stack((xx + .5, yy + .5), axis=-1) - corners[0]
            local = offset @ np.linalg.inv(corners[1:] - corners[0])
            weights = np.dstack((1 - local.sum(axis=-1), local))
            mask = np.all(weights >= 0, axis=-1)
            yy, xx = yy[mask], xx[mask]
            vertices = np.array([mesh.vertices[i].co for i in face.vertices])
            pigment, ink, light, shadow, heat = paint_face(
                obj.name, face, vertices, weights[mask], adjacent, hot_vertices,
                all(v in crater_floor for v in face.vertices))
            atlas[yy, xx, :3] = PALETTE[pigment]
            atlas[yy, xx, 3:6] = np.column_stack((ink, light, shadow))
            occupied[yy, xx] = True
            if len(heat):
                heat_tiles.append((yy, xx, heat, face.area / len(heat)))

        scores = np.concatenate([score for _, _, score, _ in heat_tiles])
        areas = np.concatenate([np.full(len(score), area) for _, _, score, area in heat_tiles])
        order = np.argsort(scores)
        cumulative = np.cumsum(areas[order])
        threshold = scores[order[np.searchsorted(cumulative, .945 * cumulative[-1])]]
        for yy, xx, score, _ in heat_tiles:
            atlas[yy[score > threshold], xx[score > threshold], 6] = 196
        print(obj.name, f"{areas[scores > threshold].sum()/areas.sum():.1%} hot surface")

    # Average covered subsamples, then extend their color into the mipmap gutters.
    count = occupied.reshape(SIZE, 2, SIZE, 2).sum(axis=(1, 3))
    pixels = atlas.reshape(SIZE, 2, SIZE, 2, 7).sum(axis=(1, 3))
    pixels = np.rint(pixels / np.maximum(1, count)[..., None]).astype(np.uint8)
    covered = count > 0
    for _ in range(PAD):
        previous = covered.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            source = np.roll(previous, (dy, dx), axis=(0, 1))
            if dy:
                source[0 if dy > 0 else -1, :] = False
            if dx:
                source[:, 0 if dx > 0 else -1] = False
            y, x = np.nonzero(source & ~covered)
            pixels[y, x] = pixels[y-dy, x-dx]
            covered[y, x] = True
    for name, tile in zip(("Finish", "Ink", "Light", "Shadow", "Emission"),
                          (pixels[:, :, :3], *pixels[:, :, 3:].transpose(2, 0, 1))):
        write_png(UNITY / (name + ".png"), tile)


def write_png(path, pixels):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", SIZE, SIZE, 8, 2 if pixels.ndim == 3 else 0, 0, 0, 0)
    rows = b"".join(b"\x00" + row.tobytes() for row in pixels[::-1])
    path.write_bytes(
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", header)
        + chunk(b"IDAT", zlib.compress(rows, 9))
        + chunk(b"IEND", b"")
    )


def paint_material(objects):
    mat = bpy.data.materials.new("ScatterFlak")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    colors, floats = PARAMS["colorsLinear"], PARAMS["floats"]

    def node(kind, name, x, y):
        item = nodes.new(kind)
        item.name = item.label = name
        item.location = (x, y)
        return item

    def connect(value, socket):
        if isinstance(value, bpy.types.NodeSocket):
            links.new(value, socket)
        else:
            socket.default_value = value

    def mix(label, factor, first, second, x, y, mode="MIX"):
        item = node("ShaderNodeMixRGB", label, x, y)
        item.blend_type = mode
        for value, socket in zip((factor, first, second), item.inputs):
            connect(value, socket)
        return item.outputs[0]

    textures = {}
    for i, (slot, tex) in enumerate(PARAMS["textures"].items()):
        image = bpy.data.images.load(str(UNITY / tex["file"]))
        image.colorspace_settings.name = "sRGB" if tex["sRGB"] else "Non-Color"
        image.pack()
        image.filepath = "//../../../" + (UNITY / tex["file"]).relative_to(SOURCE.parents[2]).as_posix()
        item = node("ShaderNodeTexImage", slot, -950, 400 - 270 * i)
        item.image = image
        item.extension = "EXTEND"
        textures[slot] = item.outputs["Color"]
    pigment = textures["_BaseMap"]
    for i, (mask, tint) in enumerate(
        (("Shadow", (0, 0, 0, 1)), ("Light", colors["_PaintLightColor"]), ("Ink", colors["_PaintInkColor"]))
    ):
        prefix = "_Paint" + mask
        gain = node("ShaderNodeMath", mask + " coverage", -610, 260 - 160 * i)
        gain.operation = "MULTIPLY"
        connect(textures[prefix + "Map"], gain.inputs[0])
        connect(floats[prefix + "Strength"], gain.inputs[1])
        pigment = mix(mask, gain.outputs[0], pigment, tint, -370 + 190 * i, 390)
    geom = node("ShaderNodeNewGeometry", "Surface normal", -620, -600)
    key = node("ShaderNodeVectorMath", "Upper left key", -420, -600)
    key.operation = "DOT_PRODUCT"
    connect(geom.outputs["Normal"], key.inputs[0])
    connect(Vector((-0.46, 0.60, 0.66)).normalized(), key.inputs[1])
    cel = node("ShaderNodeMapRange", "Cel plane", -205, -610)
    cel.interpolation_type = "SMOOTHSTEP"
    connect(key.outputs["Value"], cel.inputs[0])
    for i, sign in ((1, -1), (2, 1)):
        cel.inputs[i].default_value = floats["_ShadowThreshold"] + sign * floats["_ShadowSoftness"]
    shade = mix("Cel tint", cel.outputs[0], colors["_ShadowColor"], (1, 1, 1, 1), 0, -350)
    reflected = mix("Lit pigment", 1, pigment, shade, 210, 390, "MULTIPLY")
    hot = mix("Sheared edge", 1, textures["_EmissionMap"], colors["_EmissionColor"], 210, -140, "MULTIPLY")
    result = mix("Add edge glint", floats["_EmissionStrength"], reflected, hot, 410, 390, "ADD")
    shader = node("ShaderNodeEmission", "Drawn paint", 620, 390)
    connect(result, shader.inputs[0])
    output = node("ShaderNodeOutputMaterial", "Material output", 805, 390)
    connect(shader.outputs[0], output.inputs[0])
    nodes.active = nodes["_BaseMap"]
    for obj in objects:
        obj.data.materials.clear()
        obj.data.materials.append(mat)


def view_rotation(eye, roll=0):
    view = Vector(eye).to_track_quat("Z", "Y").to_matrix()
    return Matrix.Rotation(math.radians(roll), 3, "Z") @ view.transposed()


def arrange_source(objects):
    # Collection instances provide an exploded view while the three source meshes retain identity transforms.
    lineup = bpy.data.collections.new("Turntable lineup")
    bpy.context.scene.collection.children.link(lineup)
    for i, obj in enumerate(objects):
        collection = bpy.data.collections.new(obj.name + " source")
        for parent in list(obj.users_collection):
            parent.objects.unlink(obj)
        collection.objects.link(obj)
        instance = bpy.data.objects.new(obj.name + " view", None)
        instance.instance_type = "COLLECTION"
        instance.instance_collection = collection
        instance.empty_display_size = 0.02
        instance.location.x = (i - 1) * 0.52
        instance.rotation_euler = view_rotation((0.46, -1.12, 1.68), (-13, -5, 15)[i]).to_euler()
        lineup.objects.link(instance)
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            view = area.spaces.active
            view.region_3d.view_rotation = Matrix.Identity(3).to_quaternion()
            view.region_3d.view_perspective = "ORTHO"
            view.region_3d.view_distance = 2.1
            view.overlay.show_overlays = False
            view.shading.type = "MATERIAL"
    return lineup


def linear_color(rgb):
    return tuple(((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / (255 * 12.92) for c in rgb) + (1,)


def previews(objects, lineup, directory):
    directory.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.collection.children.unlink(lineup)
    camera = bpy.data.cameras.new("Ortho")
    camera.type = "ORTHO"
    lens = bpy.data.objects.new("Ortho", camera)
    scene.collection.objects.link(lens)
    lens.location = (0, 0, 3)
    scene.camera = lens
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 8
    scene.cycles.use_denoising = False
    scene.world = bpy.data.worlds.new("Navy")
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = linear_color((11, 15, 30))
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.resolution_percentage = 100
    scene.render.dither_intensity = 0
    scene.render.use_freestyle = True
    scene.render.line_thickness_mode = "ABSOLUTE"
    lines = bpy.context.view_layer.freestyle_settings.linesets[0]
    lines.linestyle = bpy.data.linestyles.new("Fragment outline")
    lines.linestyle.color = linear_color((32, 29, 33))[:3]
    lines.select_crease = False
    lines.select_border = False
    group = bpy.data.collections.new("Preview fragments")
    scene.collection.children.link(group)
    lines.select_by_collection = True
    lines.collection = group

    def copy_view(obj, position, rotation):
        copy = bpy.data.objects.new(obj.name + " render", obj.data)
        group.objects.link(copy)
        copy.location = position
        copy.rotation_euler = rotation.to_euler()
        return copy

    def render(filename, w, h, span):
        scene.render.resolution_x, scene.render.resolution_y = w, h
        camera.ortho_scale = span
        scene.render.filepath = str(directory / filename)
        bpy.ops.render.render(write_still=True)

    rolls = (-13, -5, 15)
    views = [view_rotation((0, 0, 1)), view_rotation((0, -1, 0)), view_rotation((0.46, -1.12, 1.68))]
    scene.render.film_transparent = True
    lines.linestyle.thickness = 0.65
    for i, obj in enumerate(objects):
        rotation = Matrix.Rotation(math.radians(rolls[i]), 3, "Z") @ views[2]
        copy = copy_view(obj, (0, 0, 0), rotation)
        render("flak_chunk_" + chr(97 + i) + ".png", 128, 128, (0.56, 0.49, 0.41)[i])
        bpy.data.objects.remove(copy, do_unlink=True)
    scene.render.film_transparent = False
    lines.linestyle.thickness = 1.1
    text_mat = bpy.data.materials.new("Lettering")
    shader = text_mat.node_tree.nodes.new("ShaderNodeEmission")
    shader.inputs[0].default_value = linear_color((184, 191, 205))
    text_mat.node_tree.links.new(shader.outputs[0], text_mat.node_tree.nodes["Material Output"].inputs[0])

    def label(body, x, y, size, align):
        curve = bpy.data.curves.new(body, "FONT")
        curve.body, curve.size, curve.align_x = body, size, align
        caption = bpy.data.objects.new(body, curve)
        scene.collection.objects.link(caption)
        caption.location = (x, y, 0)
        curve.materials.append(text_mat)

    columns = (-0.46, 0.18, 0.82)
    for x, title in zip(columns, ("Top", "Side", "Three-quarter")):
        label(title, x, 0.70, 0.060, "CENTER")
    for i, obj in enumerate(objects):
        y = 0.45 - 0.49 * i
        label(obj.name, -1.10, y + 0.008, 0.044, "LEFT")
        label(("Hull shard", "Torn hook", "Slag & plate")[i], -1.10, y - .040, .032, "LEFT")
        for j, (x, rotation) in enumerate(zip(columns, views)):
            roll = rolls[i] if j == 2 else 0
            copy_view(obj, (x, y, 0), Matrix.Rotation(math.radians(roll), 3, "Z") @ rotation)
    render("flak_turnaround.png", 1500, 1000, 2.34)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--preview-dir", type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = [razor(), hook(), slag()]
    objects = [obj for obj, _, _ in parts]
    bake(parts)
    paint_material(objects)
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(UNITY / "ScatterFlak.fbx"), use_selection=True,
                             object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
    lineup = arrange_source(objects)
    bpy.context.scene.view_settings.view_transform = "Standard"
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / "ScatterFlak.blend"), relative_remap=False)
    if args.preview_dir:
        previews(objects, lineup, args.preview_dir)


if __name__ == "__main__":
    main()
