"""Verify the Vanguard's flight-plane route against the solid fragment meshes."""
from math import ceil
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROUTE = [(-43,.1),(-19,-6.3),(-9,-8.9),(-5,-7.7),(1,-2.0),(5,1.15),(17,3.5),(39,7.8)]

def check():
    source = Path(__file__).resolve().parents[1] / "blend/drive-wreck.blend"
    bpy.ops.wm.open_mainfile(filepath=str(source))
    assert not bpy.data.libraries
    checked, groups, vertices, faces = set(),set(),[],[]
    fighter_radius = 0
    for entry in bpy.context.evaluated_depsgraph_get().object_instances:
        obj = entry.object
        if not entry.is_instance or obj.type != "MESH" or "/ ink" in obj.name.lower():
            continue
        placement = entry.parent.original
        mesh = obj.data
        if mesh.original not in checked:
            checked.add(mesh.original)
            assert not mesh.original.validate(), obj.name
        world = [entry.matrix_world @ v.co for v in mesh.vertices]
        if placement.name == "Vanguard (player ship)":
            fighter_radius = max(fighter_radius,max((v-placement.location).length for v in world))
            continue
        groups.add(placement.name)
        mesh.calc_loop_triangles()
        offset = len(vertices)
        faces.extend(tuple(offset+i for i in tri.vertices) for tri in mesh.loop_triangles)
        vertices.extend(world)
    assert len(groups)==8 and fighter_radius>0
    tree = BVHTree.FromPolygons(vertices,faces,all_triangles=True)
    path = [Vector((x,y,0)) for x,y in ROUTE]
    bound = float("inf")
    for start,end in zip(path,path[1:]):
        length = (end-start).length
        steps = ceil(length/.16)
        distance = min(tree.find_nearest(start.lerp(end,i/steps))[3] for i in range(steps+1))
        # Distance to a triangle can fall by at most half a step between samples.
        bound = min(bound, distance - length/(2*steps))
    assert bound>fighter_radius,(bound,fighter_radius)
    size = [round(max(v[i] for v in vertices)-min(v[i] for v in vertices),1) for i in range(3)]
    print(f"PASS continuous radius >= {bound:.2f}u, Vanguard radius {fighter_radius:.2f}u, dimensions {size}, {len(groups)} placements")

if __name__ == "__main__":
    check()
