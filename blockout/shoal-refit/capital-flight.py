"""Place the new capital fragments around one unscaled Vanguard at base flight zoom."""
from pathlib import Path
from math import radians
import bpy

out=Path(__file__).resolve().parent
props=out.parent/'shoal-capital-wrecks/props/blend'
bpy.ops.wm.open_mainfile(filepath=str(props/'fin.blend'))
scene=bpy.context.scene
scene.name='Capital wrecks at Vanguard scale'
fin=bpy.data.collections['Sheared keel fin']
scene.collection.children.unlink(fin)
with bpy.data.libraries.load(str(props/'stern.blend')) as (_,assets):
    assets.collections=['Split thrust saddle']
stern,=assets.collections
ship=bpy.data.objects['Vanguard (player ship)']
ship.location=(0,0,0)
ship.rotation_euler=(0,0,radians(-21))
for collection,center,ang in [(stern,(-10.8,4.2,0),(-17,-31,12)),(fin,(10.8,-6.1,0),(-21,8,-15))]:
    ob=bpy.data.objects.new(collection.name+' placement',None)
    scene.collection.objects.link(ob)
    ob.instance_type='COLLECTION'
    ob.instance_collection=collection
    ob.location=center
    ob.rotation_euler=tuple(radians(a) for a in ang)
cam=scene.camera
cam.location=(0,0,90)
cam.rotation_euler=(0,0,0)
scene.render.resolution_x,scene.render.resolution_y=1920,1080
scene.render.resolution_percentage=100
cam.data.ortho_scale=30*16/9
cam.data.clip_end=200
scene.render.filepath='//capital-flight.png'
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'capital-flight.blend'),compress=True)
bpy.ops.render.render(write_still=True)
