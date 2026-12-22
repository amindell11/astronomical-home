"""Round five. Run build.py using -- build, verify, render, or a group name."""
import json
from pathlib import Path
import tempfile
import bpy
import bmesh
from mathutils import Matrix,Vector
import build as kit
import geometry as g
from style_test import baseline,finish,original_stone
from settlement_terraces import fit_terraces
from working_modules import MODULES
from sector_work import rock_shell
ROOT=kit.ROOT
ROUND_FOUR='e64cf9e60a89281611b58313d7bd12d81be8778d'
GROUPS=('homes','mining','ships','wrecks')
LENGTHS=dict(zip(kit.IDS,[t for _,t,_ in kit.ROSTER]))
UNCHANGED={13,14,15}


def ceiling(i):
    size=LENGTHS[i]
    return 60000 if size>=24 else 25000 if size>=8 else 10000


def trim_settlement():
    # Preserve hard junctions; spend fewer faces on buried rock and small cylindrical fittings.
    pending=[]
    for o in list(bpy.context.scene.objects):
        n=sum(len(f.vertices)-2 for f in o.data.polygons)
        if n<26 or o.name.startswith(('Continuous deck','Walkway deck','Threshold','Stair tread')):continue
        bm=bmesh.new();bm.from_mesh(o.data)
        bmesh.ops.dissolve_limit(bm,angle_limit=.018,verts=bm.verts[:],edges=bm.edges[:],use_dissolve_boundaries=False)
        bm.to_mesh(o.data);bm.free()
        rock=any(m and m.name=='Basalt' for m in o.data.materials)
        if n<48 and not rock:continue
        mod=o.modifiers.new('Game-scale silhouette','DECIMATE')
        mod.ratio=.43 if rock else .69
        if o.name.startswith('Drill-and-split'):mod.ratio=.57
        pending.append((o,mod))
    graph=bpy.context.evaluated_depsgraph_get()
    replacements=[bpy.data.meshes.new_from_object(o.evaluated_get(graph)) for o,_ in pending]
    for (o,mod),data in zip(pending,replacements):
        o.modifiers.remove(mod);old=o.data;o.data=data
        if old.users==0:bpy.data.meshes.remove(old)


def build_group(group):
    from sector_homes import hall,prospect,relay,family_pair,grow,play
    makers={2:hall,3:prospect,4:relay,5:family_pair,6:grow,7:play}
    if group in ['mining','ships']:
        from sector_industry import MINING
        makers.update(MINING)
    if group=='wrecks':
        from sector_wrecks import WRECKS
        makers.update(WRECKS)
    rows=json.loads((ROOT/'manifest.json').read_text())
    with tempfile.TemporaryDirectory(prefix='.kit-build-',dir=ROOT) as tmp:
        folder=Path(tmp)
        if group=='homes':
            module_rows=json.loads((ROOT/'modules/manifest.json').read_text())
            for row in module_rows:
                key=Path(row['file']).stem
                if key not in ['long-hab','crew-container','cut-fuselage']:continue
                g.reset(0);MODULES[key][1]()
                row.update(finish(row['name'],ROOT/row['file'],4000,False))
            (ROOT/'modules/manifest.json').write_text(json.dumps(module_rows,indent=2)+'\n')
        for r in rows:
            i=r['id']
            if r['group']!=group or i in UNCHANGED:continue
            if i==1:
                original_stone(r,folder)
                focus=fit_terraces()
                bpy.context.scene['review_stations']=json.dumps(focus)
                trim_settlement()
            else:
                if i in [3,4,5,6,10,11]:
                    original=folder/'rock.blend';baseline(r,original,ROUND_FOUR);rock_shell(original)
                elif i in [8,18,19]:
                    original=folder/'original.blend';baseline(r,original,ROUND_FOUR)
                    bpy.ops.wm.open_mainfile(filepath=str(original))
                    g.materials.clear()
                    for name,value in g.palette.items():
                        mat=bpy.data.materials.get(name) or bpy.data.materials.new(name)
                        mat.diffuse_color=(value,value,value,1);g.materials[name]=mat
                else:g.reset(i*151)
                makers[i]()
            r.update(finish(r['name'],ROOT/r['file'],ceiling(i)))
            assert .90*LENGTHS[i]<=max(r['dimensions'].values())<=1.10*LENGTHS[i],(i,r['dimensions'])
    (ROOT/'manifest.json').write_text(json.dumps(rows,indent=2)+'\n')


def verify_all():
    rows=json.loads((ROOT/'manifest.json').read_text())
    assert {r['id'] for r in rows}==set(kit.IDS)
    modules=json.loads((ROOT/'modules/manifest.json').read_text())
    for r in rows+modules:
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/r['file']))
        dims,c,tris=kit.measure()
        assert r['name']==bpy.context.scene.name and tris==r['triangles'],r
        assert all(abs(d-r['dimensions'][k])<.0001 for d,k in zip(dims,'xyz')),r
        assert all(o.type=='MESH' and o.rigid_body is None for o in bpy.context.scene.objects)
        if 'id' in r:
            i=r['id']
            assert c.length<.00015 and abs(max(dims)-LENGTHS[i])<=LENGTHS[i]*.10 and tris<=ceiling(i),r
        else:assert tris<=4000
    print('Verified 30 scenery pieces and six library modules.',flush=True)
