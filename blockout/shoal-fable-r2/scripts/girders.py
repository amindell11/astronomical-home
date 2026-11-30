"""Rebuild the Shoal girder cluster with Blender 5.1."""
from math import cos, pi, sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

HERE = Path(__file__).resolve()
ROUND = HERE.parents[1]
LIBRARY = ROUND.parent / "shoal-fable-r1/blend/hull-section.blend"
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(LIBRARY)) as (source, dest):
    dest.materials = ["girder", "ink", "orange", "pale", "rust", "rustdk", "slate", "steel", "verd"]
MATS = {m.name: m for m in dest.materials}
COLLECTION = bpy.data.collections.new("Girder cluster")
bpy.context.scene.collection.children.link(COLLECTION)


def mesh(name, vertices, faces, color, ink=0):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    data.materials.append(MATS[color])
    obj = bpy.data.objects.new(name, data)
    COLLECTION.objects.link(obj)
    if ink:
        edge = bpy.data.objects.new(name + " / ink", data)
        COLLECTION.objects.link(edge)
        mod = edge.modifiers.new("Ink shell", "DISPLACE")
        mod.strength, mod.mid_level = ink, 0
        edge.material_slots[0].link = "OBJECT"
        edge.material_slots[0].material = MATS["ink"]
        edge.visible_shadow = False
    return obj


def loft(name, rings, color, ink=0):
    n = len(rings[0])
    last = (len(rings) - 1) * n
    faces = [tuple(reversed(range(n))), tuple(range(last, last + n))]
    for row in range(len(rings) - 1):
        for j in range(n):
            a, b = row * n + j, row * n + (j + 1) % n
            faces.append((a, b, b + n, a + n))
    return mesh(name, [v for ring in rings for v in ring], faces, color, ink)


def girder(name, path, width=.36, height=.45, color="girder", broken=False):
    # The changes in section direction are folds in a single rolled beam.
    centers = list(map(Vector, path))
    w, h = width / 2, height / 2
    t, web = height * .19, width * .14
    section = [(-w,-h),(w,-h),(w,-h+t),(web,-h+t),(web,h-t),(w,h-t),
               (w,h),(-w,h),(-w,h-t),(-web,h-t),(-web,-h+t),(-w,-h+t)]
    rings = []
    for i, p in enumerate(centers):
        direction = (centers[min(i + 1,len(centers)-1)] - centers[max(0,i-1)]).normalized()
        side = Vector((0,0,1)).cross(direction).normalized()
        up = direction.cross(side).normalized()
        cut = broken and i == len(centers)-1
        rings.append([p + x*side + z*up + (direction * ((x/w)*.13 + (.16 if z>0 else -.13)) if cut else Vector())
                      for x,z in section])
    loft(name, rings, color, .035 if width>.25 else .022)


def conduit(name, path, radius=.09):
    points = list(map(Vector, path))
    rings = []
    for i,p in enumerate(points):
        axis = (points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
        side = axis.cross(Vector((0,0,1))).normalized()
        up = axis.cross(side)
        rings.append([p + radius*(side*cos(j*pi/4)+up*sin(j*pi/4)) for j in range(8)])
    loft(name, rings, "rustdk", .018)


def skin(name, shape, plane, color, thick=.11):
    xy = [plane(x,y) for x,y in shape]
    n = len(xy)
    vertices = xy + [p - Vector((0,0,thick)) for p in xy]
    faces = [tuple(range(n)), tuple(reversed(range(n,2*n)))]
    faces.extend((j,(j+1)%n,(j+1)%n+n,j+n) for j in range(n))
    mesh(name, vertices, faces, color, .026)


def frame(center, across, back):
    return lambda x,y: Vector(center) + Vector(across)*x + Vector(back)*y


def enamel(name, outline, plane, color):
    mesh(name,[plane(x,y)+Vector((0,0,.008)) for x,y in outline],[tuple(range(len(outline)))],color)


def pin(name, center, r):
    p = Vector(center)
    loop = [p + r*Vector((cos(i*pi/3),sin(i*pi/3),0)) for i in range(6)]
    loft(name,[loop,[v+Vector((0,0,.05)) for v in loop]],"steel")


# One side of the loading truss retains its diagonals; the lower rail buckled in two places.
girder("Spine rail", [(-4.25,-1.65,.04),(-2.68,-.92,.13),(1.65,1.05,.22),(4.48,1.9,.54)],.43,.54,"rust",True)
girder("Return rail", [(-3.64,-2.34,-.9),(-1.45,-1.6,-.98),(1.05,-.57,-.85),(3.78,.49,-.60)],.34,.37)
girder("Upper chord", [(-2.13,1.53,.83),(-.73,2.1,.89),(1.63,3.18,.74),(2.03,3.04,.49)],.34,.39,"rust",True)
girder("Truss heel", [(-3.39,-1.24,.1),(-2.13,1.53,.83)],.37,.42)
girder("Truss knee", [(-2.18,-.68,.26),(-1.43,1.82,.89)],.24,.38)
girder("Diagonal brace forward", [(-2.1,1.52,.65),(1.22,.84,.18)],.27,.33,"rust")
girder("Diagonal brace aft", [(-1.5,-.45,.06),(1.55,3.14,.64)],.24,.33)
girder("Split end brace", [(1.23,.8,.08),(2.51,2.07,.24),(2.83,2.45,.62)],.24,.34,"girder",True)
girder("Twisted floor spar", [(-3.82,-2.08,-.96),(-1.42,-1.66,-.3),(1.56,-2.16,-.51),(3.82,-2.6,-.62)],.34,.40,"rust",True)
girder("Crooked floor spar", [(-3.85,-.63,-.53),(-1.96,-.8,-.88),(.11,-1.14,-.51),(3.92,-1.33,-.42)],.28,.33)
girder("Broken rib", [(-2.83,-.99,-.34),(-3.46,.22,-.06),(-3.74,1.06,.55),(-4.18,1.24,.98)],.29,.34,"rust",True)
girder("Outer knee", [(1.65,-2.16,-.54),(2.39,-.08,-.75),(2.69,.99,-.18)],.27,.32)
girder("Opposite knee", [(-1.6,-1.71,-.59),(-2.05,-.8,-.84),(-2.72,.45,.14)],.21,.28)

main = frame((.63,-.03,.47),(.99,.27,.055),(-.09,.80,.41))
port_shape = [(-1.58,.78),(-.62,.79),(-.66,.55),(-.55,.62),(-.60,.19),(-.49,.26),
              (-.51,-.80),(-.79,-.86),(-.82,-.68),(-.99,-.75),(-1.03,-.51),(-1.43,-.58),
              (-1.39,-.28),(-1.62,-.3)]
skin("Port plate shard",port_shape,main,"pale")
stbd_shape = [(-.56,.80),(1.42,.85),(1.40,.58),(1.27,.53),(1.45,.39),(1.37,-.29),
              (1.18,-.48),(1.22,-.58),(.77,-.64),(.47,-.54),(.39,-.73),(.03,-.73),
              (-.03,-.51),(-.17,-.48),(-.31,-.66),(-.45,-.62),(-.43,.23),(-.55,.18),(-.5,.57),(-.58,.49)]
skin("Starboard plate shard",stbd_shape,main,"pale")
enamel("Salvage orange, port",[(-1.58,.37),(-.64,.47),(-.61,.30),(-.73,.24),(-.67,.11),
                              (-.81,.12),(-.94,.01),(-1.07,.06),(-1.13,-.02),(-1.49,-.04),(-1.53,.11)],main,"orange")
enamel("Salvage orange, starboard",[(-.46,.48),(1.36,.64),(1.27,.54),(1.41,.41),(1.35,.08),
                                   (1.13,.13),(.97,.02),(.84,.10),(.72,-.03),(.52,.01),(.49,-.12),
                                   (.30,-.05),(.15,-.17),(-.04,-.08),(-.23,-.19),(-.44,-.16)],main,"orange")
enamel("Exposed metal",[(.46,.82),(.78,.82),(.71,.72),(.60,.69),(.57,.57),(.48,.59)],main,"rust")
enamel("Port oxidized corner",[(-1.39,-.21),(-1.18,-.20),(-1.15,-.10),(-1.02,-.15),(-1.06,-.31),
                              (-1.18,-.32),(-1.26,-.47),(-1.40,-.45)],main,"verd")

lower = frame((2.4,-1.92,-.40),(.92,.38,.16),(-.10,.74,.48))
outline = [(-1.41,.65),(.29,.65),(.36,.48),(.47,.62),(1.17,.66),(1.10,.39),(1.32,.28),
           (1.17,.18),(1.36,.04),(1.26,-.15),(1.02,-.15),(1.07,-.39),(.74,-.36),
           (.58,-.59),(.08,-.48),(-.07,-.61),(-.43,-.65),(-.55,-.52),(-.97,-.67),(-1.27,-.65),
           (-1.36,-.31),(-1.18,-.27),(-1.36,-.07)]
skin("Bent green strake",outline,lower,"verd")
enamel("Missing green enamel",[(-1.31,.59),(-.60,.59),(-.65,.47),(-.49,.43),(-.66,.21),
                              (-.84,.25),(-.95,.12),(-1.06,.17),(-1.15,.01),(-1.28,.02)],lower,"rust")
enamel("Green strake scars",[(.03,-.31),(.14,-.30),(.32,-.04),(.40,-.08),(.57,.21),
                          (.83,.14),(.94,.25),(.64,.39),(.46,.29),(.40,.38),(.26,.19),(.22,.01),(.12,.04)],lower,"pale")
loose = frame((-.69,-1.72,-.38),(.91,-.28,-.04),(.16,.77,.33))
skin("Snagged keel plate",[(-.96,.44),(.77,.6),(.88,.44),(.65,.29),(.60,-.41),(.39,-.38),
                         (.17,-.81),(-.10,-.71),(-.32,-.77),(-.26,-.38),(-.59,-.23),(-.88,-.22)],loose,"rust")
enamel("Keel plate enamel",[(-.88,.38),(.32,.49),(.25,.23),(.1,.27),(.04,.12),(-.20,.19),(-.3,.01),
                           (-.58,.08),(-.71,-.06),(-.85,-.01)],loose,"verd")
# Two torn skins curl outward from surviving stringers.
for name,path,color in [
    ("Curled port plating",[(-4.24,-2.51,-.70),(-4.10,-2.20,-.36),(-3.77,-1.87,-.04),(-3.36,-1.42,.23)],"rust"),
    ("Rolled verdigris strip",[(-4.55,-.63,-.33),(-4.24,-.18,-.01),(-3.87,.08,.11),(-3.46,.23,.10),(-3.07,.24,-.03)],"verd")]:
    rings=[]
    for i,(x,y,z) in enumerate(path):
        w=.19 if i==0 else .24
        bite=.17 if i==0 else 0
        rings.append([Vector(p) for p in [(x-w,y+(.11 if i==0 else 0),z),(x+w,y-bite,z),(x+w,y-bite,z-.08),(x-w,y+(.11 if i==0 else 0),z-.08)]])
    loft(name,rings,color,.027)

conduit("Starboard hanging hose",[(2.15,1.21,.18),(2.35,.89,-.40),(2.54,.27,-.83),(2.84,-.06,-.89),
                (3.12,.00,-.78),(3.37,.34,-.44),(3.65,1.0,.01),(3.76,1.63,.40)],.085)
conduit("Port hanging hose",[(-3.11,-1.28,-.10),(-3.05,-1.79,-.64),(-2.92,-2.35,-.98),
                (-2.55,-2.66,-1.02),(-2.26,-2.63,-.95),(-1.97,-2.3,-.73),(-1.67,-1.69,-.46)],.080)
for name,panel,points in [("Face",main,[(-1.4,.65),(1.16,.70),(.94,-.38)]),
                          ("Strake",lower,[(-1.12,.43),(.83,-.18)]),
                          ("Keel",loose,[(-.59,.28),(.45,.36)])]:
    for i,(x,y) in enumerate(points):
        pin(f"{name} fastener {i+1}",panel(x,y)+Vector((0,0,.02)),.075)

bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROUND / "blend/girder-cluster.blend"),compress=True)
