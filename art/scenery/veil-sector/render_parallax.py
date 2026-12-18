"""Bake Veil's unlit parallax masks with Blender in background mode."""

import math
import os
from pathlib import Path
import sys

import bpy
import numpy as np

ROOT = Path(__file__).resolve().parent
VEIL = ROOT.parents[2] / "src/Asteroids3D/Assets/Visuals/Environment/Scenery/Veil"
PACKAGES = Path.home() / "Miniconda3/Lib/site-packages"
sys.path.append(str(PACKAGES))
if os.name == "nt":
    dll_path = os.add_dll_directory(str(PACKAGES.parents[1] / "Library/bin"))
from PIL import Image


def source(name, prefix="Shelf /"):
    path, = ROOT.glob(f"*/source/*-{name}.blend")
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False)
    triangles = []
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH" or obj.hide_render or not obj.name.startswith(prefix) or "fault" in obj.name:
            continue
        mesh = obj.data
        mesh.calc_loop_triangles()
        points = np.array([obj.matrix_world @ v.co for v in mesh.vertices])
        triangles.extend(points[list(t.vertices)] for t in mesh.loop_triangles)
    return np.array(triangles)


def position(tris, x=0, y=0, z=0, width=None, height=None, roll=0):
    low = tris.min((0, 1))
    high = tris.max((0, 1))
    delta = high - low
    k = width / delta[0] if width else 1
    vertices = (tris - (low + high) / 2) * [k, height / delta[1] if height else k, k]
    a = math.radians(roll)
    turn = np.array([[math.cos(a), math.sin(a), 0], [-math.sin(a), math.cos(a), 0], [0, 0, 1]])
    return vertices @ turn + [x, y, z]


def plate(x, y, width, height, z, roll=0):
    corners = np.array([[-.5, -.5, -.3], [.5, -.5, -.3], [.5, .5, -.3], [-.5, .5, -.3],
                        [-.4, -.42, 0], [.4, -.42, 0], [.4, .42, 0], [-.4, .42, 0]])
    corners *= [width, height, 1]
    faces = [[4, 5, 6], [4, 6, 7]]
    for i in range(4):
        j = (i + 1) % 4
        faces.extend([[i, j, j + 4], [i, j + 4, i + 4]])
    return position(corners[faces], x, y, z, roll=roll)


def cable(a, b):
    x, y = a
    dx, dy = np.subtract(b, a)
    return plate(x + dx / 2, y + dy / 2, math.hypot(dx, dy) + .17, .54, 0,
                 math.degrees(math.atan2(dy, dx)))


def bake(name, parts, hardware=False):
    size = 1024 if hardware else 512
    directory = VEIL / ("Silhouettes" if hardware else "Sprites")
    directory.mkdir(exist_ok=True)
    tris = np.concatenate(parts)
    low, high = tris.min((0, 1)), tris.max((0, 1))
    scale = (size - 6) / max((high - low)[:2])
    width, height = np.rint((high - low)[:2] * scale).astype(int) + 6
    # Filter coverage separately to preserve the four face values.
    depth = np.full((height * 2, width * 2), -np.inf, dtype=np.float32)
    value = np.zeros_like(depth, dtype=np.uint8)
    for face in tris:
        normal = np.cross(face[1] - face[0], face[2] - face[0])
        if normal[2] <= 1e-7:
            continue
        slope = normal[2] / np.linalg.norm(normal)
        band = 255 if slope >= .989 else 219 if slope >= .88 else 184 if slope >= .5 else 153
        xy = (face[:, :2] - low[:2]) * (scale * 2) + 6
        x0, y0 = np.floor(xy.min(0)).astype(int)
        x1, y1 = np.ceil(xy.max(0)).astype(int)
        ys, xs = np.ogrid[y0:y1, x0:x1]
        x = xs + .5 - xy[0, 0]
        y = ys + .5 - xy[0, 1]
        (ax, ay), (bx, by) = xy[1:] - xy[0]
        det = ax * by - ay * bx
        u = (x * by - y * bx) / det
        v = (y * ax - x * ay) / det
        z = face[0, 2] + u * (face[1, 2] - face[0, 2]) + v * (face[2, 2] - face[0, 2])
        tile = depth[y0:y1, x0:x1]
        visible = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1.000001) & (z > tile)
        tile[visible] = z[visible]
        value[y0:y1, x0:x1][visible] = band
    coverage = np.pad(value > 0, 1)
    alpha = sum(coverage[i:i + height * 2:2, j:j + width * 2:2].astype(np.uint16)
                for i in range(4) for j in range(4))
    grey = value.reshape(height, 2, width, 2).max((1, 3))
    grey[grey == 0] = 184
    rgba = np.stack((grey, grey, grey, (alpha * 255 + 8) // 16), -1).astype(np.uint8)
    Image.fromarray(rgba[::-1]).save(directory / (name + ".png"))


def render():
    sheared = source("large-sheared-slab")
    ridge = source("elongated-slate-ridge")
    cleft = source("split-cleft-slab")
    drift = source("medium-drift-plate")
    wedge = source("outer-wedge-shard")
    for label, model, angle, height in [
        ("Blade", ridge, -10, 8), ("Block", sheared, 18, 19), ("Flake", drift, -14, 12),
        ("Shard", wedge, -9, 14), ("Shelf", cleft, -4, 10), ("Spur", ridge, 25, 13),
        ("Wedge", wedge, 41, 20)
    ]:
        bake("Slate " + label, [position(model, width=24, height=height, roll=angle)])
    bake("Sheared Shelf", [position(sheared, -2, 0, 0, 27, 8, -6),
                            position(ridge, 5, 2.5, 2, 21, 5, -9),
                            position(ridge, 1, -2.8, 1, 23, 4, 174)], True)
    bake("Cleft Shelf", [position(cleft, -2, 3.1, 0, 22, 6, -8),
                         position(cleft, 2, -3.5, 0, 21, 6, 173),
                         position(drift, -8, -.6, 1, 8, 5, 22)], True)
    collector = source("collector-radiator-rock")
    relay = source("collector-relay-slab")
    rack = [position(relay, 0, 3.2, 0, 23, 5, -8), position(collector, -6, 2, 1, 10, 5),
            plate(0, 1.8, 19, 1.4, 2), plate(0, -4, 16, .78, 1)]
    for j in range(6):
        length = 9 - abs(j - 2.5) * .74
        rack.append(plate(-7.5 + j * 3, -1, 1.55, length, 2.1, -4))
        rack.append(plate(-7.8 + j * 3, -length / 2, 2.06, 1.12, 2.5, -4))
    bake("Collector Rib Rack", rack, True)
    tower = source("monolith-housing-rock")
    berth = source("cantilever-berth-rock")
    pylon = [position(tower, 0, 8, 1, 12, 6, 78), position(berth, -.3, -8, 0, 11, 6, -86),
             plate(-2.1, 0, 1.05, 15, 1), plate(1.2, 0, 1.25, 15, 1), plate(-.4, 0, 4, 1.6, 1.5)]
    for sign in (-1, 1):
        path = [(sign * (2 + 3.15 * math.sin(t * math.pi)), 8 - t * 16) for t in np.linspace(0, 1, 21)]
        pylon.extend(cable(a, b) for a, b in zip(path, path[1:]))
    bake("Tether Pylon Frame", pylon, True)
    spine = source("baffle-spine-rock")
    hulk = [position(spine, -8.5, 0, 0, 15, 5, -8), position(spine, 8.5, 0, 0, 15, 5, 172)]
    for sign in (-1, 1):
        hulk.append(plate(0, sign * 1.7, 27, 1, 1.7))
        for i in range(5):
            hulk.append(plate(i * 5.4 - 10.8, sign * 2.6, 3.8, 2.8 - abs(i - 2) * .32, 2, sign * 10))
    bake("Spine Hulk", hulk, True)
    crescent = source("listening-arc", "Crescent / segmented armored bezel")
    # Collapse the bezel to its load-bearing curve at sprite scale.
    extent = np.ptp(crescent[:, :, 1]) / 2
    radius = extent / math.sin(math.radians(55))
    arc = []
    for a in np.linspace(-53, 53, 31):
        t = math.radians(a)
        arc.append(plate(radius * math.cos(t) - 6.5, radius * math.sin(t), 1.5, .88, .2, a))
    for a, length in [(-55, 2.8), (55, 2.1)]:
        t = math.radians(a)
        arc.append(plate(radius * math.cos(t) - 6.5, radius * math.sin(t), length, .78, .6, a + 12))
    for a in range(-48, 49, 12):
        t = math.radians(a)
        x, y = (radius - 1.8) * math.cos(t) - 6.5, (radius - 1.8) * math.sin(t)
        arc.append(plate(x, y, 4 if a % 24 else 4.8, .91, .75, a))
        arc.append(plate(x - 1.2 * math.cos(t), y - 1.2 * math.sin(t), .58, 1.97, .4, a))
    bake("Arc Ring Fragment", arc, True)


if __name__ == "__main__":
    render()

