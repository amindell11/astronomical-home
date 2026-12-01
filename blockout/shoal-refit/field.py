"""Refit all six appendable wreck field assets and verify each collection independently."""
from math import cos, sin, tau
from pathlib import Path
from runpy import run_path

import bpy
from mathutils import Vector

out = Path(__file__).resolve().parent
base = out.parent
h = run_path(str(base/"shoal-salvage-yard/scripts/hulk.py"))
b, kit = h["b"], h["kit"]
box, beam, axle = h["box"], h["beam"], h["tube_axis"]
panel, deck, R, T = h["armor"], h["deck_plate"], h["R"], h["T"]
V = Vector
bpy.ops.wm.open_mainfile(filepath=str(base/"shoal-fable-r4/blend/shoal-wreck-field.blend"))

colors = {"pale":"#A9A395", "steel":"#62625E", "verd":"#54796F", "orange":"#AA7046",
          "rust":"#87563F", "rustdk":"#553A32", "girder":"#6A4839", "gun":"#465953",
          "tan":"#987F69", "rope":"#94795F", "slate":"#343432", "steeldk":"#383D3B"}
mats = {key:kit["cel"]("Field | "+key,color) for key,color in colors.items()}
mats["ink"] = bpy.data.materials["ink"]


def pipe(mat, pts, r, bands=None):
    kit["pipe"](b,mat,pts,r,bend=min(r*2,.17),collars=bands)


def rod(mat, p, q, radius):
    direction=V(q)-V(p)
    axle(mat,p,direction,[(radius,0),(radius,direction.length)],8)


def valve(origin,axis,rad):
    p,d=V(origin),V(axis).normalized()
    rot=d.to_track_quat("Z","Y").to_matrix()
    def point(angle,r,depth):
        return p+rot@V((r*cos(angle),r*sin(angle),depth))
    rim=[point(tau*i/12,rad,.11) for i in range(12)]
    kit["tube"](b,"rust",rim,.037 if rad>.2 else .018,sides=6,smooth=0,closed=True)
    for i in range(3):
        beam("steel",p+d*.09,point(tau*i/3,rad,.11),rad*.20,rad*.12)
    axle("pale",p,d,[(rad*.28,0),(rad*.28,.15)],8)


def tower():
    root=bpy.data.objects["Snapped bridge tower"]
    with b.push(root.matrix_world @ R("Z",-9) @ R("X",-64) @ R("Z",28)):
        b.begin("Bridge pressure trunk and access cover")
        box("rustdk",(.45,.30,1.80),(1.04,.69,.13),.11)
        box("verd",(.48,.30,1.89),(.86,.56,.12),.089)
        box("gun",(.47,.30,1.953),(.57,.39,.042),.062)
        for x in (.27,.47,.67):
            beam("steel",(x,.16,1.986),(x+.03,.44,2.006),.077,.045)
        for y in (.50,.78):
            pipe("gun",[(.41,y,1.88),(.24,y,1.88),(-.12,y,1.90),(-.45,y+.19,1.90),
                        (-.70,y+.19,1.88),(-.82,y+.19,1.77)],.043)
        b.begin("Severed bridge utility riser")
        pipe("verd",[(-1.15,-1.04,-.55),(-1.30,-1.10,-.72),(-1.47,-1.11,-1.22),
                     (-1.54,-1.19,-1.44),(-1.56,-1.20,-1.93),(-1.63,-1.34,-2.06)],.074)
        for x,z in [(-1.39,-.98),(-1.555,-1.65)]:
            box("gun",(x,-1.15,z),(.28,.18,.12),.035)
        for x,z in [(-.61,-1.54),(.20,-2.14)]:
            pts=[(x,-1.02,z),(x+.45,-1.05,z),(x+.47,-1.26,z-.05),
                 (x+.32,-1.22,z-.07),(x+.23,-1.30,z-.10),(x+.01,-1.24,z-.08)]
            panel("tan",pts,.043)


def shuttle():
    b.begin("Shuttle wing inspection well and hydraulic ram")
    with b.push(T(-1.94,.35,-.32) @ R("Z",-9)):
        for y in (-.14,.13):
            beam("gun",(-.35,y,0),(.59,y,0),.067,.07)
        axle("verd",(-.26,0,.082),(1,0,0),[(.074,0),(.115,.08),(.115,.46),(.078,.50)],8)
        rod("steel",(.21,0,.082),(.55,0,.082),.049)
        for x in (-.19,.16):
            axle("rust", (x,0,.082),(1,0,0),[(.128,0),(.128,.044)],8)
    b.begin("Shuttle port frame and coolant manifold")
    pipe("verd",[(-.705,.56,.38),(-.69,.59,.56),(-.51,.63,.78),(-.28,.63,.82),
                 (-.19,.60,.78)],.037)
    beam("rust",(-.69,.555,.43),(-.56,.60,.70),.075,.081)
    pipe("steel",[(.65,.57,.38),(.66,.61,.49),(.53,.69,.59)],.035)
    for x in (-.41,.38):
        pipe("gun",[(x,1.14,.50),(x,1.28,.66),(x,1.68,.58),(x,1.95,.44)],
             .055)
        axle("pale",(x,1.44,.633),(0,1,-.20),[(.067,0),(.067,.075)],8)
    b.begin("Shuttle wing-root service lids")
    for x in (1.05,1.38):
        panel("gun",[(x,-.39,-.116),(x+.25,-.35,-.138),(x+.21,-.03,-.132),
                     (x-.03,-.10,-.106)],.039)
        beam("tan",(x+.065,-.30,-.083),(x+.168,-.267,-.100),.036,.033)


def hull():
    hp=kit["hp"]
    b.begin("Hauler open inspection casing")
    outer=[(-1.96,23),(.56,23),(.82,28),(.78,41),(.37,45),(-1.91,44),(-2.12,39)]
    def patch(mat,coords,rise,thick):
        a=[hp(x,p,rise) for x,p in coords]
        c=[hp(x,p,rise-thick) for x,p in coords]
        kit["thicken"](b,mat,a,c,[tuple(range(len(a)))])
    patch("rustdk",outer,.225,.16)
    patch("slate",[(-1.77,26),(.45,26),(.54,29),(.48,40),(-1.80,41)],.248,.043)
    for x in (-1.54,-1.11,-.68,-.25,.18):
        p,q=hp(x,27,.308),hp(x+.16,39,.33)
        beam("steel",p,q,.10,.085)
    patch("verd",[(-2.05,22),(-.27,22),(-.49,27),(-.78,29),(-1.99,29)],.36,.13)
    patch("pale",[(.48,26),(.81,28),(.78,40),(.47,43),(.34,37)],.318,.09)
    b.begin("Hauler torn inner deck and suspended service lines")
    for y,end in [(-1.28,3.52),(-.60,3.15)]:
        beam("rustdk",(-.37,y,-.78),(end,y,-.78),.15,.17)
        beam("steel",(-.35,y,-.65),(end+.15,y,-.65),.21,.075)
    panel("verd",[(.21,-1.47,-.55),(2.10,-1.47,-.55),(2.91,-1.05,-.45),
                  (2.44,-1.01,-.47),(2.57,-.85,-.38),(2.27,-.75,-.47),
                  (2.47,-.40,-.48),(.21,-.40,-.55)],.105)
    for za in (0,.22):
        pipe("gun" if za==0 else "tan",[(.42,-2.62,.63+za),(1.22,-2.62,.44+za),
             (1.72,-2.62,.06+za),(2.42,-2.60,.04+za),(2.86,-2.44,.46+za)],.065)
    patch("verd",[(.15,-14),(2.30,-14),(2.71,-6),(2.44,-4),(2.57,1),(1.99,-1),(.30,-1)],.15,.081)
    for x in (.60,1.13):
        patch("tan",[(x,-13),(x+.22,-13),(x+.28,-7),(x+.06,-7)],.175,.034)
    b.begin("Hauler sacrificial belt and peeled roof edges")
    for mat,coords in [
        ("rust",[(-4.41,-14),(-3.69,-14),(-3.80,-11),(-3.92,-10),(-3.95,-6),(-4.14,-8),(-4.33,-5)]),
        ("rust",[(-.28,18),(.72,18),(.56,20),(.33,20),(.37,23),(.12,21),(-.11,24),(-.14,21)]),
        ("steel",[(1.41,4),(2.76,7),(2.41,7.7),(2.36,9),(1.96,7.5),(2.04,6.8)]),
        ("rust",[(.97,53),(1.76,54),(1.51,59),(1.36,58),(1.13,61),(1.17,56)]),
        ("verd",[(-2.25,69),(-.62,69),(-.81,75),(-1.32,74),(-1.47,77),(-2.09,75)])]:
        patch(mat,coords,.15,.052)
    for x,limit in [(.55,119),(2.4,127)]:
        for a in range(59,limit,8):
            beam("tan" if x<1 else "steel",hp(x+.04,a,-.22),hp(x+.04,min(a+8,limit),-.22),.115,.12)
    for x,z in [(-2.19,.18),(-.73,.06)]:
        box("gun",(x,-3.62,z),(.36,.19,.45),.055)
    pipe("steel",[(-2.18,-3.69,.20),(-2.00,-3.70,.03),(-1.15,-3.70,.03),
                  (-.74,-3.68,.14)],.055)


def engine():
    b.begin("Drive cooling jackets and nozzle retaining shoes")
    for sign in (-1,1):
        y=1.5*sign
        for a in (.43,1.39,2.35):
            c,s=cos(a)*sign,sin(a)
            p=(-3.41,y+1.26*c,1.26*s)
            q=(-2.03,y+1.28*c,1.28*s)
            beam("rustdk",p,q,.18,.18)
            beam("tan",(-3.35,p[1]+.054*c,p[2]+.054*s),(-2.92,q[1]+.054*c,q[2]+.054*s),.23,.11)
        axle("rustdk",(-2.78,y,1.15),(0,0,1),[(.29,0),(.29,.15),(.24,.19)],10)
        axle("verd",(-2.78,y,1.32),(0,0,1),[(.20,0),(.20,.09)],8)
    b.begin("Drive heat exchanger and torn connections")
    for y in (-.57,.10):
        axle("gun",(-.43,y,1.58),(1,0,0),[(.19,0),(.24,.10),(.24,.98),(.14,1.12)],10)
        for x in (-.26,.33):
            axle("tan",(x,y,1.58),(1,0,0),[(.25,0),(.25,.09)],10)
        pipe("verd",[(.65,y,1.59),(.83,y,1.59),(.91,y-.20,1.46),(.91,y-.20,1.28)],.077)
    panel("pale",[(-.55,-1.16,1.365),(.76,-1.16,1.365),(.89,-.99,1.365),
                  (.55,-.88,1.365),(.46,-.95,1.365),(-.52,-.89,1.365)],.069)
    for x in (-.37,.65):
        axle("rustdk",(x,-1.01,1.37),(0,0,1),[(.06,0),(.06,.037)],6)
    for x in (-.51,.11):
        pts=[(x+.09,-2.42,.46),(x+.45,-2.42,.46),(x+.71,-1.75,1.02),
             (x+.45,-1.71,1.06),(x+.39,-1.91,.91),(x+.22,-1.92,.90)]
        panel("tan" if x<0 else "rust",pts,.072)
    for y,z,s in [(.90,.28,1),(-.35,-.55,-1)]:
        for off in (-.10,.10):
            pipe("gun",[(2.97,y+off,z),(3.25,y+off,z),(3.58,y+off,z+.15*s),
                        (3.82,y+off+.08,z+.04*s)],.068)


def girder():
    b.begin("Truss salvage trolley and split brake")
    with b.push(T(2.76,1.39,.36) @ R("Z",17) @ R("Y",-6)):
        for y in (-.30,.30):
            box("rustdk",(0,y,0),(1.24,.13,.57),.11)
            for x in (-.37,.38):
                axle("steel",(x,y-.10,.07),(0,1,0),[(.184,0),(.184,.20)],10)
        box("verd",(-.10,0,.34),(1.33,.79,.23),.11)
        box("gun",(-.19,0,.505),(.73,.63,.18),.065)
        valve((.24,-.41,.02),(0,-1,0),.265)
    b.begin("Truss severed tray and captured cable")
    a=V((-3.14,-1.17,.34));d=V((.89,.42,.045));n=V((-.40,.90,.06))
    def p(x,y,z):return a+d*x+n*y+V((0,0,z))
    panel("verd",[p(-.4,-.30,.015),p(.79,-.30,.015),p(1.51,.75,.22),
                  p(1.28,.69,.24),p(1.27,.95,.32),p(.98,.73,.25),p(.64,.96,.20),
                  p(.24,.86,.13)],.10)
    for u in (.02,.55):
        beam("rustdk",p(u,-.28,.10),p(u+.47,.73,.25),.095,.16)
    for y in (0,.16):
        pts=[(-2.22,1.58+y,.91),(-2.62,1.10+y,.70),(-2.77,.34+y,.18),
             (-2.62,-.31+y,-.17),(-2.17,-.64+y,.26)]
        kit["tube"](b,"gun",pts,.061,sides=8,smooth=4)
    b.begin("Truss web gussets and captive clevis")
    for pts in [
        [(-2.18,1.32,1.035),(-1.89,1.31,1.035),(-1.39,1.90,1.11),
         (-1.50,2.00,1.115),(-2.09,1.77,1.050),(-2.30,1.65,1.02)],
        [(1.13,2.75,.962),(1.75,2.91,.90),(1.91,3.08,.80),
         (1.46,3.12,.95),(.88,2.91,.98)],
        [(-3.82,-1.59,.304),(-3.50,-1.65,.325),(-3.08,-1.26,.374),
         (-3.20,-1.02,.37),(-3.72,-1.25,.33)]]:
        panel("steel",pts,.11)
        for x,y,z in (pts[1],pts[-2]):
            axle("tan",(x,y,z+.016),(0,0,1),[(.065,0),(.059,.048)],6)


def pod():
    b.begin("Pod fleet-angle guide and roller fairlead")
    for x in (1.40,1.98):
        beam("gun",(x,-.94,.94),(x,-1.53,.32),.14,.16)
        box("verd",(x,-1.40,.38),(.20,.53,.23),.055)
    axle("rustdk",(1.27,-1.41,.42),(1,0,0),[(.16,0),(.16,.85)],10)
    axle("steel",(1.53,-1.41,.43),(1,0,0),[(.18,0),(.095,.10),(.095,.23),(.18,.32)],10)
    for x in (1.28,2.04):
        axle("tan",(x,-1.41,.42),(1,0,0),[(.19,0),(.19,.095)],8)
    b.begin("Pod drum gear and hydraulic accumulator")
    axle("gun",(2.28,0,.92),(1,0,0),[(.58,0),(.58,.16),(.48,.23)],12)
    for i in range(8):
        a=tau*i/8
        axle("rust",(2.47,.37*cos(a),.92+.37*sin(a)),(1,0,0),[(.066,0),(.063,.07)],6)
    axle("verd",(2.47,0,.92),(1,0,0),[(.29,0),(.29,.10),(.21,.15)],8)
    for x in (.49,1.11):
        axle("gun",(x,-1.20,-.895),(1,0,0),[(.365,0),(.365,.105)],10)
    pipe("verd",[(1.52,-1.20,-.90),(1.82,-1.20,-.90),(1.94,-1.20,-.72),
                 (1.94,-1.20,-.32),(2.12,-1.02,-.21)],.079)
    for y in (-.79,.79):
        for x in (-.53,.49):
            axle("tan",(x,y,1.55),(1,0,0),[(.132,0),(.132,.11)],8)
    valve((.31,0,1.49),(0,0,1),.22)


assets=[
    ("Snapped bridge tower","Snapped bridge tower",tower),
    ("Stripped crew shuttle","Stripped crew shuttle",shuttle),
    ("hull-section | source","hull-section",hull),
    ("engine-block | source","engine-block",engine),
    ("girder-cluster | source","Girder cluster",girder),
    ("salvage-pod | source","salvage-pod",pod),
]

for source,target,draw in assets:
    owner=bpy.data.collections[target]
    for obj in list(owner.objects):
        if obj.type!="MESH" or "/ ink" in obj.name.lower(): continue
        for slot in obj.material_slots:
            if not slot.material: continue
            key=slot.material.name.split(".")[0]
            if draw==engine and obj.name.startswith("Armour") and key=="orange":key="verd"
            if draw==pod and obj.name.startswith("Bumper pipes") and key=="orange":key="verd"
            if key in mats and key!="ink":
                slot.link="OBJECT"
                slot.material=mats[key]
    oldroot=owner.objects.get(target)
    draw()
    kit["INK"]=.009 if draw==shuttle else .017
    label=target+" | refit fittings"
    root,tris=b.finish(label,mats,bpy.context.scene)
    details=bpy.data.collections[label]
    ink=next(c for c in bpy.context.scene.collection.children if c.name.startswith("Ink preview"))
    for obj in list(ink.objects):
        details.objects.link(obj)
        ink.objects.unlink(obj)
        obj.hide_set(True)
    bpy.data.collections.remove(ink)
    if oldroot:
        root.parent=oldroot
        root.matrix_parent_inverse=oldroot.matrix_world.inverted()
    for obj in details.objects:
        if obj.type=="EMPTY":obj.empty_display_size=.045
        elif "/ ink" not in obj.name.lower(): assert not obj.data.validate(),obj.name
    owner.children.link(details)
    bpy.context.scene.collection.children.unlink(details)
    print("REFIT",source,tris)
    b.parts.clear()
    b.begin("Part")

bpy.context.preferences.filepaths.save_version=0
file=out/"field.blend"
bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True)
for source,target,_ in assets:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(file)) as (available,loaded):
        loaded.collections=[source]
    collection,=loaded.collections
    instance=bpy.data.objects.new("Field append check",None)
    bpy.context.scene.collection.objects.link(instance)
    instance.instance_type="COLLECTION"
    instance.instance_collection=collection
    bpy.context.view_layer.update()
    evaluated={e.object.original for e in bpy.context.evaluated_depsgraph_get().object_instances if e.is_instance}
    details=bpy.data.collections[target+" | refit fittings"]
    solids={o for o in details.objects if o.type=="MESH" and "/ ink" not in o.name.lower()}
    assert solids and solids<=evaluated,source
    assert all(o.library is None and o.data.library is None for o in solids),source
    print("APPENDED",source,len(solids),"refit meshes")
