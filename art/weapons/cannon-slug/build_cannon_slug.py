"""Build Forge Hammer with Blender 5.1: blender -b -P build_cannon_slug.py."""
from collections import Counter
from dataclasses import dataclass
from enum import IntEnum
import json
from math import radians
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import delaunay_2d_cdt


SOURCE = Path(__file__).resolve().parent
UNITY = SOURCE.parents[2] / "src/Asteroids3D/Assets/Visuals/Gameplay/CannonSlug"
SIZE = 1024
WORK_SIZE = SIZE * 2
PADDING = 6
PARAMS = json.loads((SOURCE / "material_params.json").read_text(encoding="utf-8-sig"))
LIGHT_STRENGTH = PARAMS["floats"]["_PaintLightStrength"]
SHADOW_STRENGTH = PARAMS["floats"]["_PaintShadowStrength"]

# Stations use the lengthwise pixel coordinates of the approved top elevation.
PROFILE = [
    (56, .101, .089), (61, .109, .095), (73, .109, .095),
    (78, .152, .129), (83, .162, .138), (108, .162, .138),
    (116, .150, .127), (117, .130, .110), (121, .130, .110),
    (132, .131, .111), (136, .128, .108), (138, .157, .137),
    (144, .166, .143), (345, .288, .217), (508, .288, .217),
    (514, .282, .212), (518, .273, .205), (521, .276, .209),
    (587, .160, .130), (595, .146, .117),
]
K = .43
CORNERS = [(-K,-1), (K,-1), (1,-K), (1,K), (K,1), (-K,1), (-1,K), (-1,-K)]
SURFACES = []


class Region(IntEnum):
    IRON = 0
    ARMOR = 1
    RECESS = 2
    STRIPE = 3
    COLLAR = 4


PALETTE = [(83, 83, 91), (121, 107, 99), (39, 37, 42), (211, 173, 121), (239, 155, 69)]


def ring(z, rx, ry):
    return [Vector((x * rx, y * ry, (z - 325.5) * 1.2 / 539)) for x,y in CORNERS]


def project(points, normal):
    along = Vector((0, 0, 1))
    if abs(normal.z) > .93:
        along = Vector((1, 0, 0))
    along = (along - normal * along.dot(normal)).normalized()
    across = normal.cross(along)
    return np.array([(p.dot(along), p.dot(across)) for p in points])


def surface(boundary, paint, holes=()):
    outline = list(boundary)
    normal = (outline[1] - outline[0]).cross(outline[-1] - outline[0]).normalized()
    points = outline + [p for loop in holes for p in loop]
    if not holes:
        faces = [list(range(len(points)))]
    else:
        coords = [Vector(tuple(p)) for p in project(points, normal)]
        edges, voids, start = [], [], 0
        for loop in [outline, *holes]:
            count = len(loop)
            edges.extend((start+i, start+(i+1)%count) for i in range(count))
            if start:
                voids.append(coords[start:start+count])
            start += count
        vertices, _, triangles, origins, _, _ = delaunay_2d_cdt(coords, edges, [], 1, 1e-8)
        faces = []
        for tri in triangles:
            center = sum((vertices[i] for i in tri), Vector((0,0))) / 3
            if any(all((b-a).cross(center-a) >= -1e-9 for a,b in zip(hole,hole[1:]+hole[:1])) for hole in voids):
                continue
            faces.append([origins[i][0] for i in tri])
    SURFACES.append((points, faces, paint))


def connect(lo, hi, paint):
    for i in range(len(lo)):
        j = (i+1) % len(lo)
        surface([lo[i], lo[j], hi[j], hi[i]], paint)


def outline(s0, s1, z0, z1, cut_s, cut_z):
    return [(s0+cut_s,z0), (s1-cut_s,z0), (s1,z0+cut_z), (s1,z1-cut_z),
            (s1-cut_s,z1), (s0+cut_s,z1), (s0,z1-cut_z), (s0,z0+cut_z)]


def scaled(loop, sx, sz):
    cx, cz = np.mean(loop, axis=0)
    return [(cx+(s-cx)*sx, cz+(z-cz)*sz) for s,z in loop]


def panel_mapper(lo, hi, side, near, far):
    j = (side+1) % 8
    normal = (lo[j]-lo[side]).cross(hi[side]-lo[side]).normalized()

    def loops(coords, depth=0):
        result = []
        for s,z in coords:
            fraction = (z-near)/(far-near)
            a = lo[side].lerp(hi[side], fraction)
            b = lo[j].lerp(hi[j], fraction)
            result.append(a.lerp(b, (s+1)/2) + normal*depth)
        return result
    return loops


def channel(mapper, rim, dorsal):
    mouth = mapper(rim)
    bed = mapper(scaled(rim,.86,.96), -.012)
    connect(mouth, bed, Region.RECESS)
    if dorsal:
        stripe = outline(-.187,.187,180,334,.025,1.8)
        stripe = [(s*.240/(.166+(z-144)*.122/201),z) for s,z in stripe]
        stripe = mapper(stripe, -.012)
        surface(bed, Region.RECESS, [stripe])
        surface(stripe, Region.STRIPE)
    else:
        surface(bed, Region.RECESS)
    return mouth


def cheek(mapper, side):
    dorsal = side in (0,4)
    base = outline(-.82,.82,346,500,.13,8)
    if dorsal:
        base = outline(-.82,.82,360,495,.20,10)
    height = .004 if dorsal else (.033 if side in (2,6) else .024)
    foot = mapper(base)
    shoulder = mapper(scaled(base,.99,.993), height*.52)
    face = mapper(scaled(base,.79 if not dorsal else .93,.94), height)
    connect(foot, shoulder, Region.RECESS)
    connect(shoulder, face, Region.ARMOR if not dorsal else Region.IRON)
    cuts = []
    if not dorsal and side in (1,2,6,7):
        for z in (437,451,465):
            width = .33 if side in (2,6) else .20
            vent = outline(-width,width,z-3.1,z+3.1,.06,1)
            opening = mapper(vent,height)
            bed = mapper(scaled(vent,.80,.71),height-.010)
            connect(opening, bed, Region.RECESS)
            surface(bed,Region.RECESS)
            cuts.append(opening)
    surface(face,Region.IRON if dorsal else Region.ARMOR,cuts)
    return foot


def build_shell():
    rings = [ring(*station) for station in PROFILE]
    for index, ((z, _, _), (end, _, _)) in enumerate(zip(PROFILE, PROFILE[1:])):
        lo, hi = rings[index:index+2]
        for i in range(8):
            j = (i+1)%8
            quad = [lo[i],lo[j],hi[j],hi[i]]
            mapper = panel_mapper(lo,hi,i,z,end)
            holes = []
            if z == 144 and i%2 == 0:
                rim = outline(-.52,.52,157,341 if i in (0,4) else 325,.08,4)
                holes.append(channel(mapper,rim,i==0))
            if z == 345:
                holes.append(cheek(mapper,i))
            if z in (117,121,132):
                paint = Region.COLLAR
            elif z in (73,116,136,514):
                paint = Region.RECESS
            elif z in (518,521,587):
                paint = Region.ARMOR
            else:
                paint = Region.IRON
            surface(quad,paint,holes)
    surface(rings[-1],Region.ARMOR)
    rear = list(reversed(rings[0]))
    inside = [Vector((p.x*.82,p.y*.82,p.z)) for p in rear]
    floor = [Vector((p.x*.94,p.y*.94,p.z+.006)) for p in inside]
    connect(rear,inside,Region.IRON)
    connect(inside,floor,Region.RECESS)
    surface(floor,Region.RECESS)


@dataclass
class Chart:
    points: np.ndarray
    faces: list
    region: Region
    normal: np.ndarray
    basis: np.ndarray
    plane: np.ndarray
    first_polygon: int


def build_mesh():
    vertices, ids, polygons = [], {}, []
    for points, faces, region in SURFACES:
        indices = []
        for point in points:
            key = tuple(round(float(v), 6) for v in point)
            if key not in ids:
                ids[key] = len(vertices)
                vertices.append(key)
            indices.append(ids[key])
        polygons.extend([indices[k] for k in face] for face in faces)
    mesh = bpy.data.meshes.new("Forge Hammer")
    mesh.from_pydata(vertices, [], polygons)
    mesh.update()
    obj = bpy.data.objects.new("CannonSlug", mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def unwrap(mesh):
    charts = []
    first = 0
    for points, faces, region in SURFACES:
        normal = mesh.polygons[first].normal.copy()
        along = Vector((1, 0, 0)) if abs(normal.z) >= .93 else Vector((0, 0, 1))
        along = (along - normal * along.dot(normal)).normalized()
        basis = np.array([along, normal.cross(along)])
        points = np.array(points)
        charts.append(Chart(points, faces, region, np.array(normal), basis,
                            points @ basis.T, first))
        first += len(faces)

    # Supersampled chart rectangles include three final texels of padding per side.
    extents = np.array([np.ptp(chart.plane, axis=0) for chart in charts])
    for density in range(1500, 399, -10):
        sizes = np.ceil(extents * density).astype(int) + 2 * PADDING
        order = sorted(range(len(charts)), key=lambda i: (-sizes[i, 1], -sizes[i, 0], i))
        rects = [None] * len(charts)
        x = y = row_height = 0
        for i in order:
            width, height = sizes[i]
            if x + width > WORK_SIZE:
                x, y, row_height = 0, y + row_height, 0
            rects[i] = (x, y, width, height)
            x += width
            row_height = max(row_height, height)
        if y + row_height <= WORK_SIZE:
            break
    else:
        raise ValueError("Forge Hammer paint charts exceed the atlas")

    layer = mesh.uv_layers.new(name="PaintUV")
    for chart, extent, (x, y, width, height) in zip(charts, extents, rects):
        local = (chart.plane - chart.plane.min(axis=0)) / extent
        uv = (local * (width - 2 * PADDING, height - 2 * PADDING)
              + (x + PADDING, y + PADDING)) / WORK_SIZE
        for i, face in enumerate(chart.faces):
            polygon = mesh.polygons[chart.first_polygon + i]
            for loop, vertex in zip(polygon.loop_indices, face):
                layer.data[loop].uv = uv[vertex]
    return charts, rects


def read_brush():
    path = SOURCE.parents[2] / "art/ships/bulwark/textures/painted-brush-source.png"
    image = bpy.data.images.load(str(path))
    image.scale(512, 512)
    pixels = np.empty(512 * 512 * 4, np.float32)
    image.pixels.foreach_get(pixels)
    bpy.data.images.remove(image)
    return pixels.reshape(512, 512, 4)[::-1, :, :3] @ np.array([.299, .587, .114])


def segment_distance(x, y, start, end):
    dx, dy = end - start
    along = np.clip(((x-start[0])*dx + (y-start[1])*dy) / (dx*dx + dy*dy), 0, 1)
    return np.hypot(x-start[0]-dx*along, y-start[1]-dy*along), along


def paint_chart(chart, width, height, brush, index):
    plane, region, normal = chart.plane, chart.region, chart.normal
    extent = np.ptp(plane, axis=0)
    py, px = np.mgrid[:height, :width]
    s = (px + .5 - PADDING) / (width - 2 * PADDING)
    t = (py + .5 - PADDING) / (height - 2 * PADDING)
    x, y = plane.min(axis=0)[:, None, None] + extent[:, None, None] * (s, t)
    u, v = np.clip(s, 0, 1), np.clip(t, 0, 1)
    world = (chart.points[0] + (x-plane[0, 0])[:, :, None]*chart.basis[0]
             + (y-plane[0, 1])[:, :, None]*chart.basis[1])
    gx, gy, z = world.transpose(2, 0, 1)
    length = (z + .6) / 1.2

    facing = normal @ np.array([-.38, -.61, .69])
    grain = brush[np.floor((gy*.50 + gx*.21 + z*.13)*1060).astype(int) % 512,
                  np.floor((z*.82 - gx*.28)*1060).astype(int) % 512]
    cheek = region == Region.ARMOR and z.mean() < .43 and extent.max() > .24
    cap = region == Region.ARMOR and z.mean() > .435
    hatch = (region == Region.IRON and abs(normal[1]) > .95
             and .04 < z.mean() < .37 and len(chart.points) == 8)
    broad = extent.min() > .043 and extent.max() > .133
    sweep = u*.83 + v*.41 - .15 + .066*(grain-.5) + .035*np.sin(index*1.9)
    if cap:
        sweep = np.clip(.51 + 1.8*gx + .86*gy + 1.05*(z-.5) + .075*(grain-.5), 0, 1)

    base = np.empty((height, width, 3), np.uint8)
    base[:] = PALETTE[region]
    shadow = np.full((height, width), .09 + .38*np.clip((.53-facing)*.82, 0, 1))
    light = np.zeros_like(shadow)
    ink = np.zeros_like(shadow)
    heat = np.zeros_like(shadow)
    if broad:
        shadow += .21*(sweep < .48) + .105*(sweep < .22)
        light += (.32 if region == Region.ARMOR else .14)*(sweep > .72)*(.72+.28*grain)
        if region == Region.ARMOR:
            light += .125*((sweep > .815) & (sweep < .86))
    else:
        shadow += .09*(facing < .05)
        light += .23*np.clip(facing-.20, 0, 1)

    # Only chart boundaries carry ink; triangulation inside a plate stays invisible.
    edges = Counter(tuple(sorted((a, b))) for face in chart.faces
                    for a, b in zip(face, face[1:] + face[:1]))
    nearest = np.ones_like(shadow)
    for (a, b), count in edges.items():
        if count != 1:
            continue
        start, end = plane[[a, b]]
        distance, along = segment_distance(x, y, start, end)
        nearest = np.minimum(nearest, distance)
        if not broad:
            continue
        direction = (end-start) / np.linalg.norm(end-start)
        edge_facing = direction @ [.40, .92]
        phase = (a*7 + b*3 + index) % 9
        weight = .0036 + .0061*abs(edge_facing)
        taper = .24 + .76*np.sin(np.pi*along)**.62
        if phase in (2, 4, 7):
            taper *= np.clip((.78-along)*4.8, 0, 1)
        if cap and phase % 3 == 0:
            taper *= .18
        if region in (Region.IRON, Region.ARMOR):
            ink = np.maximum(ink, (distance < weight*taper)*(.84 if edge_facing < .3 else .63))
        if phase in (0, 2, 5, 8) and edge_facing > -.5:
            rim = (distance > weight*taper) & (distance < (weight+.0043)*taper) & (along < .83)
            light = np.maximum(light, rim*.73)

    if region == Region.RECESS:
        ink += .48
        shadow += .12
    if cap:
        base[:] = (133, 110, 96) if abs(normal[2]) < .98 else (107, 102, 104)
        if abs(normal[2]) < .98:
            base[(length > .955) | ((length < .89) & (length > .85))] = (197, 152, 112)
            ink = np.maximum(ink, ((length > .949) & (length < .955))*.87)
        else:
            base[nearest < .010] = (189, 145, 105)
    if cheek:
        distance, along = segment_distance(u, v, np.array([.12, .30]), np.array([.26, .46]))
        ink = np.maximum(ink, (distance < (.004+.008*np.sin(np.pi*along)))*.53)
        base[:] = (101, 94, 96)
        base[(nearest < .015) | (u > .75+.12*v)] = (189, 144, 109)
        ink = np.maximum(ink, ((nearest > .015) & (nearest < .019))*.72)
    if region == Region.IRON:
        belt = length + .042*np.abs(gx/.32)
        base[(belt > .257) & (belt < .334)] = (156, 114, 83)
        base[(belt > .343) & (belt < .358)] = (187, 139, 98)
    if hatch:
        base[(v < .16) | (u > .81+.12*v)] = (135, 106, 85)
        for pin in (.18, .82):
            radius = np.hypot((u-.86)*extent[0], (v-pin)*extent[1])
            ink = np.maximum(ink, ((radius > .003) & (radius < .008))*.96)
            light = np.maximum(light, ((radius < .003) & (v > pin))*.72)
    if region == Region.STRIPE:
        base[(u < .20) | (u > .87)] = (163, 134, 105)
    if region == Region.COLLAR:
        heat[:] = .86 * (.73 + .27*np.clip(.48-.52*normal[1], 0, 1))
        shadow *= .20
        light += .21*(sweep > .68)

    # DrawnPaint's fixed white highlight replaces the study's 20%-white per-pigment highlight.
    painted_light = light * LIGHT_STRENGTH
    remaining_pigment = (1-painted_light)*(1-shadow*SHADOW_STRENGTH) + .8*painted_light
    # Split the collar composite into reflected pigment and independent additive light.
    heat_gain = 1 + .30*heat
    reflected = (1-heat)*heat_gain
    white = .20*painted_light*reflected
    shadow = (1 - remaining_pigment*reflected/(1-white)) / SHADOW_STRENGTH
    return {"Finish": base, "Ink": ink, "Light": white/LIGHT_STRENGTH,
            "Shadow": shadow, "Emission": heat*heat_gain/1.30}


def write_png(path, pixels):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))

    color_type = 2 if pixels.ndim == 3 else 0
    header = struct.pack(">IIBBBBB", SIZE, SIZE, 8, color_type, 0, 0, 0)
    rows = b"".join(b"\x00" + row.tobytes() for row in pixels[::-1])
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) +
                     chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def bake_maps(mesh):
    charts, rectangles = unwrap(mesh)
    brush = read_brush()
    images = {name: np.zeros((WORK_SIZE, WORK_SIZE, 3) if name == "Finish" else
                             (WORK_SIZE, WORK_SIZE), np.uint8)
              for name in ("Finish", "Ink", "Light", "Shadow", "Emission")}
    for index, (chart, rect) in enumerate(zip(charts, rectangles)):
        x, y, width, height = rect
        for name, tile in paint_chart(chart, width, height, brush, index).items():
            if name != "Finish":
                tile = np.rint(np.clip(tile, 0, 1)*255).astype(np.uint8)
            images[name][y:y+height, x:x+width] = tile
    for name, image in images.items():
        # A 2x2 box filter antialiases narrow painted edges at the native texture size.
        pixels = image.reshape((SIZE, 2, SIZE, 2) + image.shape[2:]).mean(axis=(1, 3))
        write_png(UNITY / (name + ".png"), np.rint(pixels).astype(np.uint8))



def finish_material(obj):
    material = bpy.data.materials.new("CannonSlug")
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    colors = PARAMS["colorsLinear"]
    floats = PARAMS["floats"]

    def node(kind, label, x, y):
        item = tree.nodes.new(kind)
        item.label = item.name = label
        item.location = (x, y)
        return item

    def bind(value, socket):
        if isinstance(value, bpy.types.NodeSocket):
            tree.links.new(value, socket)
        else:
            socket.default_value = value

    def gain(mask, strength, label, x, y):
        item = node("ShaderNodeMath", label, x, y)
        item.operation = "MULTIPLY"
        bind(mask, item.inputs[0])
        bind(strength, item.inputs[1])
        return item.outputs[0]

    def mix(factor, base, target, label, x, y, mode="MIX"):
        item = node("ShaderNodeMixRGB", label, x, y)
        item.blend_type = mode
        for value, socket in zip((factor, base, target), item.inputs):
            bind(value, socket)
        return item.outputs[0]

    uv = node("ShaderNodeUVMap", "PaintUV", -1100, 100)
    uv.uv_map = "PaintUV"
    maps = {}
    for index, (slot, texture) in enumerate(PARAMS["textures"].items()):
        image = bpy.data.images.load(str(UNITY / texture["file"]))
        image.colorspace_settings.name = "sRGB" if texture["sRGB"] else "Non-Color"
        image.pack()
        image.filepath = "//" + (Path("../../..") / UNITY.relative_to(SOURCE.parents[2]) / texture["file"]).as_posix()
        item = node("ShaderNodeTexImage", slot, -850, 440-index*285)
        item.image = image
        item.extension = "EXTEND"
        bind(uv.outputs["UV"], item.inputs[0])
        maps[slot] = item.outputs["Color"]

    pigment = maps["_BaseMap"]
    for index, (mask, target) in enumerate((("Shadow", (0, 0, 0, 1)), ("Light", colors["_PaintLightColor"]),
                                            ("Ink", colors["_PaintInkColor"]))):
        property_name = "_Paint" + mask
        factor = gain(maps[property_name + "Map"], floats[property_name + "Strength"],
                      mask + " strength", -560, 220-index*220)
        pigment = mix(factor, pigment, target, mask, -310+index*195, 440)

    geometry = node("ShaderNodeNewGeometry", "Surface normal", -540, -825)
    key = node("ShaderNodeVectorMath", "Preview key", -345, -825)
    key.operation = "DOT_PRODUCT"
    bind(geometry.outputs["Normal"], key.inputs[0])
    key.inputs[1].default_value = Vector((-.69, -.71, .11)).normalized()
    plane = node("ShaderNodeMapRange", "Cel plane", -135, -825)
    plane.interpolation_type = "SMOOTHSTEP"
    threshold, softness = floats["_ShadowThreshold"], floats["_ShadowSoftness"]
    bind(key.outputs["Value"], plane.inputs[0])
    plane.inputs[1].default_value = threshold - softness
    plane.inputs[2].default_value = threshold + softness
    tint = mix(plane.outputs[0], colors["_ShadowColor"], (1, 1, 1, 1), "Plane tint", 85, -580)
    reflected = mix(1, pigment, tint, "Lit paint", 290, 420, "MULTIPLY")
    heat = mix(1, maps["_EmissionMap"], colors["_EmissionColor"], "Amber heat", 290, -180, "MULTIPLY")
    final = mix(floats["_EmissionStrength"], reflected, heat, "Add collar emission", 500, 420, "ADD")
    shader = node("ShaderNodeEmission", "Drawn preview", 710, 420)
    bind(final, shader.inputs[0])
    output = node("ShaderNodeOutputMaterial", "Material output", 900, 420)
    bind(shader.outputs[0], output.inputs[0])
    tree.nodes.active = tree.nodes["_BaseMap"]
    obj.data.materials.append(material)



def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    UNITY.mkdir(parents=True,exist_ok=True)
    build_shell()
    obj = build_mesh()
    bake_maps(obj.data)
    finish_material(obj)
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    for area in bpy.context.screen.areas:
        if area.type=="VIEW_3D":
            view=area.spaces.active
            eye=Vector((-1.6,-2.3,1.8)).normalized()
            right=(Vector((0,0,-1))+eye*eye.z).normalized()
            basis=Matrix((right,eye.cross(right),eye)).transposed()
            view.region_3d.view_rotation=(basis @ Matrix.Rotation(radians(-19),3,"Z")).to_quaternion()
            view.region_3d.view_perspective="ORTHO"
            view.overlay.show_overlays=False
            view.region_3d.view_distance=1.9
            view.region_3d.view_location=(0,0,0)
            view.shading.type="MATERIAL"
    bpy.context.scene.view_settings.view_transform = "Standard"
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"CannonSlug.blend"),relative_remap=False)
    bpy.ops.export_scene.fbx(filepath=str(UNITY/"CannonSlug.fbx"),use_selection=True,
        object_types={"MESH"},apply_scale_options="FBX_SCALE_ALL",axis_forward="-Z",axis_up="Y",
        bake_space_transform=True,use_triangles=True,mesh_smooth_type="OFF",
        bake_anim=False,path_mode="STRIP")
    obj.data.calc_loop_triangles()
    print("CannonSlug:",len(obj.data.loop_triangles),"triangles; Blender XYZ",tuple(obj.dimensions))


if __name__ == "__main__":
    main()

