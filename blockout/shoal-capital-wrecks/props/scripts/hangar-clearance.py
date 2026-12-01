"""Verify a continuous flight corridor and render its entrance at Vanguard scale."""
from math import pi
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

folder = Path(__file__).resolve().parents[1]
bpy.ops.wm.open_mainfile(filepath=str(folder / "blend/hangar.blend"))
scene = bpy.context.scene
bay = bpy.data.collections["Hangar bay"]
fighter = bpy.data.objects["Vanguard (player ship)"]
vertices, triangles = [], []
for obj in bay.all_objects:
    if obj.type != "MESH" or "/ ink" in obj.name.lower():
        continue
    mesh = obj.data
    assert not mesh.validate(), obj.name
    mesh.calc_loop_triangles()
    offset = len(vertices)
    triangles.extend(tuple(offset+i for i in tri.vertices) for tri in mesh.loop_triangles)
    vertices.extend(obj.matrix_world @ vertex.co for vertex in mesh.vertices)

lo = min(v.x for v in vertices) - 2
hi = max(v.x for v in vertices) + 2
left, right = -2.15, 2.15
bottom, top = -.88, .84
corners = [(x,y,z) for x in (lo,hi) for y in (left,right) for z in (bottom,top)]
walls = [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
passage = BVHTree.FromPolygons(corners,walls)
surface = BVHTree.FromPolygons(vertices,triangles,all_triangles=True)
assert not surface.overlap(passage), "Hangar crosses the reserved passage"
assert not any(left<=v.y<=right and bottom<=v.z<=top for v in vertices), "Mesh inside passage"
assert not bpy.data.libraries, "Scene requires external Blender files"
print(f"Clear modeled passage along X: {right-left:.2f} wide x {top-bottom:.2f} high")

fighter.location = (lo+.35,-.24,-.06)
fighter.rotation_euler = (0,0,-pi/2)
look = Vector((-1,-.19,.115)).normalized()
rotation = (-look).to_track_quat("-Z","Y")
horizontal = rotation @ Vector((1,0,0))
vertical = rotation @ Vector((0,1,0))
points = vertices + [fighter.location]
u,v = ([p.dot(axis) for p in points] for axis in (horizontal,vertical))
middle = horizontal*((min(u)+max(u))/2) + vertical*((min(v)+max(v))/2)
camera = scene.camera
camera.rotation_euler = rotation.to_euler()
camera.location = middle + look*115
camera.data.ortho_scale = 1.09*max(max(u)-min(u),(max(v)-min(v))*scene.render.resolution_x/scene.render.resolution_y)
scene.render.filepath = str(folder / "renders/hangar-approach.png")
bpy.ops.render.render(write_still=True)
