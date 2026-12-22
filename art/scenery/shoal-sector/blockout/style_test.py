"""Rebuild only the four style-test subjects, the module library and the test renders."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(ROOT))
import hashlib
import json
import subprocess
import tempfile

import bpy
import bmesh
from mathutils import Matrix,Vector,Quaternion
import geometry as g
import build as kit
from working_modules import MODULES
from working_ships import scrap_hauler,family_freighter,tug
from settlement_terraces import fit_terraces

ROUND_TWO='1e5132340e2089708f16ed16e0e07a896d2dc59c'
ROUND_THREE='560eed80edb216a749d19c2c2ad8aeda16940eb8'
SUBJECTS={1:None,13:scrap_hauler,14:family_freighter,15:tug}
CEILINGS={1:90000,13:14000,14:14000,15:14000}


def baseline(row,path,revision=ROUND_TWO):
    rel=(ROOT/row['file']).relative_to(kit.SLOT).as_posix()
    head=subprocess.check_output(['git','rev-parse','HEAD'],cwd=kit.SLOT,text=True).strip()
    ref=f'{"HEAD" if head==revision else revision}:{rel}'
    payload=subprocess.check_output(['git','show',ref],cwd=kit.SLOT)
    if payload.startswith(b'version https://git-lfs'):
        sha=next(l.split(b':')[1] for l in payload.splitlines() if l.startswith(b'oid sha256:'))
        payload=subprocess.check_output(['git','cat-file','--filters',ref],cwd=kit.SLOT)
        assert hashlib.sha256(payload).hexdigest().encode()==sha
    path.write_bytes(payload)


def original_stone(row,folder):
    src=folder/'round-three.blend'
    baseline(row,src,ROUND_THREE)
    bpy.ops.wm.open_mainfile(filepath=str(src))
    for o in list(bpy.context.scene.objects):
        if not any(m and m.name=='Basalt' for m in o.data.materials):
            bpy.data.objects.remove(o,do_unlink=True)
    g.materials.clear()
    for name,v in g.palette.items():
        if name not in bpy.data.materials:
            m=bpy.data.materials.new(name)
            m.diffuse_color=(v,v,v,1)
        g.materials[name]=bpy.data.materials[name]
    return {o.name for o in bpy.context.scene.objects}


def finish(name,filepath,ceiling,center=True,preserved=()):
    bpy.context.view_layer.update()
    dims,origin,tris=kit.measure()
    assert tris<=ceiling,(name,tris,ceiling)
    offset=origin if center else Vector()
    for obj in bpy.context.scene.objects:
        if obj.name in preserved:continue
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        bm.to_mesh(obj.data)
        bm.free()
        lo,hi=kit.bounds([v.co for v in obj.data.vertices])
        local=(lo+hi)*.5
        obj.data.transform(Matrix.Translation(-local))
        obj.location+=local-offset
        obj.data.update()
    bpy.context.view_layer.update()
    dims,origin,tris=kit.measure()
    scene=bpy.context.scene
    scene.name=name
    scene.unit_settings.system='METRIC'
    scene.render.engine='BLENDER_WORKBENCH'
    kit.shading(scene.display.shading)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.overlay.show_overlays=False
                space.shading.type='SOLID'
                kit.shading(space.shading)
                space.region_3d.view_distance=max(dims)*1.35
                space.region_3d.view_perspective='ORTHO'
                space.region_3d.view_rotation=Quaternion((1,0,0,0))
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(filepath),compress=True)
    return dict(dimensions=dict(zip('xyz',[round(v,4) for v in dims])),triangles=tris)


def generate():
    rows=json.loads((ROOT/'manifest.json').read_text())
    modules=[]
    folder=ROOT/'modules'
    folder.mkdir(exist_ok=True)
    for key,(name,make,_,_,pop) in MODULES.items():
        g.reset(0)
        make()
        relative=f'modules/{key}.blend'
        metrics=finish(name,ROOT/relative,4000,False)
        modules.append(dict(name=name,file=relative,berths=pop,**metrics))
    (folder/'manifest.json').write_text(json.dumps(modules,indent=2)+'\n')
    with tempfile.TemporaryDirectory(prefix='.style-src-',dir=ROOT) as work:
        for row in rows:
            i=row['id']
            if i not in SUBJECTS:continue
            preserved=set()
            if i==1:
                preserved=original_stone(row,Path(work))
                focus=fit_terraces()
                bpy.context.scene['review_stations']=json.dumps(focus)
                assert 60<=bpy.context.scene['berths']<=100
            else:
                g.reset(i)
                SUBJECTS[i]()
            row.update(finish(row['name'],ROOT/row['file'],CEILINGS[i],i!=1,preserved))
    (ROOT/'manifest.json').write_text(json.dumps(rows,indent=2)+'\n')


def verify():
    rows=json.loads((ROOT/'manifest.json').read_text())
    items=[(r,CEILINGS[r['id']]) for r in rows if r['id'] in SUBJECTS]
    items.extend((r,4000) for r in json.loads((ROOT/'modules/manifest.json').read_text()))
    for row,cap in items:
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
        dims,center,tris=kit.measure()
        assert all(abs(dim-row['dimensions'][ax])<.0001 for dim,ax in zip(dims,'xyz')),row
        assert tris==row['triangles']<=cap,row
        if 'id' in row:
            assert center.length<.0001,(row['name'],center)
    print("Verified four revised props and six modules.",flush=True)


if __name__=='__main__':
    mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'all'
    if mode in ['build','all']:generate()
    if mode in ['verify','all']:verify()
    if mode in ['render','compare','all']:
        from style_cameras import render
        render(comparison_only=mode=='compare')
