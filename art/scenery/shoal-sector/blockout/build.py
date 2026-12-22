"""Shoal generator shared by the archived studies and current full kit. See STYLE.md."""
from pathlib import Path
import sys

import bpy
from mathutils import Vector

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


if __name__=='__main__':
    from full_kit import main
    main(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
