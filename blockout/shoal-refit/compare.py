"""Photograph each original and refitted collection with identical lighting, projection and scale."""
import json
import subprocess
import tempfile
from pathlib import Path

import bpy
from mathutils import Vector

out=Path(__file__).resolve().parent
root=out.parent
props=root/'shoal-capital-wrecks/props/blend'
previous=root/'shoal-fable-r4/blend/shoal-wreck-field.blend'
bpy.ops.wm.open_mainfile(filepath=str(props/'hangar.blend'))
scene=bpy.context.scene
scene.collection.children.unlink(bpy.data.collections['Hangar bay'])
for ob in list(scene.collection.objects):
    if ob.instance_collection:bpy.data.objects.remove(ob,do_unlink=True)
camera=scene.camera
scene.render.resolution_x,scene.render.resolution_y=1260,460
scene.render.resolution_percentage=100
scene.eevee.taa_render_samples=16
items=[('tower','Snapped bridge tower'),('shuttle','Stripped crew shuttle'),('hull','hull-section | source'),
       ('engine','engine-block | source'),('girders','girder-cluster | source'),('pod','salvage-pod | source'),
       ('mirror','Broken mirror cradle')]
with tempfile.TemporaryDirectory() as tmp:
    old_mirror=Path(tmp)/'mirror.blend'
    with old_mirror.open('wb') as stream:
        subprocess.run(['git','show','2a102634:blockout/shoal-capital-wrecks/props/blend/mirror.blend'],cwd=root,stdout=stream,check=True)
    for tag,collname in items:
        look=Vector((-.48,-1,.66) if tag=='mirror' else (.30,-1,.72)).normalized()
        rotation=(-look).to_track_quat('-Z','Y')
        right=rotation@Vector((1,0,0))
        up=rotation@Vector((0,1,0))
        placed=[]
        for file in ((old_mirror,props/'mirror.blend') if tag=='mirror' else (previous,out/'field.blend')):
            with bpy.data.libraries.load(str(file)) as (available,loaded):
                loaded.collections=[collname]
            collection,=loaded.collections
            ob=bpy.data.objects.new(tag+' placement',None)
            scene.collection.objects.link(ob)
            ob.instance_type='COLLECTION'
            ob.instance_collection=collection
            bpy.context.view_layer.update()
            pts=[e.matrix_world@v.co for e in bpy.context.evaluated_depsgraph_get().object_instances if e.is_instance and e.object.type=='MESH' and '/ ink' not in e.object.name.lower() for v in e.object.data.vertices]
            a=[v.dot(right) for v in pts]; b=[v.dot(up) for v in pts]
            placed.append((ob,min(a),max(a),min(b),max(b)))
            scene.collection.objects.unlink(ob)
        cell=max(max(x1-x0,(y1-y0)*630/460) for _,x0,x1,y0,y1 in placed)*1.13
        for i,(ob,x0,x1,y0,y1) in enumerate(placed):
            scene.collection.objects.link(ob)
            ob.location=right*((i-.5)*cell-(x0+x1)/2)-up*((y0+y1)/2)
        camera.rotation_euler=rotation.to_euler()
        camera.location=look*100
        camera.data.ortho_scale=cell*2
        scene.render.filepath=str(out/(tag+'-pair.png'))
        bpy.ops.render.render(write_still=True)
        for ob,*_ in placed:bpy.data.objects.remove(ob,do_unlink=True)
