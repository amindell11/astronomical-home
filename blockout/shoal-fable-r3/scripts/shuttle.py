"""Rebuild the stripped crew shuttle using the wrecked fighter's wings and aft drive."""
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

BASE = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
source = BASE.parent / "shoal-fable-r2/blend/gutted-fighter.blend"
with bpy.data.libraries.load(str(source)) as (available, loaded):
    loaded.collections = ["Gutted fighter"]
asset = loaded.collections[0]
bpy.context.scene.collection.children.link(asset)
asset.name = "Stripped crew shuttle"
old_cockpit = ("Nose", "Armoured cockpit", "Cockpit", "Canopy", "Empty canopy", "Surviving canopy",
               "Seat", "Control column")
for obj in list(asset.objects):
    if obj.name.startswith(old_cockpit):
        bpy.data.objects.remove(obj, do_unlink=True)


def mesh(name, vertices, faces, colors):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    names = list(dict.fromkeys(colors))
    for color in names:
        data.materials.append(bpy.data.materials[color])
    for poly, color in zip(data.polygons, colors):
        poly.material_index = names.index(color)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    asset.objects.link(obj)
    return obj


def loft(name, rings, colors, ends):
    count = len(rings[0])
    faces = [tuple(reversed(range(count)))]
    assignments = [ends[0]]
    for i, side_colors in enumerate(colors):
        for k in range(count):
            m = (k+1)%count
            faces.append((i*count+k, i*count+m, (i+1)*count+m, (i+1)*count+k))
        assignments.extend(side_colors)
    faces.append(tuple(range((len(rings)-1)*count,len(rings)*count)))
    return mesh(name,[p for row in rings for p in row],faces,assignments+[ends[1]])


def extrusion(name, outline, direction, surface, edge=None):
    edge = edge or surface
    return loft(name,[outline, [Vector(p)+Vector(direction) for p in outline]],
                [[edge]*len(outline)],(surface,edge))


def deck(name, points, z, thickness, top, edge=None):
    return extrusion(name,[(x,y,z) for x,y in points],(0,0,-thickness),top,edge)


def bar(name, a, b, width, color, height=None):
    a,b = Vector(a), Vector(b)
    along = (b-a).normalized()
    up = Vector((0,0,1)) if abs(along.z)<.95 else Vector((0,1,0))
    right = along.cross(up).normalized()*width/2
    roof = right.cross(along).normalized()*(height or width)/2
    rect = [right+roof,right-roof,-right-roof,-right+roof]
    return loft(name,[[p+v for v in rect] for p in (a,b)],[[color]*4],(color,color))


def finish(color, new_name, rgb):
    mat = bpy.data.materials[color].copy()
    mat.name = new_name
    for node in mat.node_tree.nodes:
        if node.bl_idname == "ShaderNodeMix":
            sockets=[s for s in node.inputs if s.type=="RGBA"]
            sockets[0].default_value=(*[v*.68 for v in rgb],1)
            sockets[1].default_value=(*rgb,1)
    mat.diffuse_color = (*rgb,1)


def ink(obj, width):
    edge=bpy.data.objects.new(obj.name+" / ink",obj.data)
    asset.objects.link(edge)
    for slot in edge.material_slots:
        slot.link="OBJECT"
        slot.material=bpy.data.materials["ink"]
    expand=edge.modifiers.new("Ink outline","DISPLACE")
    expand.strength, expand.mid_level, expand.direction=width,0,"NORMAL"
    edge.visible_shadow=False
    edge.hide_set(True)


def body(name, stations, materials):
    slices=[]
    for y,w,bottom,sill,top in stations:
        slices.append([(-w*.74,y,bottom),(w*.74,y,bottom),(w,y,sill-.12),(w*.98,y,sill),
                       (w*.70,y,top),(-w*.70,y,top),(-w*.98,y,sill),(-w,y,sill-.12)])
    part=loft(name,slices,[[belly,belly,belt,roof,roof,roof,belt,belly] for roof,belt,belly in materials],
              ("rustdk","rustdk"))
    ink(part,.022)


def pilot_house():
    body("Blunt pressurized nose",[(-2.98,.13,-.17,.01,.09),(-2.78,.37,-.30,.10,.23),
         (-2.42,.48,-.36,.20,.34),(-2.21,.52,-.37,.25,.41),(-1.59,.66,-.42,.26,.41),
         (-1.41,.73,-.43,.26,.41),(-1.33,.74,-.44,.28,.45)],
         [("orange","rust","rustdk"),("orange","rust","rustdk"),("pale","rust","rustdk"),
          ("pale","rust","rustdk"),("verd","rust","rustdk"),("pale","rust","rustdk")])
    deck("Pilot well flange",[(-.137,-2.19),(-.102,-2.25),(.096,-2.25),(.137,-2.18),
         (.144,-1.65),(.096,-1.58),(-.113,-1.58),(-.144,-1.66)],.434,.032,"steel","rustdk")
    # Glass bounds match the Vanguard across its facets, including the two end bevels.
    y0=-2.157
    z0=.442
    sections=[]
    for d,w,h in [(0,.039,.041),(.10,.069,.125),(.255,.079,.158),(.390,.076,.151),(.463,.056,.090)]:
        sections.append([(-w,y0+d,z0),(-w*.84,y0+d,z0+h*.59),(-w*.53,y0+d,z0+h),
                         (w*.53,y0+d,z0+h),(w*.84,y0+d,z0+h*.59),(w,y0+d,z0)])
    colors = [["Pilot glass", "Pilot glass", "Sky reflection", "Pilot glass", "Pilot glass", "slate"] for _ in range(4)]
    canopy=loft("Pilot canopy glass",sections,colors,("Pilot glass","Pilot glass"))
    for i in (0,3,4):
        for a,b in zip(sections[i][:5],sections[i][1:6]):
            bar("Canopy metal frame",a,b,.011,"pale")
    for side in (-1,1):
        bar("Raised canopy sill",(side*.088,-2.17,.445),(side*.088,-1.685,.445),.016,"slate")
        bar("Forward rescue grab",(side*.201,-1.93,.452),(side*.201,-1.72,.452),.019,"orange")
    deck("Nose service hatch",[(-.21,-2.67),(-.11,-2.74),(.09,-2.74),(.21,-2.67),(.18,-2.6),(-.19,-2.6)],
         .281,.025,"orange","rust")
    return canopy


def passenger_bay():
    body("Passenger pressure tub",[(-1.39,.72,-.43,-.12,-.046),(-.99,.79,-.49,-.135,-.046),
         (.54,.80,-.49,-.135,-.046),(.96,.72,-.39,-.115,-.046),(1.06,.63,-.34,-.10,-.046)],
         [("steel","rust","slate"),("steel","rust","rustdk"),("steel","rust","rustdk"),("steel","rust","slate")])
    for i in range(7):
        y=-1.29+i*.314
        deck("Removable floor panel",[(-.59,y),(.59,y),(.62,y+.028),(.62,y+.266),(.59,y+.294),
             (-.59,y+.294),(-.62,y+.266),(-.62,y+.028)],-.010,.045,"steel" if i%3 else "girder","slate")
        for side in (-1,1):
            x=.165*side
            deck("Flush cargo tie-down",[(x-.026,y+.06),(x+.026,y+.06),(x+.026,y+.105),(x-.026,y+.105)],
                 -.003,.008,"slate")
    for side in (-1,1):
        # The edge beside the starboard door folds down for loading.
        lengths = [(-1.33,-1.15),(-.56,.88)] if side>0 else [(-1.33,.88)]
        for y0,y1 in lengths:
            yz=[(y0,-.19),(y1,-.19),(y1,.31),(y1-.05,.38),(y0+.04,.38),(y0,.325)]
            wall=extrusion("Outer passenger coaming",[(side*.755,y,z) for y,z in yz],(-side*.092,0,0),"verd","rust")
            ink(wall,.016)
            bar("Roof fastening rail",(side*.71,y0+.018,.387),(side*.71,y1-.02,.387),.054,"pale",.034)
            bar("Rescue orange rubbing strip",(side*.766,y0+.03,.057),(side*.766,y1-.03,.057),.036,"orange",.085)
        for y in (-.46,.04,.54):
            bar("Broken roof hoop socket",(side*.715,y,.35),(side*.706,y+.028,.48),.042,"girder")
            if side<0 and y==.54:
                bar("Torn roof hoop",(side*.706,y+.028,.48),(side*.557,y+.082,.53),.031,"steel")
    # The forward pressure wall separates the closed pilot compartment from the unroofed deck.
    yz=[(-.725,-.11),(.725,-.11),(.725,.28),(.63,.46),(.45,.51),(-.45,.51),(-.63,.46),(-.725,.28)]
    wall=extrusion("Forward pressure bulkhead",[(x,-1.32,z) for x,z in yz],(0,-.095,0),"verd","pale")
    ink(wall,.012)
    wall=extrusion("Aft engine firewall",[(x,.876,z-.04) for x,z in yz],(0,.09,0),"steel","rustdk")
    ink(wall,.012)
    door=[(-.116,-.017),(.116,-.017),(.116,.31),(.085,.354),(-.085,.354),(-.116,.31)]
    extrusion("Flight deck access door",[(x,-1.302,z) for x,z in door],(0,-.018,0),"pale","slate")
    extrusion("Door vision panel",[(-.056,-1.295,.225),(.056,-1.295,.225),(.056,-1.295,.29),(-.056,-1.295,.29)],
              (0,-.01,0),"Pilot glass")
    bar("Door handle",(.076,-1.28,.14),(.076,-1.28,.204),.014,"rust")
    for side,rows in [(-1,(-.989,-.678,-.367,-.056)),(1,(-.38,-.069,.242))]:
        for j,y in enumerate(rows):
            jump_seat(side,y,j)
    door_y=-.855
    def ramp(name,outline,offset,mat,thickness):
        pts=[(x,y,.018-(x-.648)*.225+offset) for x,y in outline]
        return extrusion(name,pts,(0,0,-thickness),mat,"rust")
    ramp("Fold-down boarding step",[(.65,-1.15),(.91,-1.15),(1.05,-1.09),(1.05,-.63),(.97,-.565),(.65,-.565)],0,"pale",.052)
    for x in (.78,.90,1.0):
        ramp("Boarding tread",[(x-.019,door_y-.223),(x+.019,door_y-.223),(x+.019,door_y+.223),(x-.019,door_y+.223)],
             .007,"orange" if x==1.0 else "steel",.012)
    bar("Grab post on jamb",(.766,-.574,.056),(.766,-.574,.35),.035,"orange")
    for y in (.40,.65):
        deck("Port side cargo locker",[(-.60,y-.096),(-.25,y-.096),(-.22,y-.069),(-.22,y+.092),
             (-.59,y+.092)],.167,.175,"verd","rustdk")
        deck("Cargo strap",[(-.55,y-.022),(-.23,y-.022),(-.23,y+.011),(-.55,y+.011)],
             .174,.012,"orange")
    for side in (-1,1):
        for y in (-1.15,-.60,-.10,.40,.80):
            if side==1 and y in (-1.15,-.60): continue
            bar("Exterior bay frame",(side*.762,y,-.15),(side*.762,y,.275),.039,"rust",.034)


def jump_seat(side,y,row):
    x=side*.51
    bar("Seat mounting bracket",(x,y,.012),(x,y,.103),.060,"girder")
    w=.077
    deck("Folding jump-seat cushion",[(side*.416,y-w),(side*.589,y-w),(side*.61,y-w+.018),
         (side*.61,y+w-.018),(side*.589,y+w),(side*.416,y+w)],.115,.043,"rust","rustdk")
    back=[(y-w,.107),(y+w,.107),(y+w,.209),(y+w-.021,.272),(y-w+.021,.272),(y-w,.209)]
    extrusion("Individual jump-seat back",[(side*(.570+.12*(z-.107)),yy,z) for yy,z in back],
              (side*.032,0,0),"pale","rust")
    bar("Seat lap belt",(side*.467,y-w,.122),(side*.525,y+w,.122),.014,"slate",.011)
    if row%2==0:
        bar("Seat release",(side*.47,y-w,.13),(side*.49,y-w,.13),.018,"orange",.018)


def check_asset(canopy):
    points=[o.matrix_world@v.co for o in asset.objects if not o.name.endswith("/ ink") for v in o.data.vertices]
    dimensions=[max(p[i] for p in points)-min(p[i] for p in points) for i in range(3)]
    glass=[max(v.co[i] for v in canopy.data.vertices)-min(v.co[i] for v in canopy.data.vertices) for i in range(3)]
    assert all(abs(a-b)<.001 for a,b in zip(dimensions,(5.34,5.48)))
    assert all(abs(a-b)<.001 for a,b in zip(glass,(.158,.463,.158)))
    print("Footprint", dimensions, "canopy", glass)


finish("verd","Pilot glass",(.023,.122,.176))
finish("pale","Sky reflection",(.22,.48,.52))
canopy=pilot_house()
passenger_bay()
check_asset(canopy)
asset.asset_mark()
asset.asset_data.description="Stripped Shoal shuttle with a single enclosed pilot station, seven folding seats and an open loading door."
bpy.context.scene.render.engine="BLENDER_EEVEE"
bpy.context.scene.view_settings.view_transform="Standard"
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/"blend/stripped-shuttle.blend"),compress=True)
