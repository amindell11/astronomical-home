"""Matched clay photography. XY for Shoal, XZ from +Y for the Bastion hangar."""
from math import pi
from pathlib import Path
import json,shutil,subprocess,sys,tempfile
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parent
OUT=ROOT/'renders/world-standard'
SCENERY=ROOT.parents[3]/'src/Asteroids3D/Assets/Visuals/Environment/Scenery'
ASSETS=[
    ('warship','Shoal capital warship',SCENERY/'Shoal/Capital Warship/Shoal Capital Warship Wreck.fbx',.755,'XY'),
    ('hangar','Bastion inhabited hangar',SCENERY/'Bastion/Stronghold/Inhabited Hangar Face.fbx',1,'+Y'),
    ('01','Lantern Rock',ROOT/'source/01-lantern-rock.blend',1,'XY'),
    ('13','Scrap Hauler',ROOT/'source/13-scrap-hauler.blend',1,'XY'),
    ('18','Chain Ferry',ROOT/'source/18-chain-ferry.blend',1,'XY')]


def load_asset(path,*,grey_glass=False):
    if path.suffix=='.fbx':
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    else:bpy.ops.wm.open_mainfile(filepath=str(path))
    scene=bpy.context.scene
    for o in list(scene.objects):
        if o.type in ['CAMERA','LIGHT']:bpy.data.objects.remove(o,do_unlink=True)
    meshes=[o for o in scene.objects if o.type=='MESH']
    bpy.context.view_layer.update()
    pts=[o.matrix_world@Vector(p) for o in meshes for p in o.bound_box]
    lo,hi=[Vector([fn(p[a] for p in pts) for a in range(3)]) for fn in (min,max)]
    mat=bpy.data.materials.new('Comparison grey')
    mat.use_nodes=True
    bsdf=mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Roughness'].default_value=1
    bsdf.inputs['Base Color'].default_value=(.42,.42,.42,1)
    if grey_glass:
        glass=mat.copy();glass.name='Neutral review glazing'
        pane=glass.node_tree.nodes.get('Principled BSDF')
        pane.inputs['Base Color'].default_value=(.115,.115,.115,1)
        pane.inputs['Roughness'].default_value=.42
    for o in meshes:
        slots=list(o.data.materials)
        panes=[p.index for p in o.data.polygons if grey_glass and p.material_index<len(slots) and slots[p.material_index]
               and slots[p.material_index].name.split('.')[0] in ('Roof glass','Glass','Work lamp lens')]
        if len(slots)==1 and slots[0] and slots[0].name.startswith('contour'):o.hide_render=True
        o.data.materials.clear();o.data.materials.append(mat)
        if panes:
            o.data.materials.append(glass)
            for index in panes:o.data.polygons[index].material_index=1
    return scene,lo,hi


def setup(scene,axis,res):
    data=bpy.data.cameras.new('Orthographic comparison')
    cam=bpy.data.objects.new('Review camera',data);scene.collection.objects.link(cam)
    cam.rotation_euler=(0,0,0) if axis=='XY' else (pi/2,0,pi)
    data.type='ORTHO';data.clip_end=2000;scene.camera=cam
    for energy,angles,shadows in [(3.2,(.75,-.5,0),True),(.5,(-.6,.6,0),False)]:
        light=bpy.data.lights.new('Clay light','SUN')
        light.energy=energy;light.use_shadow=shadows;light.angle=.02
        lamp=bpy.data.objects.new(light.name,light);scene.collection.objects.link(lamp)
        lamp.parent=cam;lamp.rotation_euler=angles
    scene.world=bpy.data.worlds.new('Comparison background');scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes['Background']
    bg.inputs[0].default_value=(.05,.06,.085,1);bg.inputs[1].default_value=2
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=24
    scene.view_settings.view_transform='Standard';scene.view_settings.look='None'
    scene.view_settings.exposure=0;scene.view_settings.gamma=1
    scene.render.resolution_x=res[0];scene.render.resolution_y=res[1];scene.render.resolution_percentage=100
    scene.render.film_transparent=False;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGB'
    return cam


HISTORY=[('e64cf9e60a89281611b58313d7bd12d81be8778d','e64cf9e60'),('636117e082c0900acd39379e79322b79bb482d32','636117e08')]
HISTORY_HEIGHT={'01':42.5,'13':7.0,'18':20.5}


def expose(scene,cam,path,point,height,scale,res):
    cam.location=point
    cam.data.ortho_scale=height/scale*res[0]/res[1]
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)


def history(work,res):
    from style_test import baseline
    rows={r['id']:r for r in json.loads((ROOT/'manifest.json').read_text())}
    for key in HISTORY_HEIGHT:
        r=rows[int(key)]
        for revision,short in HISTORY+[(None,'round6')]:
            if key=='18' and short=='e64cf9e60':continue
            path=ROOT/r['file']
            if revision:
                path=work/'history-source.blend'
                baseline(r,path,revision)
            scene,lo,hi=load_asset(path);cam=setup(scene,'XY',res)
            expose(scene,cam,work/f'{key}-history-{short}.png',Vector((0,0,hi.z+100)),HISTORY_HEIGHT[key],1,res)


def render(preview=False):
    OUT.mkdir(parents=True,exist_ok=True)
    res=(800,600) if preview else (1440,1080)
    with tempfile.TemporaryDirectory(dir=ROOT,prefix='.clay-') as tmp:
        work=Path(tmp);meta=[]
        for key,title,path,scale,axis in ASSETS:
            scene,lo,hi=load_asset(path);cam=setup(scene,axis,res)
            center=(lo+hi)/2;size=hi-lo;v=1 if axis=='XY' else 2
            fit=max(size.x*.75,size[v])*scale*1.13
            modes=[('whole',fit),('game',30),('close',9)]
            if key=='01':modes.append(('quay-close',9))
            for mode,height in modes:
                p=center.copy()
                if mode!='whole':
                    if key=='01':p.x,p.y={'game':(-2.0,.8),'close':(-12.26,.66),'quay-close':(13.8,5.40)}[mode]
                    if key=='18' and mode=='close':p.x,p.y=-5.55,4.03
                    if key=='warship':
                        p.x-=size.x*(.15 if mode=='game' else .31)
                        p.y+=size.y*(.05 if mode=='game' else .025)
                    if key=='hangar':p.z+=size.z*.125
                if axis=='XY':p.z=hi.z+100
                else:p.y=hi.y+100
                expose(scene,cam,work/f'{key}-{mode}.png',p,height,scale,res)
            meta.append(dict(key=key,name=title,fit=fit,history_height=HISTORY_HEIGHT.get(key)))
        history(work,res)
        (work/'meta.json').write_text(json.dumps(meta))
        subprocess.run([shutil.which('python'),str(ROOT/'world_sheet.py'),str(work),'preview' if preview else 'final'],check=True)
