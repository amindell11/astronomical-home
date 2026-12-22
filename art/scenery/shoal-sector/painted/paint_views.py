"""Render Blender paint proofs with the prefab's reference material remaps."""
import bpy,sys,re,tempfile,subprocess,shutil,json
import numpy as np
from pathlib import Path
from mathutils import Vector,Quaternion

ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True;sys.path[:0]=[str(ROOT),str(ROOT.parent/'blockout')]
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


def locale_rig(scene,cam,locale):
    # Unity forward projects to -Z in the authoring camera basis.
    lighting={
        'CoralSunset':[((.9360318,.27886012,.20735179,.055559754),(1,1,1),1.15,1.68),
                       ((.29613742,-.052217018,.9392278,.16561121),(1,1,1),.35,.85)],
        'CopperTurquoise':[((-.09746805,-.6178801,-.12159672,.770674),(1,.93,.84),5.5,.43),
                           ((.6819984,-.0000064,.73135376,-.0000060),(1,.74,.42),3.5,.40)]}
    lights=[o for o in scene.objects if o.type=='LIGHT' and o.parent==cam]
    for ob,(rotation,color,power,preview_scale) in zip(lights,lighting[locale]):
        ray=Quaternion(rotation)@Vector((0,0,1))
        ob.rotation_euler=Vector((ray.x,ray.y,-ray.z)).to_track_quat('-Z','Y').to_euler()
        ob.data.color=color;ob.data.energy=power*preview_scale
    copper=locale=='CopperTurquoise'
    bg=scene.world.node_tree.nodes['Background']
    bg.inputs[0].default_value=(.28,.22,.25,1) if copper else (.24,.24,.24,1)
    bg.inputs[1].default_value=.40 if copper else .62
    scene.render.film_transparent=True;scene.render.image_settings.color_mode='RGBA'


def sky_image(tmp,locale):
    slug='coral-sunset' if locale=='CoralSunset' else 'copper-turquoise'
    path=VISUALS/'Locales/Flat/Generated'/(slug+'-final.exr')
    img=bpy.data.images.load(str(path));img.scale(768,768)
    raw=np.empty(768*768*4,dtype='f');img.pixels.foreach_get(raw)
    # Use the locale painting as a subdued backdrop for inspection.
    gain=(.22,.055,.078) if locale=='CoralSunset' else (.27,.81,1.06)
    linear=np.maximum(0,raw.reshape(768,768,4)[::-1,:,:3]*gain)
    if locale=='CopperTurquoise':
        cool=np.clip((linear[:,:,2]-linear[:,:,0])/(linear[:,:,2]+linear[:,:,0]+.01),0,1)
        linear[:,:,1]*=1+.63*cool
    srgb=np.where(linear<.0031308,linear*12.92,1.055*linear**(1/2.4)-.055)
    np.save(tmp/(locale+'.npy'),np.uint8(255*np.clip(srgb,0,1)))


def player_stencils(row,group,tmp):
    from mathutils import Matrix
    from mathutils.geometry import intersect_point_tri_2d
    from homestead_paint import EXPORT
    scene=bpy.context.scene;records=json.loads(scene['paint_stencils'])
    if not records:return []
    material=bpy.data.materials[group.material]
    atlas_side=next(node.image.size[0] for node in material.node_tree.nodes if node.type=='TEX_IMAGE' and node.label=='Base')
    for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=str(EXPORT/(row['name']+'.fbx')),use_image_search=False)
    ob,=[obj for obj in scene.objects if obj.type=='MESH']
    mesh=ob.data;mesh.materials.clear();mesh.materials.append(material);mesh.calc_loop_triangles()
    cam=setup(scene,'+Y',(600,400));layer=mesh.uv_layers['PaintUV'].data
    axis=Vector((0,1,0));verified=[]
    for i,part,text,u,v,size,*directions in records:
        if text=='HALL':
            # The frozen source records the old slanted paint; locate the square texture on the FBX.
            xyz=Vector((-10.505,60,-.015))
            hit,pt,_,face,_,_=scene.ray_cast(bpy.context.evaluated_depsgraph_get(),xyz,-axis)
            assert hit
            f=mesh.polygons[face]
            A,B,C=[ob.matrix_world@mesh.vertices[k].co for k in f.vertices]
            a,b,c=[layer[k].uv.copy() for k in f.loop_indices]
            from_world=np.linalg.pinv(np.array([B-A,C-A]))@np.array([b-a,c-a])
            u,v=np.asarray(a)+np.asarray(pt-A)@from_world
            dirs=np.array([[-1,0,0],[0,0,1]])@from_world
            directions=[dirs/np.linalg.norm(dirs,axis=1)[:,None]]
        target=Vector((u,v));hits=[]
        for tri in mesh.loop_triangles:
            a,b,c=[layer[k].uv.copy() for k in tri.loops]
            delta=np.array([b-a,c-a])
            if not intersect_point_tri_2d(target,a,b,c) or abs(np.linalg.det(delta))<1.e-13:continue
            A,B,C=[ob.matrix_world@mesh.vertices[k].co for k in tri.vertices]
            basis=np.linalg.solve(delta,np.array([B-A,C-A]))
            pos=A+Vector(np.array(target-a)@basis);hits.append((pos.y,pos,basis))
        _,pos,basis=max(hits,key=lambda h:h[0])
        if directions:basis=np.asarray(directions[0])@basis
        R,U=map(Vector,basis);assert R.cross(U).dot(axis)>0,(row['name'],text,'reflected')
        R.y=0;R.normalize();up=axis.cross(R)
        cam.rotation_euler=Matrix((R,up,axis)).transposed().to_euler();cam.location=pos+axis*90
        cam.data.ortho_scale=max(1.1,np.linalg.norm(basis[0])*size/atlas_side*(len(text)*.63+1.05))
        near=scene.ray_cast(bpy.context.evaluated_depsgraph_get(),cam.location,-axis)
        assert near[0] and (near[1]-pos).length<.04,(text,'obscured')
        scene.render.filepath=str(tmp/f'stencil-{i}.png');bpy.ops.render.render(write_still=True)
        verified.append((i,row['name'],part,text))
        print('PLAYER-SIDE',text,part,flush=True)
    return verified


def group_views(group):
    from homestead_paint import BLOCK
    rows=[r for r in json.loads((BLOCK/'manifest.json').read_text()) if r['id'] in group.ids]
    subjects=[('Shoal capital warship',0),('Bastion hangar',-1),('Lantern Rock',1)]+[(r['name'],r['id']) for r in rows]
    if group.name=='SmallCraft':
        subjects=[('Shoal capital warship',0),('Lantern Rock',1),('Houseboat',14),('Scrap Bales',31)]+[(r['name'],r['id']) for r in rows]
    if group.name=='Wrecks':subjects=[('Capital warship / torn bow',0),('Capital warship / tank bay',-2)]+[(r['name'],r['id']) for r in rows]
    if group.name=='Mining':subjects.append(('Meeting Hall',2))
    locales=('CoralSunset','CopperTurquoise')
    with tempfile.TemporaryDirectory(dir=ROOT) as d:
        tmp=Path(d)
        marks=[]
        for locale in locales:sky_image(tmp,locale)
        for j,(name,i) in enumerate(subjects):
            if i in (0,-2):reference()
            elif i==-1:bastion()
            else:bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')))
            scene=bpy.context.scene
            points=[o.matrix_world@Vector(v) for o in scene.objects if o.type=='MESH' for v in o.bound_box]
            lo,hi=[Vector([fn(v[k] for v in points) for k in range(3)]) for fn in (min,max)]
            cam=setup(scene,'+Y' if i==-1 else 'XY',(1280,960))
            for locale in locales:
                locale_rig(scene,cam,locale)
                for height in (30,9):
                    pos=(lo+hi)*.5;pos.z=hi.z+100
                    if group.name=='Wrecks' and i in (0,-2):
                        pos.x+=(hi.x-lo.x)*((-.28 if height==30 else -.31) if i==0 else -.15)
                        pos.y+=(hi.y-lo.y)*.025
                    elif i==0:
                        pos.x+=(hi.x-lo.x)*(.13 if height==30 else .15);pos.y+=(hi.y-lo.y)*.025
                    elif i==-1:
                        pos.x=lo.x+(hi.x-lo.x)*.43;pos.z=hi.z-(hi.z-lo.z)*(.34 if height==30 else .12);pos.y=hi.y+100
                    elif i==1:pos.x,pos.y=(GAME if height==30 else CLOSE)[1]
                    elif i==4 and height==9:
                        cabin=scene.objects['Radio watch and switchgear'].matrix_world.translation
                        pos.x,pos.y=cabin.x+.58,cabin.y+.55
                    elif height==9 and i==19:pos.x,pos.y=1.2,-2.5
                    elif height==9 and i==20:pos.x,pos.y=.2,.0
                    elif height==9:pos.x,pos.y=(10.8,.0) if i==2 else CLOSE.get(i,(0,0))
                    cam.location=pos;cam.data.ortho_scale=height*4/3/(ASSETS[0][3] if i in (0,-2) else 1)
                    scene.render.filepath=str(tmp/f'{locale}-{j}-{height}.png')
                    bpy.ops.render.render(write_still=True)
                if i==20:
                    for key,x in (('stern',-7.8),('spine',.2),('bow',8.0)):
                        cam.location=(x,0,hi.z+100);cam.data.ortho_scale=12
                        scene.render.filepath=str(tmp/f'{locale}-hulk-{key}.png');bpy.ops.render.render(write_still=True)
                if i==30:
                    cam.location=(0,0,hi.z+100);cam.data.ortho_scale=40
                    for k,dx,dy in ((0,0,0),(1,.5,.5)):
                        cam.location=(dx/32,dy/32,hi.z+100)
                        scene.render.filepath=str(tmp/f'{locale}-net-phase-{k}.png')
                        bpy.ops.render.render(write_still=True)
                if i==8:
                    for key,part in [('winder','Winding drum'),('shaft','Shaft collar'),('chute','Chute lip')]:
                        center=scene.objects[part].matrix_world.translation
                        cam.location=(center.x,center.y,hi.z+100);cam.data.ortho_scale=12
                        scene.render.filepath=str(tmp/f'{locale}-{key}.png');bpy.ops.render.render(write_still=True)
            if i==2 and group.name=='Mining':
                from paint_groups import GROUPS
                marks.extend(player_stencils({'id':2,'name':'Meeting Hall'},GROUPS['homes'],tmp))
            if i in group.ids:marks.extend(player_stencils(next(r for r in rows if r['id']==i),group,tmp))
        (tmp/'marks.json').write_text(json.dumps(marks))
        subprocess.run([shutil.which('python'),str(ROOT/'paint_sheets.py'),str(tmp),'--group',group.name],check=True)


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
        subprocess.run([shutil.which('python'),str(ROOT/'paint_sheets.py'),str(tmp)],check=True)

if __name__=='__main__':
    from paint_groups import from_args
    group=from_args(sys.argv)
    if group.name=='Homestead':main()
    else:group_views(group)
