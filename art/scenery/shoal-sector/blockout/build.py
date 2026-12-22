"""From the slot root: blender -b --factory-startup --python-exit-code 1 -P art/scenery/shoal-sector/blockout/build.py

Builds, reopens and measures each source, then renders the group sheets, roster and round comparison.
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
    from style_test import SUBJECTS,generate
    (ROOT/'source').mkdir(exist_ok=True)
    g.load_basalt()
    baseline=json.loads(subprocess.check_output(['git','show',f'{ROUND_ONE}:art/scenery/shoal-sector/blockout/manifest.json'],cwd=SLOT))
    before={row['name']:row['triangles'] for row in baseline}
    manifest=[]
    for i,(name,target,make) in zip(IDS,ROSTER):
        if i in SUBJECTS:
            relative=f"source/{i:02d}-{name.lower().replace(' ','-')}.blend"
            manifest.append(dict(id=i,name=name,file=relative,group=group(i),round1_triangles=before[name]))
            continue
        g.reset(i*151)
        make()
        dims,ctr,_=measure()
        scale=target/max(dims)
        normalize=Matrix.Scale(scale,4) @ Matrix.Translation(-ctr)
        for obj in bpy.context.scene.objects:
            data=obj.data
            bm=bmesh.new()
            bm.from_mesh(data)
            bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
            bm.to_mesh(data)
            bm.free()
            data.transform(normalize)
            lo,hi=bounds([v.co for v in data.vertices])
            origin=(lo+hi)*.5
            data.transform(Matrix.Translation(-origin))
            obj.location=origin
            data.update()
        bpy.context.view_layer.update()
        dims,ctr,tris=measure()
        scene=bpy.context.scene
        scene.name=name
        scene.unit_settings.system='METRIC'
        scene.render.engine='BLENDER_WORKBENCH'
        shading(scene.display.shading)
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    space=area.spaces.active
                    space.overlay.show_overlays=False
                    space.shading.type='SOLID'
                    shading(space.shading)
                    space.region_3d.view_distance=target*1.42
                    space.region_3d.view_perspective='ORTHO'
                    space.region_3d.view_rotation=Quaternion((1,0,0,0))
        relative=f"source/{i:02d}-{name.lower().replace(' ','-')}.blend"
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/relative),compress=True)
        manifest.append(dict(id=i,name=name,file=relative,group=group(i),dimensions=dict(zip('xyz',[round(k,4) for k in dims])),triangles=tris,round1_triangles=before[name]))
    (ROOT/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    generate()


def verify():
    from style_test import CEILINGS
    manifest=json.loads((ROOT/'manifest.json').read_text())
    assert len(manifest)==len(ROSTER)
    for i,(row,(name,target,_)) in zip(IDS,zip(manifest,ROSTER)):
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
        dims,center,tris=measure()
        assert row['id']==i and row['name']==name==bpy.context.scene.name and row['group']==group(i)
        assert all(abs(a-row['dimensions'][k])<.0001 for a,k in zip(dims,'xyz')),name
        assert center.length<.0001 and abs(max(dims)-target)<.0001,name
        minimum,maximum=(20000,40000) if target>=24 else (6000,15000) if target>=8 else (2000,5000)
        if i in CEILINGS:minimum,maximum=1,CEILINGS[i]
        assert tris==row['triangles'] and minimum<=tris<=maximum,(name,tris,minimum,maximum)
    print("Verified all 30 saved scenes: names, dimensions, centering, triangles and budgets.",flush=True)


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
    manifest=json.loads((ROOT/'manifest.json').read_text())
    with tempfile.TemporaryDirectory(prefix='.render-',dir=ROOT) as tmp:
        out=Path(tmp)
        density={}
        by_id={row['id']:row for row in manifest}
        from style_test import SUBJECTS,baseline
        for i in (0,*IDS):
            if i==0:vanguard()
            elif i in SUBJECTS:
                archive=out/'round-two.blend'
                baseline(by_id[i],archive)
                bpy.ops.wm.open_mainfile(filepath=str(archive))
            else:bpy.ops.wm.open_mainfile(filepath=str(ROOT/by_id[i]['file']))
            for key in ['overhead','three-quarter']:
                density[f"{i:02d}-{key}"]=photograph(i,key,out)
        before_dir=out/'before'
        before_dir.mkdir()
        original=out/'original.blend'
        for i in COMPARE:
            path=(ROOT/by_id[i]['file']).relative_to(SLOT).as_posix()
            ref=f'{ROUND_ONE}:{path}'
            blob=subprocess.check_output(['git','show',ref],cwd=SLOT)
            if blob.startswith(b'version https://git-lfs'):
                sha=next(line.split(b':')[1] for line in blob.splitlines() if line.startswith(b'oid sha256:'))
                blob=subprocess.check_output(['git','cat-file','--filters',ref],cwd=SLOT)
                assert hashlib.sha256(blob).hexdigest().encode()==sha,ref
            original.write_bytes(blob)
            bpy.ops.wm.open_mainfile(filepath=str(original))
            density[f'{i:02d}-before']=photograph(i,'overhead',before_dir)
            (before_dir/f'{i:02d}-overhead.png').replace(out/f'{i:02d}-before.png')
        (out/'density.json').write_text(json.dumps(density))
        subprocess.run([shutil.which('python'),str(ROOT/'sheets.py'),str(out)],check=True)


if __name__=='__main__':
    mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'all'
    if mode in ['all','build']:build()
    if mode in ['all','verify']:verify()
    if mode in ['all','render']:render()
