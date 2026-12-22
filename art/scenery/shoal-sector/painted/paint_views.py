"""Render Blender paint proofs with the prefab's reference material remaps."""
import bpy,sys,re,tempfile,subprocess,shutil
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True;sys.path.insert(0,str(ROOT.parent/'blockout'))
from world_compare import setup,ASSETS
from full_kit_views import CLOSE,GAME
RENDER=ROOT/'renders'
SHIP=ASSETS[0][2]
VISUALS=SHIP.parents[4]
CANVAS=VISUALS/'Environment/Stations/Armory/Shoal'
SUBJECTS=[('Warship foredeck',None),('Bastion hangar','bastion'),('Lantern Rock',1),
          ('Lantern Rock','southeast'),('Chain Ferry',18),('Warship machinery',None),('Houseboat',14),('Scrap Bales',31)]


def bastion():
    path=ASSETS[1][2]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    m=bpy.data.materials.new('Bastion painted comparison');m.use_nodes=True
    nodes=m.node_tree.nodes;wire=m.node_tree.links.new;bs=nodes.get('Principled BSDF')
    def texture(key):
        n=nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(path.parent/f'Bastion_{key}.png'))
        if key!='Base':n.image.colorspace_settings.name='Non-Color'
        return n.outputs['Color']
    mix=nodes.new('ShaderNodeMixRGB');wire(texture('Base'),mix.inputs[1]);mix.inputs[2].default_value=(.010,.012,.017,1)
    strength=nodes.new('ShaderNodeMath');strength.operation='MULTIPLY';wire(texture('Ink'),strength.inputs[0])
    strength.inputs[1].default_value=.6;wire(strength.outputs[0],mix.inputs[0]);wire(mix.outputs[0],bs.inputs['Base Color'])
    wire(texture('Emission'),bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=.4
    bs.inputs['Roughness'].default_value=.91
    for ob in bpy.context.scene.objects:
        if ob.type=='MESH':ob.data.materials.clear();ob.data.materials.append(m)


def reference():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(SHIP),use_image_search=False)
    materials={};images={}
    for folder in (SHIP.parent,CANVAS):
        for path in folder.glob('*.meta'):
            guid=re.search(r'^guid: (\w+)',path.read_text(),re.M)
            if guid:
                dest=path.with_suffix('')
                if dest.suffix=='.png':images[guid[1]]=dest
                if dest.suffix=='.mat':materials[guid[1]]=dest
    remaps=dict(re.findall(r'      name: ([^\n]+)\n    second: \{fileID: 2100000, guid: (\w+)',Path(str(SHIP)+'.meta').read_text()))
    for ob in bpy.context.scene.objects:
        if ob.type=='MESH' and all(m and m.name.lower().startswith('contour') for m in ob.data.materials):
            ob.hide_render=True
    for mat in list(bpy.data.materials):
        guid=remaps.get(mat.name)
        if not guid or guid not in materials:continue
        definition=materials[guid].read_text()
        mat.use_nodes=True;n=mat.node_tree.nodes;n.clear();link=mat.node_tree.links.new
        out=n.new('ShaderNodeOutputMaterial');bs=n.new('ShaderNodeBsdfPrincipled')
        bs.inputs['Roughness'].default_value=.91;link(bs.outputs[0],out.inputs[0])
        base=re.search(r'- _BaseMap:\s+m_Texture: \{fileID: 2800000, guid: (\w+)',definition)
        if base:
            tex=n.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(images[base[1]]),check_existing=True)
            link(tex.outputs[0],bs.inputs['Base Color'])
            if mat.name=='Salvage Marker':
                link(tex.outputs[0],bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=.35
        else:
            col=n.new('ShaderNodeRGB');col.outputs[0].default_value=(.15,.18,.14,1)
            last=col.outputs[0]
            for slot,rgb in (('Shadow',(.025,.023,.016)),('Light',(.40,.34,.25)),('Ink',(.02,.015,.011))):
                g=re.search(r'- _Paint'+slot+r'Map:\s+m_Texture: \{fileID: 2800000, guid: (\w+)',definition)
                if not g:continue
                tex=n.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(images[g[1]]));tex.image.colorspace_settings.name='Non-Color'
                mix=n.new('ShaderNodeMixRGB');link(tex.outputs[0],mix.inputs[0]);link(last,mix.inputs[1]);mix.inputs[2].default_value=(*rgb,1);last=mix.outputs[0]
            link(last,bs.inputs['Base Color'])


def main():
    RENDER.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        tmp=Path(d)
        for j,(name,i) in enumerate(SUBJECTS):
            if i=='bastion':bastion()
            elif i:bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')))
            else:reference()
            scene=bpy.context.scene
            points=[o.matrix_world@Vector(v) for o in scene.objects if o.type=='MESH' for v in o.bound_box]
            lo,hi=[Vector([fn(v[a] for v in points) for a in range(3)]) for fn in (min,max)]
            cam=setup(scene,'+Y' if i=='bastion' else 'XY',(1440,1080));scale=1 if i else ASSETS[0][3]
            print('REVIEW BOUNDS',name,tuple(lo),tuple(hi),flush=True)
            for height in (30,9):
                p=(lo+hi)*.5;p.z=hi.z+100
                if i==1:p.x,p.y=(GAME if height==30 else CLOSE)[1]
                if i=='southeast':p.x,p.y=(7,-4) if height==30 else (10,-8)
                if i=='bastion':
                    p.x=lo.x+(hi.x-lo.x)*.43
                    p.z=hi.z-(hi.z-lo.z)*(.34 if height==30 else .12)
                    p.y=hi.y+100
                if i==18 and height==9:p.x,p.y=CLOSE[18]
                if not i:
                    p.x+=(hi.x-lo.x)*((-.15 if height==30 else -.31) if j==0 else .15)
                    p.y+=(hi.y-lo.y)*.025
                cam.location=p;cam.data.ortho_scale=height/scale*4/3
                scene.render.filepath=str(tmp/f'{j}-{height}.png');bpy.ops.render.render(write_still=True)
            if i==18:
                for float_id,part in enumerate(('Guide access hood','Recovered power cassette')):
                    p=scene.objects[part].matrix_world.translation.copy();p.z=hi.z+100
                    cam.location=p;cam.data.ortho_scale=9*4/3
                    scene.render.filepath=str(tmp/f'float-{float_id}.png');bpy.ops.render.render(write_still=True)
        subprocess.run([shutil.which('python'),str(ROOT/'paint_sheets.py'),str(tmp)],check=True)

if __name__=='__main__':main()
