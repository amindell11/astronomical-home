"""Orthographic studio views. The 30-unit game frame uses an exact vertical field of view."""
from math import radians,cos,sin,atan2
from pathlib import Path
import json
import shutil
import subprocess
import tempfile

import bpy
from mathutils import Vector,Matrix,Quaternion
import build as kit
from style_test import ROOT,baseline,SUBJECTS,ROUND_THREE
from working_modules import MODULES,X,Y,Z

OUT=ROOT/'renders/style-test'
OVER=Quaternion((1,0,0,0))
THREE=Vector((.32,-.85,.84)).normalized().to_track_quat('Z','Y')


def pack(path):
    scene=bpy.context.scene
    bpy.ops.object.select_all(action='DESELECT')
    obs=[o for o in scene.objects if o.type=='MESH']
    for obj in obs:obj.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
    bpy.ops.object.join()
    obj=bpy.context.view_layer.objects.active
    world=obj.matrix_world.copy()
    obj.data.transform(world)
    obj.matrix_world=Matrix.Identity(4)
    obj.name='Review mesh'
    bpy.data.libraries.write(str(path),{obj},compress=True)


def instance(path,pos=(0,0,0),az=0):
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        dst.objects=['Review mesh']
    obj=dst.objects[0]
    bpy.context.scene.collection.objects.link(obj)
    obj.location=pos
    obj.rotation_euler.z=radians(az)
    return obj


def camera(center,rotation,width,px,py):
    scene=bpy.context.scene
    scene.render.resolution_x=px
    scene.render.resolution_y=py
    scene.render.resolution_percentage=100
    data=bpy.data.cameras.new("Orthographic")
    obj=bpy.data.objects.new("Review camera",data)
    scene.collection.objects.link(obj)
    data.type='ORTHO'
    data.ortho_scale=width
    data.clip_end=300
    obj.location=Vector(center)+(rotation@Z)*85
    obj.rotation_euler=rotation.to_euler()
    scene.camera=obj


def photo(path,center,rot,width,px=1600,py=900,transparent=True):
    scene=bpy.context.scene
    camera(center,rot,width,px,py)
    scene.render.engine='CYCLES'
    pref=bpy.context.preferences.addons['cycles'].preferences
    try:
        pref.compute_device_type='OPTIX'
        devices=pref.get_devices_for_type('OPTIX')
        if any(d.type=='OPTIX' for d in devices):
            for d in devices:d.use=d.type=='OPTIX'
            scene.cycles.device='GPU'
    except TypeError:pass
    scene.cycles.samples=8
    if hasattr(scene.cycles,'denoising_use_gpu'):scene.cycles.denoising_use_gpu=True
    scene.cycles.use_denoising=True
    scene.render.threads_mode='AUTO'
    scene.render.film_transparent=transparent
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    scene.view_settings.view_transform='AgX'
    scene.world=bpy.data.worlds.new('Studio fill')
    scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value=(.40,.40,.40,1)
    bg.inputs['Strength'].default_value=.37
    for mat in bpy.data.materials:
        col=mat.diffuse_color[:]
        mat.use_nodes=True
        shader=mat.node_tree.nodes.get('Principled BSDF')
        if not shader:continue
        shader.inputs['Base Color'].default_value=col
        shader.inputs['Metallic'].default_value=.0 if mat.name.startswith('Basalt') else .22
        shader.inputs['Roughness'].default_value=.81 if mat.name.startswith('Basalt') else .58
        if mat.name.startswith('Glass'):
            shader.inputs['Emission Color'].default_value=col
            shader.inputs['Emission Strength'].default_value=.24
    for name,direction,energy,angle in [('Key',(-.54,-.67,1),3.0,12),('Rim',(.76,1,.63),1.22,18)]:
        data=bpy.data.lights.new(name,'SUN')
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        data.energy=energy
        data.angle=radians(angle)
        obj.rotation_euler=Vector(direction).to_track_quat('Z','Y').to_euler()
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def render(comparison_only=False):
    OUT.mkdir(exist_ok=True,parents=True)
    rows={r['id']:r for r in json.loads((ROOT/'manifest.json').read_text())}
    with tempfile.TemporaryDirectory(prefix='.style-render-',dir=ROOT) as temp:
        work=Path(temp)
        if not comparison_only:
            kit.vanguard()
            pack(work/'vanguard.blend')
            for key in MODULES:
                bpy.ops.wm.open_mainfile(filepath=str(ROOT/'modules'/f'{key}.blend'))
                pack(work/f'{key}.blend')
        pair_heights={}
        for i in SUBJECTS:
            row=rows[i]
            baseline(row,work/'prior.blend',ROUND_THREE)
            bpy.ops.wm.open_mainfile(filepath=str(work/'prior.blend'))
            pair_heights[i]=max(kit.measure()[0].y,row['dimensions']['y'])
            pack(work/f'before-{i}.blend')
            bpy.ops.wm.open_mainfile(filepath=str(ROOT/row['file']))
            if i==1:stations=json.loads(bpy.context.scene['review_stations'])
            pack(work/f'after-{i}.blend')
        output=[]
        for i in SUBJECTS:
            w={1:49,13:9,14:8,15:5.3}[i]
            for version in ['before','after']:
                clear()
                instance(work/f'{version}-{i}.blend')
                photo(work/f'{version}-{i}.png',(0,0,0),OVER,w,1050,max(415,round(1050*pair_heights[i]/w)+54))
        if comparison_only:
            subprocess.run([shutil.which('python'),str(ROOT/'style_sheets.py'),str(work),'--compare-only'],check=True)
            return
        for angle,rot in [('overhead',OVER),('three-quarter',THREE)]:
            right,up=rot@X,rot@Y
            for i,w in [(13,12.1),(14,10.8),(15,8.0)]:
                clear()
                instance(work/f'after-{i}.blend',-right*w*.105)
                vpos=right*w*.344-up*w*.075
                instance(work/'vanguard.blend',vpos)
                key=f'{i:02d}-{angle}'
                photo(work/f'{key}.png',(0,0,0),rot,w,1600,760)
                output.append((key,rows[i]['name'],angle,w,[(.844,.95,'Vanguard  /  2 u')]))
            clear()
            labels=[]
            for j,(key,(name,*_)) in enumerate(MODULES.items()):
                sx=(-.33,0,.33)[j%3];sy=.16 if j<3 else -.100
                instance(work/f'{key}.blend',right*(sx*11.4)+up*(sy*11.4)-Z*.37)
                labels.append((.5+sx,.055 if j<3 else .545,name))
            vpos=right*(.375*11.4)-up*(.211*11.4)
            # The reference is placed below the grid and turned across the narrow footer.
            instance(work/'vanguard.blend',vpos,90)
            labels.append((.708,.94,'Vanguard  /  2 u'))
            key='modules-'+angle
            photo(work/f'{key}.png',(0,0,0),rot,11.4,1600,914)
            output.append((key,'Habitat and utility modules',angle,11.4,labels))
            for station,title in [('main','Lantern Rock  /  west residential district'),('dock','Lantern Rock  /  freight wharf'),('plant','Lantern Rock  /  power and water bench')]:
                ox,oy,z,az=stations[station]
                normal=Vector((-sin(radians(az)),cos(radians(az)),0))
                center=Vector((ox,oy,z+.32))+normal*.52
                # Both close-ups look from inside the hollow toward the selected working face.
                view=OVER if angle=='overhead' else (-normal*.93+Z*.96).to_track_quat('Z','Y')
                clear()
                instance(work/'after-1.blend')
                width={'main':17.2,'dock':12.7,'plant':11.7}[station]
                side=.35 if station=='main' else -.35
                vpos=center+(view@X)*width*side-(view@Y)*width*.18+(view@Z)*4.3
                instance(work/'vanguard.blend',vpos,az+3)
                key=f'lantern-{station}-{angle}'
                photo(work/f'{key}.png',center,view,width,1600,1060)
                sx=.5+(vpos-center).dot(view@X)/width
                sy=.5-(vpos-center).dot(view@Y)/width*1600/1060
                label_x=sx
                label_y=min(.956,sy+.15)
                output.append((key,title,angle,width,[(label_x,label_y,'Vanguard  /  2 u')]))
        for frame,center in [('game-frame',(2.8,-.05,0)),('game-frame-main',stations['main'][:3])]:
            clear()
            instance(work/'after-1.blend')
            instance(work/'after-13.blend',(20,-1.8,.7),-12)
            instance(work/'after-14.blend',(-.45,.35,1.5),10)
            instance(work/'after-15.blend',(10.1,.50,2.3),-20)
            instance(work/'vanguard.blend',(4.95,-2.5,4),-15)
            photo(work/f'{frame}.png',center,OVER,30*1920/1080,1920,1080)
        (work/'captions.json').write_text(json.dumps(output),encoding='utf-8')
        subprocess.run([shutil.which('python'),str(ROOT/'style_sheets.py'),str(work)],check=True)
