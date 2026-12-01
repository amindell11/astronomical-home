"""Assemble the current Shoal kits and photograph the source collections at their authored scale."""
from pathlib import Path
from math import atan2, radians
import json

import bpy
from mathutils import Vector

out=Path(__file__).resolve().parent
root=out.parent
field=root/'shoal-refit/field.blend'
yard=root/'shoal-salvage-yard/blend'
props=root/'shoal-capital-wrecks/props/blend'
bow=root/'shoal-salvage-yard/bow-studies/bastioned.blend'
drive=root/'shoal-capital-wrecks/blend/drive-wreck.blend'
bpy.ops.wm.open_mainfile(filepath=str(props/'hangar.blend'))
scene=bpy.context.scene
scene.name="Shoal parts lineup"
hangar=bpy.data.collections['Hangar bay']
scene.collection.children.unlink(hangar)
ship=bpy.data.objects['Vanguard (player ship)']
vanguard=ship.instance_collection
bpy.data.objects.remove(ship,do_unlink=True)

def model(file,collection):
    with bpy.data.libraries.load(str(file)) as (source,loaded):
        assert collection in source.collections,(file,collection)
        loaded.collections=[collection]
    return loaded.collections[0]

def item(name,col,view=(.3,-1)):
    return name,col,view

groups=[
 ("Wreck props",[
 item("Hangar bay",hangar,(-.83,-.86)),
 item("Turbine",model(props/'turbine.blend','Turbine and generator'),(.64,-1)),
 item("Broken mirror",model(props/'mirror.blend','Broken mirror cradle'),(-.45,-1)),
 item("Salvage capstan",model(props/'capstan.blend','Salvage capstan'),(-.45,-1)),
 item("Coolant receiver",model(props/'receiver.blend','Coolant receiver'),(-.45,-1))]),
 ("Wreck field",[item(n,model(field,c)) for n,c in [
 ('Snapped bridge tower','Snapped bridge tower'),('Stripped shuttle','Stripped crew shuttle'),
 ('Hull section','hull-section | source'),('Engine block','engine-block | source'),
 ('Girder cluster','girder-cluster | source'),('Salvage pod','salvage-pod | source')]]),
 ("Salvage yard",[item(n,model(yard/(f+'.blend'),c)) for n,f,c in [
 ('Breaker rig','breaker-rig','Breaker rig'),('Plate sled','plate-sled','Plate sled'),
 ('Cutting cradle','cutting-cradle','Cutting cradle'),('Mess hab','mess-hab','Mess hab'),
 ('Grow dome','grow-dome','Grow dome'),('Tow winch','tow-winch','Tow winch'),
 ('Stores raft','stores-raft','Stores raft'),('Claim beacon','claim-beacon','Claim beacon')]]),
 ("Capital wrecks",[item('Bastioned Bow',model(bow,'Shoal scrap ship camp'),(-.65,-1)),
 item('Ruptured drive section',model(drive,'Ruptured drive section'),(-.5,-1)),
 item('Split thrust saddle',model(props/'stern.blend','Split thrust saddle'),(.46,-1)),
 item('Sheared keel fin',model(props/'fin.blend','Sheared keel fin'),(.38,-1))])]
look=Vector((.3,-1,.68)).normalized()
rotation=(-look).to_track_quat('-Z','Y')
right=rotation@Vector((1,0,0))
up=rotation@Vector((0,1,0))
def plane(x,y):
    a=right*x+up*y
    return a-look*(a.z/look.z)
def instance(coll,name,contents):
    ob=bpy.data.objects.new(name,None)
    contents.objects.link(ob)
    ob.empty_display_size=.25
    ob.instance_type='COLLECTION'
    ob.instance_collection=coll
    return ob

# Measure one isolated collection at a time, including multiply nested camp and debris parts.
rows=[]
for title,items in groups:
    holder=bpy.data.collections.new(title+' placements')
    row=[]
    for name,coll,angle in items+[item('Vanguard',vanguard,(0,-1))]:
        ob=instance(coll,name+' | lineup',scene.collection)
        ob.rotation_euler.z=atan2(look.y,look.x)-atan2(angle[1],angle[0])
        bpy.context.view_layer.update()
        pts=[e.matrix_world@Vector(c) for e in bpy.context.evaluated_depsgraph_get().object_instances
             if e.is_instance and e.object.type=='MESH' and '/ ink' not in e.object.name.lower()
             for c in e.object.bound_box]
        assert pts,name
        xy=[[v.dot(axis) for v in pts] for axis in [right,up]]
        bounds=[min(xy[0]),max(xy[0]),min(xy[1]),max(xy[1])]
        holder.objects.link(ob)
        scene.collection.objects.unlink(ob)
        row.append((name,ob,bounds))
    rows.append((title,holder,row))
cam=scene.camera
cam.data.clip_end=2000
scene.render.image_settings.file_format='PNG'
scene.render.resolution_percentage=100
scene.eevee.taa_render_samples=16
def photo(name,rot,center,scale,width,height):
    cam.rotation_euler=rot.to_euler()
    cam.location=center+rot@Vector((0,0,500))
    cam.data.ortho_scale=scale
    scene.render.resolution_x,scene.render.resolution_y=width,height
    scene.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
manifest=[]
row_y=0
extent=0
first_top=None
for i,(title,holder,row) in enumerate(rows):
    scene.collection.children.link(holder)
    cells=[max(hi-lo+2.6,6.8 if i!=1 else 4.3) for _,_,(lo,hi,_,_) in row]
    width=sum(cells)
    max_h=max(y1-y0 for _,_,(_,_,y0,y1) in row)
    row_y-=max_h/2+5
    if first_top is None:first_top=row_y+max_h/2
    cx=-width/2
    items=[]
    for (name,ob,(x0,x1,y0,y1)),cell in zip(row,cells):
        center=cx+cell/2
        ob.location=plane(center-(x0+x1)/2,row_y-(y0+y1)/2)
        items.append(dict(name=name,x=.5+center/(width*1.02)))
        cx+=cell
    h=max(175,round(2200*(max_h+2.4)/(width*1.02)))
    photo('row-'+str(i+1),rotation,plane(0,row_y),width*1.02,2200,h)
    manifest.append(dict(title=title,items=items))
    extent=max(extent,width)
    row_y-=max_h/2+5
json.dump(manifest,(out/'labels.json').open('w'),indent=2)

# A single player-centered flight viewport beside the older salvage equipment.
flight=bpy.data.collections.new('Flight-scale placements')
scene.collection.children.link(flight)
by_name={name:ob.instance_collection for _,_,row in rows for name,ob,_ in row}
flight_center=Vector((extent+110,0,0))
for name,x,y,angles in [
 ('Hangar bay',-7,4,(0,0,27)),('Turbine',9,4,(12,-24,-23)),
 ('Plate sled',-5,-7,(0,0,-17)),('Tow winch',1,-9,(0,0,-39)),('Salvage pod',9.2,-4.9,(0,0,30)),
 ('Stripped shuttle',-15,-3,(0,0,8)),('Claim beacon',14,-6,(0,0,8)),('Vanguard',0,0,(0,0,-18))]:
    ob=instance(by_name[name],name+' | flight',flight)
    ob.location=flight_center+Vector((x,y,0))
    ob.rotation_euler=tuple(radians(a) for a in angles)
from mathutils import Quaternion
photo('flight',Quaternion((1,0,0,0)),flight_center,30*16/9,1920,1080)
flight_camera = cam.copy()
flight_camera.data = cam.data.copy()
flight_camera.name = "Vanguard flight camera"
scene.collection.objects.link(flight_camera)
cam.name = "Whole lineup camera"
# Leave the file on the complete, common-scale gallery.
height=first_top-row_y+4
overview_width=max(extent+4,height*16/9)
photo('overview',rotation,plane(0,(first_top+row_y)/2),overview_width,2400,1350)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
scene.render.filepath='//overview.png'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Shoal lineup.blend'),compress=True)
