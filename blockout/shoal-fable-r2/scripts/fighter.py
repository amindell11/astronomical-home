"""Rebuild the gutted fighter from the Shoal wreck-kit concept sheet."""

import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

BASE = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(BASE.parent / "shoal-fable-r1/blend/hull-section.blend")) as (available, selected):
    selected.materials = [name for name in available.materials if name not in ("foot", "win")]
collection = bpy.data.collections.new("Gutted fighter")
bpy.context.scene.collection.children.link(collection)


def mesh(name, vertices, faces, colors):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    slots = list(dict.fromkeys(colors))
    for color in slots:
        data.materials.append(bpy.data.materials[color])
    for poly, color in zip(data.polygons, colors):
        poly.material_index = slots.index(color)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    return obj


def rings(name, sections, colors, caps):
    n = len(sections[0])
    faces = [tuple(reversed(range(n)))]
    mats = [caps[0]]
    for i, row in enumerate(colors):
        for j, color in enumerate(row):
            j2 = (j + 1) % n
            faces.append((i*n+j, i*n+j2, (i+1)*n+j2, (i+1)*n+j))
            mats.append(color)
    faces.append(tuple(range((len(sections)-1)*n, len(sections)*n)))
    return mesh(name, [v for row in sections for v in row], faces, mats + [caps[1]])


def fuselage_ring(y, w, keel, rail, crown):
    return [(-.65*w,y,keel),(.65*w,y,keel),(w,y,rail-.1),(.93*w,y,rail),
            (.54*w,y,crown),(-.54*w,y,crown),(-.93*w,y,rail),(-w,y,rail-.1)]


def body_section(name, stations, roof, lower):
    sections = [fuselage_ring(*station) for station in stations]
    colors = [[lower,lower,lower,r,r,r,lower,lower] for r in roof]
    return rings(name, sections, colors, (lower,lower))


def tile(name, pts, color, thickness=.06, edge="rustdk", down=(0,0,-1)):
    delta = Vector(down) * thickness
    hi = [Vector(p) for p in pts]
    lo = [p + delta for p in hi]
    n = len(hi)
    faces = [tuple(range(n)), tuple(reversed(range(n, 2*n)))]
    faces += [(j, (j+1)%n, (j+1)%n+n, j+n) for j in range(n)]
    return mesh(name,hi + lo,faces,[color, edge] + [edge]*n)


def tube(name, points, radius, color, n=7):
    path = [Vector(p) for p in points]
    tangent = (path[1]-path[0]).normalized()
    axis = tangent.cross(Vector((0,0,1)))
    if axis.length < .01:
        axis = tangent.cross(Vector((1,0,0)))
    axis.normalize()
    sections = []
    for i, p in enumerate(path):
        tangent = (path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        axis = (axis - tangent*axis.dot(tangent)).normalized()
        cross = tangent.cross(axis)
        sections.append([p + radius*(axis*math.cos(k*math.tau/n) + cross*math.sin(k*math.tau/n)) for k in range(n)])
    return rings(name, sections, [[color]*n]*(len(sections)-1), (color,color))


def wing_z(x, y):
    return -.04 - abs(x)*.055 + .035*y


def wing_tile(name, side, outline, mat, depth=.095, lift=0):
    pts = [(side*x,y,wing_z(x,y)+lift) for x,y in outline]
    return tile(name,pts,mat,depth)


def wing(side):
    tag = "Port" if side < 0 else "Starboard"
    def skin(label, points, mat, **kwargs):
        return wing_tile(tag+" "+label,side,points,mat,**kwargs)
    def spar(label, start, end, rad):
        coords = [(side*x,y,wing_z(x,y)-.13) for x,y in [start,end]]
        tube(tag+" "+label,coords,rad,"girder",6)
    skin("root fairing",[(.38,-.54),(.89,-.54),(1.18,-.40),(1.06,.94),(.39,1.24)],"pale")
    skin("walk strip",[(.56,-.55),(.81,-.55),(.95,-.46),(.94,-.02),(.60,-.10)],"verd",depth=.014,lift=.013)
    if side > 0:
        skin("leading plate",[(.92,-.54),(2.39,-.18),(2.58,.04),(2.44,.30),(2.06,.31),
             (1.98,.20),(1.83,.28),(1.74,.13),(1.53,.24),(1.44,.16),(1.31,.25),(1.09,.19)],"pale")
        skin("torn trailing skin",[(1.10,.61),(1.25,.59),(1.37,.67),(1.49,.53),(1.65,.60),
             (1.71,.48),(1.88,.58),(2.05,.60),(2.09,.44),(2.38,.42),(2.55,.90),
             (2.25,1.07),(2.17,.96),(1.95,1.16),(1.84,1.02),(1.59,1.06),(1.42,.99),(1.10,1.07)],"pale")
        skin("tip armour",[(2.21,-.19),(2.64,-.06),(2.52,.91),(2.32,.95),(2.22,.60),(2.30,.44)],"pale",lift=.018)
        skin("green paint",[(1.38,-.416),(1.72,-.334),(1.69,-.18),(1.55,-.15),(1.59,-.07),(1.43,-.1),(1.36,-.21)],"verd",depth=.012,lift=.014)
        skin("stripped finish",[(1.76,.78),(2.11,.68),(2.16,.74),(2.04,.85),(1.95,.82),(1.9,.93),(1.74,.95)],"rust",depth=.012,lift=.014)
        spar("torn rib",(1.66,-.06),(1.55,.95),.052)
        spar("aft spar",(1.1,.58),(2.55,.49),.065)
    else:
        skin("broken leading edge",[(1.10,-.43),(2.00,-.20),(1.94,-.04),(1.72,.02),(1.62,-.08),(1.48,.07),
              (1.36,.02),(1.29,.17),(1.08,.18)],"pale")
        skin("torn wingtip skin",[(1.99,-.20),(2.65,-.04),(2.54,.73),(2.33,.75),
             (2.24,.59),(2.08,.71),(2.11,.48),(1.99,.38),(2.11,.24),(1.9,.18)],"verd")
        skin("aft plate",[(1.05,.53),(1.26,.63),(1.42,.47),(1.35,.76),(1.56,.68),(1.48,.93),(1.72,.81),
             (1.60,1.07),(1.24,.98),(1.06,1.13)],"pale")
        spar("exposed rear spar",(.96,.77),(2.54,.65),.069)
        spar("exposed front spar",(.93,.13),(2.44,.19),.058)
        spar("bent rib",(1.48,.74),(1.69,.08),.04)
        spar("snapped rib",(1.89,.13),(1.85,.43),.042)
    lo = [(side*x,y,z) for x,y,z in [(2.47,-.47,-.20),(2.63,-.18,-.17),(2.67,.68,-.14),(2.56,.96,-.17),(2.47,.70,-.21)]]
    tile(tag+" wingtip skid",lo,"orange",.17,edge="rust")
    tube(tag+" trailing rib tip",[(side*1.37,.76,-.22),(side*1.43,1.06,-.27),(side*1.42,1.2,-.32)],.041,"girder")


def cockpit():
    body_section("Armoured cockpit tub",[(-1.42,.40,-.34,.05,.09),(-.88,.52,-.49,.09,.11),
                 (.60,.55,-.46,.05,.09),(1.14,.52,-.4,.13,.16)],["slate"]*3,"rustdk")
    for side in [-1,1]:
        yz = [(-1.39,.21),(-.97,.27),(-.18,.29),(.60,.34),(.83,.52),(.97,.53),
              (.85,-.18),(.33,-.34),(-1.17,-.28)]
        tile("Cockpit sill",[(side*(.49 if y>-.90 else .43),y,z) for y,z in yz],"pale",.12,down=(-side,0,0))
        tube("Canopy rail",[(side*.42,-1.28,.24),(side*.49,-.87,.28),(side*.53,.13,.33),
              (side*.53,.60,.37),(side*.46,.94,.59)],.043,"girder")
    for y,width,height in [(-.81,.48,.62),(.83,.51,.85)]:
        frame=[(-width,y,.26),(-width*.81,y+.04,height*.78),(-width*.52,y+.09,height),
               (width*.48,y+.09,height+.015),(width*.82,y+.04,height*.8),(width,y,.27)]
        tube("Empty canopy bow",frame,.051,"rust")
    tube("Surviving canopy longeron",[(-.24,-.72,.62),(-.29,-.07,.70),(-.25,.89,.85)],.035,"steel")
    tile("Seat pan",[(-.24,-.12,.15),(.24,-.12,.15),(.25,.33,.19),(-.25,.33,.19)],"girder",.13)
    tile("Seat back",[(-.24,.28,.17),(.24,.28,.17),(.22,.54,.64),(.16,.56,.71),
         (-.16,.56,.71),(-.23,.55,.65)],"steel",.085,down=(0,1,0))
    for z in [.33,.45,.57]:
        y=.29+(z-.17)*.56
        tube("Seat cushion seam",[(-.18,y-.016,z),(.18,y-.016,z)],.016,"slate",5)
    tube("Control column",[(0,-.32,.13),(0,-.30,.37),(.035,-.32,.41)],.034,"steel")


def engine():
    stations=[(.94,.54,-.38,.47,.73),(1.18,.63,-.40,.50,.72),(1.70,.60,-.37,.47,.66),(1.98,.54,-.32,.44,.57)]
    body_section("Engine fairing",stations,["verd","pale","orange"],"rust")
    sections=[]
    for y,r in [(1.88,.50),(2.09,.52),(2.13,.56),(2.44,.59),(2.50,.54),(2.50,.41),(2.15,.33)]:
        sections.append([(r*math.cos(t*math.tau/12),y,.06+r*math.sin(t*math.tau/12)) for t in range(12)])
    rings("Cold exhaust",sections,[[m]*12 for m in ["slate","rust","steel","steel","rustdk","slate"]],("slate","slate"))
    tile("Tail fin",[(-.065,.91,.64),(-.065,1.46,1.71),(-.065,2.12,1.78),(-.065,1.86,.62)],"pale",.13,edge="pale",down=(1,0,0))
    for side in [-1,1]:
        tile("Tail finish worn to primer",[(side*.073,1.38,1.12),(side*.073,1.49,1.17),(side*.073,1.53,1.32),
             (side*.073,1.61,1.37),(side*.073,1.66,1.47),(side*.073,1.45,1.43)],"rust",.008,down=(-side,0,0))
        tile("Tail paint",[(side*.073,1.37,1.54),(side*.073,1.46,1.71),(side*.073,2.12,1.78),
             (side*.073,2.08,1.58),(side*.073,1.78,1.52),(side*.073,1.70,1.58),(side*.073,1.54,1.48)],"orange",.01,down=(-side,0,0))
    for side in [-1,1]:
        tile("Worn side panel",[(side*.583,1.24,.28),(side*.574,1.56,.30),(side*.567,1.68,.07),(side*.587,1.29,.02)],
             "verd",.015,down=(-side,0,0))


def ink_silhouette():
    names = ("Nose cone", "Engine fairing", "Cold exhaust", "Armoured cockpit tub", "Tail fin", "Seat back",
             "Seat pan", "wingtip skid", "broken leading edge", "leading plate", "torn trailing skin",
             "torn wingtip skin", "aft plate", "tip armour", "root fairing")
    for obj in list(collection.objects):
        if not obj.name.endswith(names):
            continue
        outline = bpy.data.objects.new(obj.name + " / ink", obj.data)
        collection.objects.link(outline)
        for slot in outline.material_slots:
            slot.link = "OBJECT"
            slot.material = bpy.data.materials["ink"]
        shell = outline.modifiers.new("Ink outline", "DISPLACE")
        shell.direction, shell.strength, shell.mid_level = "NORMAL", .03, 0
        outline.visible_shadow = False
        outline.hide_set(True)


def build():
    body_section("Nose cone",[(-2.98,.10,-.14,-.01,.04),(-2.67,.26,-.25,.06,.15),(-2.17,.39,-.30,.16,.30),
                 (-1.85,.44,-.33,.17,.35),(-1.36,.48,-.34,.20,.39),(-1.12,.47,-.33,.20,.34)],
                 ["orange","orange","orange","pale","pale"],"rust")
    tile("Nose intake",[(-.1,-2.79,.121),(.10,-2.79,.121),(.14,-2.58,.19),(-.14,-2.58,.19)],"slate",.018)
    for side in [-1,1]:
        tile("Nose cheek repair",[(side*.351,-2.15,.18),(side*.395,-1.92,.202),(side*.38,-1.91,.22),
             (side*.32,-2.13,.215)],"pale",.021)
        wing(side)
    cockpit()
    engine()
    ink_silhouette()
    collection.asset_mark()
    collection.asset_data.description = "Derelict Shoal fighter with an open canopy, empty seat and torn wing skins."
    bpy.context.scene.view_settings.view_transform = "Standard"
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
    bpy.context.preferences.filepaths.save_version = 0
    path = BASE / "blend/gutted-fighter.blend"
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True)


build()
