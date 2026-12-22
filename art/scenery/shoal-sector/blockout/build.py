"""From the slot root: blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/build.py

Builds the three active comparison subjects and renders the same-world clay sheet.
Requires a system Python with Pillow on PATH. Optional arguments after --:
build, verify, or render (default: all). Blender 5.1.
"""
import json
import math
from pathlib import Path
import hashlib
import shutil
import subprocess
import sys
import tempfile

import bpy
import bmesh
from mathutils import Matrix, Vector, Quaternion

ROOT = Path(__file__).resolve().parent
SLOT = ROOT.parents[3]
sys.path.insert(0,str(ROOT))
sys.dont_write_bytecode = True

import geometry as g
import settlements as h
import industry as m
import wreckage as w
import small_props as f

ROSTER = [
    ("Lantern Rock",45,h.lantern_rock),("Meeting Hall",35,h.meeting_hall),
    ("Hab Rock A",12,h.hab_a),("Hab Rock B",14,h.hab_b),("Hab Rock C",16,h.hab_c),
    ("Grow Terrace",14,h.grow_terrace),("Play Yard",8,h.play_yard),
    ("Headframe Rock",35,m.headframe),("Ore Sorter Barge",15,m.sorter),
    ("Drill Rock A",10,m.drill_a),("Drill Rock B",12,m.drill_b),("Ore Drum String",18,m.drums),
    ("Scrap Hauler",8,m.hauler),("Houseboat",7,m.houseboat),("Tug",4.5,m.tug),("Ore Skiff",3,m.skiff),
    ("Chain Ferry",24,w.ferry),("Peel-open Berth",20,w.berth),
    ("Rib-cage Hulk",25,w.hulk),
    *[(f"Hull Fragment {chr(65+i)}",s,lambda i=i:w.fragments(i)) for i,s in enumerate([2.5,4.5,6.5,9])],
    ("Tank Cluster",9,w.tanks),("Lantern String",14,f.lanterns),("Buoy A",3,f.buoy_a),
    ("Buoy B",3,f.buoy_b),("Crew Banner",6,f.banner),("Netted Cargo",4,f.cargo),("Scrap Bales",4,f.bales)
]


IDS=tuple(i for i in range(1,32) if i!=17)
COMPARE=(1,2,3,4,5,14,21,22,29)
ROUND_ONE='eef9b364130be1556a53b1dc6032068c717f0dec'


def group(i):
    return "homes" if i<=7 else "mining" if i<=12 else "ships" if i<=16 else "wrecks" if i<=25 else "filler"


def vertices():
    return [obj.matrix_world @ v.co for obj in bpy.context.scene.objects if obj.type=='MESH' for v in obj.data.vertices]


def bounds(verts):
    return [Vector([fn(v[k] for v in verts) for k in range(3)]) for fn in (min,max)]


def measure():
    lo,hi=bounds(vertices())
    tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type=='MESH')
    return hi-lo,(lo+hi)*.5,tris


def shading(shade):
    shade.light='STUDIO'
    shade.studio_light='paint.sl'
    shade.color_type='MATERIAL'
    shade.show_shadows=True
    shade.shadow_intensity=.37
    shade.show_cavity=True
    shade.cavity_type='WORLD'
    shade.cavity_ridge_factor=1.15
    shade.cavity_valley_factor=1.1
    shade.show_specular_highlight=False


def build():
    from world_standard import build as build_comparison_subjects
    build_comparison_subjects()


def verify():
    rows=json.loads((ROOT/'manifest.json').read_text())
    for row in rows:
        if row['id'] not in [1,13,18]:continue
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
        dims,center,tris=measure()
        assert tris==row['triangles'] and center.length<.0001,row
        assert all(abs(v-row['dimensions'][k])<.0001 for v,k in zip(dims,'xyz')),row


def vanguard():
    bpy.ops.wm.open_mainfile(filepath=str(SLOT/'art/ships/vanguard/Vanguard.blend'))
    objs=[o for o in bpy.context.scene.objects if o.type=='MESH' and not o.hide_render]
    deps=bpy.context.evaluated_depsgraph_get()
    geometry=[]
    for o in objs:
        evaluated=o.evaluated_get(deps)
        data=evaluated.to_mesh()
        geometry.append((o.name,[evaluated.matrix_world @ v.co for v in data.vertices],[p.vertices[:] for p in data.polygons]))
        evaluated.to_mesh_clear()
    lo,hi=bounds([v for _,verts,_ in geometry for v in verts])
    print("Vanguard source bounds:",tuple(hi-lo),flush=True)
    g.reset(0)
    for name,verts,faces in geometry:
        mat=g.LIGHT if 'Canopy' in name else g.IRON if 'ink' in name or 'armature' in name else g.HULL
        g.mesh(name,[(v-(lo+hi)*.5)*(2/max(hi-lo)) for v in verts],faces,mat)


def photograph(i, key, out):
    scene=bpy.context.scene
    camdata=bpy.data.cameras.new("Orthographic study camera")
    cam=bpy.data.objects.new("Study camera",camdata)
    scene.collection.objects.link(cam)
    scene.camera=cam
    camdata.type='ORTHO'
    direction=Vector((0,0,1)) if key=="overhead" else Vector((.36,-.91,.92)).normalized()
    rot=direction.to_track_quat('Z','Y') if key!='overhead' else Quaternion((1,0,0,0))
    local=[rot.inverted() @ v for v in vertices()]
    lo,hi=bounds(local)
    center=rot @ ((lo+hi)*.5)
    cam.location=center+direction*90
    cam.rotation_euler=rot.to_euler()
    width,height=hi.x-lo.x,hi.y-lo.y
    pixels_per_unit=min(270,1230/max(width,height))
    px=math.ceil(width*pixels_per_unit)+16
    py=math.ceil(height*pixels_per_unit)+16
    camdata.ortho_scale=max(px,py)/pixels_per_unit
    camdata.clip_end=250
    scene.render.engine='BLENDER_WORKBENCH'
    shading(scene.display.shading)
    scene.display.render_aa='8'
    scene.view_settings.view_transform='Standard'
    scene.render.film_transparent=True
    scene.render.resolution_x=px
    scene.render.resolution_y=py
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    scene.render.filepath=str(out/f"{i:02d}-{key}.png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam,do_unlink=True)
    return pixels_per_unit


def render():
    from world_compare import render as render_comparison
    render_comparison()


if __name__=='__main__':
    mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'all'
    if mode in ['all','build']:build()
    if mode in ['all','verify']:verify()
    if mode in ['all','render']:render()
