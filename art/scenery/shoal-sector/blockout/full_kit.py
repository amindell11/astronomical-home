"""Round seven production entry point. Group names build and photograph that group."""
import sys,json,hashlib,subprocess,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(ROOT))
import bpy
import geometry as g
from style_test import baseline,original_stone,finish
from sector_build import ceiling,LENGTHS,verify_all

APPROVED='0dc2f4bf20234f9ff4d9122bf9ccccfa27f5fd52'
LOCKED=(13,18)
ORDER=('lantern','homes','ships','mining','wrecks','filler')


def populate_materials():
    g.materials.clear()
    for name,value in g.palette.items():
        mat=bpy.data.materials.get(name) or bpy.data.materials.new(name)
        mat.diffuse_color=(value,value,value,1);g.materials[name]=mat


def build_group(group,selected=None):
    rows=json.loads((ROOT/'manifest.json').read_text())
    if group=='homes':
        from kit_homes import HOMES as makers
    elif group=='ships':
        from kit_vessels import SHIPS as makers
    elif group=='mining':
        from kit_mining import MINES as makers
    elif group=='wrecks':
        from kit_wrecks import WRECKS as makers
    elif group=='filler':
        from kit_filler import FILLER as makers
    elif group=='lantern':
        from world_standard import lantern
        makers={1:lantern}
    else:raise ValueError(group)
    if selected is not None:makers={i:f for i,f in makers.items() if i in selected}
    with tempfile.TemporaryDirectory(prefix='.production-src-',dir=ROOT) as folder:
        for row in rows:
            i=row['id']
            if i not in makers:continue
            assert i not in LOCKED
            keep=set()
            if i==1:
                keep=original_stone(row,Path(folder))
            else:
                path=Path(folder)/'layout.blend';baseline(row,path,APPROVED)
                bpy.ops.wm.open_mainfile(filepath=str(path));populate_materials()
            makers[i]()
            staged=Path(folder)/Path(row['file']).name
            row.update(finish(row['name'],staged,ceiling(i),i!=1,keep))
            assert abs(max(row['dimensions'].values())-LENGTHS[i])<=.1*LENGTHS[i],row
            print('BUILT',i,row['name'],row['triangles'],flush=True)
        for row in rows:
            if row['id'] in makers:(Path(folder)/Path(row['file']).name).replace(ROOT/row['file'])
        manifest=Path(folder)/'manifest.json'
        manifest.write_text(json.dumps(rows,indent=2)+'\n')
        manifest.replace(ROOT/'manifest.json')


def verify_glazing():
    from math import degrees,acos
    from mathutils import Vector
    rows=json.loads((ROOT/'manifest.json').read_text())
    ids={1,2,3,4,5,6,7,8,14,15,16,19}
    total=0;least=24
    for row in rows:
        if row['id'] not in ids:continue
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
        scene=bpy.context.scene;deps=bpy.context.evaluated_depsgraph_get();occupancies=0
        for o in scene.objects:
            glass=[f for f in o.data.polygons if o.data.materials[f.material_index] and
                   o.data.materials[f.material_index].name.split('.')[0]=='Roof glass']
            if not glass:continue
            angles=[]
            for f in glass:
                normal=(o.matrix_world.to_3x3()@f.normal).normalized()
                angles.append(degrees(acos(min(1,abs(normal.z)))))
                a,b,c,d=[o.matrix_world@o.data.vertices[k].co for k in f.vertices]
                visible=0
                for u in [.12,.29,.46,.63,.80,.91]:
                    for v in [.18,.40,.68,.85]:
                        pt=a.lerp(b,u).lerp(d.lerp(c,u),v)
                        hit,_,_,idx,other,_=scene.ray_cast(deps,pt+Vector((0,0,60)),Vector((0,0,-1)))
                        visible+=hit and other==o and idx==f.index
                assert visible,(row['name'],o.name,'glazing obscured from overhead')
                least=min(least,visible)
            assert any(35<=a<=55 for a in angles) and min(angles)<1,(o.name,angles)
            total+=1;occupancies+=1
        assert occupancies,row['name']
    print(f'Overhead glazing verified on {total} occupied envelopes; minimum {least}/24 samples visible.')


def verify():
    verify_all()
    verify_glazing()
    slot=ROOT.parents[3]
    for row in json.loads((ROOT/'manifest.json').read_text()):
        if row['id'] in LOCKED:
            path=ROOT/row['file'];ref=APPROVED+':'+path.relative_to(slot).as_posix()
            committed=subprocess.check_output(['git','show',ref],cwd=slot)
            with path.open('rb') as f:sha=hashlib.file_digest(f,'sha256').hexdigest()
            if committed.startswith(b'version https://git-lfs'):
                assert b'oid sha256:'+sha.encode() in committed,ref
            else:assert hashlib.sha256(committed).hexdigest()==sha,ref
            print('BYTE IDENTICAL',row['id'],sha)


def main(args):
    from full_kit_views import render_group,render_index
    cmd=args[0] if args else 'all'
    if cmd=='build':
        for group in ORDER:build_group(group,set(map(int,args[1:])) if args[1:] else None)
    elif cmd=='verify':verify()
    elif cmd=='index':render_index()
    elif cmd=='render':
        for group in args[1:] or ORDER:render_group(group)
        if len(args)==1:render_index()
    elif cmd in ORDER:
        build_group(cmd);render_group(cmd)
    elif cmd=='all':
        for group in ORDER:build_group(group);render_group(group)
        render_index();verify()
    else:raise ValueError(cmd)


if __name__=='__main__':main(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
