"""Place all six assets on the flight plane for a single-scale inspection in Blender."""
from math import atan2
from pathlib import Path
import json
import runpy

import bpy
from mathutils import Matrix, Vector

folder = Path(__file__).resolve().parents[1]
tags = ("radiator","lift","mirror","lifeboats","capstan","receiver")
look = Vector((-.45,-1,.60)).normalized()
orientation = (-look).to_track_quat("-Z","Y")
right, up = orientation @ Vector((1,0,0)), orientation @ Vector((0,1,0))

def floor_point(x,y):
    p = right*x + up*y
    return p-look*(p.z/look.z)

bpy.ops.wm.open_mainfile(filepath=str(folder/"blend/radiator.blend"))
scene = bpy.context.scene
ship = bpy.data.objects["Vanguard (player ship)"]
original_ship_rotation = ship.rotation_euler.copy()
assets = []
for tag in tags:
    title = json.loads((folder/"renders"/(tag+".json")).read_text())["name"]
    if tag=="radiator":
        prop=bpy.data.collections[title]
    else:
        with bpy.data.libraries.load(str(folder/"blend"/(tag+".blend"))) as (source,loaded):
            loaded.collections=[title]
        prop,=loaded.collections
        scene.collection.children.link(prop)
    bpy.context.view_layer.update()
    authored_view = runpy.run_path(str(folder/"scripts"/(tag+".py"))).get("VIEW",look)
    yaw = atan2(look.y,look.x)-atan2(authored_view[1],authored_view[0])
    turn = Matrix.Rotation(yaw,3,"Z")
    pts = [turn @ (o.matrix_world @ v.co) for o in prop.all_objects
           if o.type=="MESH" and "/ ink" not in o.name.lower() for v in o.data.vertices]
    x0,x1=min(p.dot(right) for p in pts),max(p.dot(right) for p in pts)
    y0,y1=min(p.dot(up) for p in pts),max(p.dot(up) for p in pts)
    assets.append((prop,yaw,x0,x1,y0,y1))
    scene.collection.children.unlink(prop)

columns = [max(a[3]-a[2]+4.3 for a in assets[c::2]) for c in range(2)]
rows = [max(a[5]-a[4]+1 for a in assets[r:r+2]) for r in (0,2,4)]
gap = 8
width,height = sum(columns)+gap,sum(rows)+2*gap
for i,(prop,yaw,x0,x1,y0,y1) in enumerate(assets):
    c,r=i%2,i//2
    cx=-width/2+sum(columns[:c])+gap*c+columns[c]/2
    cy=height/2-sum(rows[:r])-gap*r-rows[r]/2
    origin=floor_point(cx-(x0+x1+4.3)/2,cy-(y0+y1)/2)
    holder=bpy.data.objects.new(prop.name+" placement",None)
    scene.collection.objects.link(holder)
    holder.instance_type="COLLECTION"
    holder.instance_collection=prop
    holder.empty_display_size=.25
    holder.location=origin
    holder.rotation_euler.z=yaw
    marker=ship if i==0 else ship.copy()
    if i:
        scene.collection.objects.link(marker)
    marker.name="Vanguard beside "+prop.name
    marker.location=origin+floor_point(x1+2.6,y0+.24*(y1-y0))
    marker.rotation_euler=original_ship_rotation

scene.name="Shoal props at Vanguard scale"
scene.camera.rotation_euler=orientation.to_euler()
scene.camera.location=look*220
scene.render.resolution_x,scene.render.resolution_y=1600,1250
scene.camera.data.ortho_scale=max(width,height*1600/1250)*1.08
scene.camera.data.clip_end=600
scene.render.filepath="//../renders/lineup.png"
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/"blend/shoal-prop-lineup.blend"),compress=True)
