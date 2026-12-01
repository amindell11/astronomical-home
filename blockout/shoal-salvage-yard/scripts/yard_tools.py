"""Rebuild the three free-floating salvage tools with Blender 5.1."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve()
SOURCE = HERE.parents[2] / "shoal-fable-r1/scripts/shoal_fable_r1.py"
kit = {"__file__": str(SOURCE)}
args = sys.argv
sys.argv = [args[0], "--", ".", "."]
try:
    exec(compile(SOURCE.read_text().rsplit("\nmain()", 1)[0], str(SOURCE), "exec"), kit)
finally:
    sys.argv = args

T, R = kit["T"], kit["R"]


def box(mat, at, size, chamfer=.08):
    kit["box"](b, mat, at, size, min(chamfer, min(size[:2])*.38))


def beam(mat, p, q, width, height=None):
    height = width if height is None else height
    b.prism(mat,p,q,width,height,min(width,height)*.12,taper=.92)


def lathe(mat, p, q, profile, sides=12):
    kit["can"](b, mat, p, q, profile, sides)


def cylinder(mat, p, q, radius, sides=12):
    lathe(mat,p,q,[(radius,0),(radius,(Vector(q)-Vector(p)).length)],sides)


def slab(mat, outline, z, thick):
    kit["flat"](b,mat,outline,thick,T(0,0,z))


def hose(mat, pts, radius):
    kit["tube"](b,mat,pts,radius,sides=8,smooth=3)


def pivot(x,y,z,r):
    lathe("steeldk",(x,y,z-.48),(x,y,z+.48),[(r,0),(r,.15),(.87*r,.20),(.87*r,.76),(r,.81),(r,.96)])
    lathe("rust",(x,y,z+.48),(x,y,z+.58),[(r*.78,0),(r*.74,.10)])
    cylinder("steel",(x,y,z+.57),(x,y,z+.64),r*.31,8)


def ram(p,q,r):
    a,c=Vector(p),Vector(q)
    d=c-a
    cylinder("steel",a+.53*d,c,r*.56)
    lathe("gun",a,c,[(r*.84,0),(r,.08*d.length),(r,.60*d.length),(r*1.16,.62*d.length),
                     (r*1.16,.69*d.length),(r*.72,.70*d.length)])
    cylinder("orange",a+.15*d,a+.24*d,r*1.04)


def cutter():
    b.begin("Counterweight and main frame")
    keel=[(-7.7,-2.9),(-6.7,-4.7),(-5.1,-5.25),(-2.9,-4.76),(-2.42,-3.23),(-3.38,-2.44),
          (-3.45,2.36),(-2.4,3.36),(-3.4,4.54),(-5.52,4.40),(-7.52,2.94),(-8.10,.96)]
    slab("steeldk",keel,-.29,1.24)
    shoulder=[(-7.33,-2.93),(-6.55,-4.15),(-5.04,-4.58),(-3.65,-4.20),(-3.76,-3.34),(-4.44,-2.63),
              (-4.47,2.79),(-3.48,3.51),(-3.86,4.00),(-5.23,3.93),(-6.91,2.77),(-7.65,.90)]
    slab("verd",shoulder,.39,.34)
    b.begin("Rail throat and gripper pads")
    box("rust",(-3.58,0,-.03),(.7,5.14,1.46),.18)
    for y in (-1.67,0,1.67):
        box("gun",(-3.10,y,.0),(.38,1.16,1.16),.12)
        for z in (-.31,.03,.37):
            box("steel",(-2.87,y,z),(.18,1.06,.115),.04)
    b.begin("Backbone access panels")
    for y in (-2.42,-.08,2.39):
        with b.push(T(-6.82,y,.73) @ R("Z",7*y)):
            box("rustdk",(0,0,0),(1.04,1.62,.28))
            box("verd",(0,0,.15),(.87,1.53,.13))
            box("pale",(0,.47,.235),(.62,.17,.06),.03)
    for y in (-2.98,2.80):
        with b.push(T(-7.03,y,-.25) @ R("Z",17*(1 if y>0 else -1))):
            cylinder("rustdk",(0,0,0),(-1.1,0,0),.52)
            lathe("gun",(-.76,0,0),(-1.74,0,0),[(.34,0),(.35,.24),(.53,.78),(.54,.96),(.36,.96),(.29,.69)])
            cylinder("rust",(-.87,0,0),(-1.06,0,0),.49)
            cylinder("steeldk",(-1.60,0,0),(-1.66,0,0),.33)
    b.begin("Pressure cab")
    with b.push(T(-5.25,-.16,1.04) @ R("Z",-11)):
        kit["shell"](b,"gun",[(-1.30,1.32,.65,.19,.03),(-1.08,1.61,.97,.21,.17),(.75,1.45,.88,.20,.20),(1.18,.97,.56,.14,.07)])
        kit["shell"](b,"pale",[(-1.06,1.38,.24,.10,.67),(-.72,1.48,.32,.10,.72),(.43,1.41,.32,.08,.70),(.99,.99,.15,.05,.56)])
        box("rust",(-.76,.00,.895),(.38,.80,.09),.09)
        for s in (-1,1):
            beam("orange",(.32,s*.56,.59),(.90,s*.40,.50),.085,.095)
            beam("win",(.46,s*.52,.55),(.79,s*.43,.50),.065,.065)
        box("rust",(-.04,.66,.40),(.52,.24,.50),.08)
        box("steel",(-.04,.81,.40),(.35,.08,.36),.035)
        box("win",(-.02,.855,.49),(.15,.022,.06),.012)
        cylinder("gun",(-.83,-.55,.68),(-.86,-.58,1.59),.055)
        cylinder("orange",(-.86,-.58,1.48),(-.87,-.58,1.65),.055)
    b.begin("Receiver backbone")
    for y in (-1,1):
        a=(-4.60,y*1.63,-1.09); c=(-6.8,y*2.28,-1.09)
        cylinder("rustdk",a,c,.48)
        for t in (.19,.76):
            va,vb=Vector(a),Vector(c)
            cylinder("gun",va+(vb-va)*t,va+(vb-va)*(t+.083),.54)
    b.begin("Fixed jaw lattice")
    inside=[(-4.46,-3.48,-.18),(-.15,-3.13,-.12),(3.61,-2.99,-.01),(7.65,-2.45,.05)]
    outside=[(-5.18,-4.67,-.17),(-.31,-4.82,-.13),(3.63,-4.17,-.05),(7.78,-3.22,.03)]
    for rail in [inside,outside]:
        for a,c in zip(rail,rail[1:]):
            beam("rust",a,c,.40,.82)
            av,cv=Vector(a)+Vector((0,0,.45)),Vector(c)+Vector((0,0,.45))
            beam("girder",av,cv,.47,.12)
    for i in range(3):
        midpoint=(Vector(outside[i])+Vector(outside[i+1]))/2
        beam("gun",inside[i],midpoint,.26,.42)
        beam("gun",midpoint,inside[i+1],.26,.42)
        beam("steel",inside[i],outside[i],.22,.41)
    slab("orange",[(-3.10,-3.49),(-3.19,-4.51),(-1.14,-4.65),(-.85,-4.24),(-.79,-3.45)],.37,.25)
    slab("pale",[(1.35,-3.12),(1.25,-4.44),(2.05,-4.36),(2.15,-3.07)],.28,.16)
    b.begin("Fixed jaw shoe")
    slab("gun",[(6.63,-3.57),(8.05,-3.38),(8.63,-2.85),(8.39,-1.77),(7.51,-1.81),(7.51,-2.46),(6.69,-2.56)],.05,1.16)
    slab("pale",[(6.92,-3.26),(7.98,-3.11),(8.38,-2.80),(8.26,-2.30),(7.70,-2.34),(7.70,-2.66),(6.94,-2.81)],.70,.19)
    for x in (7.66,7.99,8.29):
        beam("steel",(x,-2.18,.18),(x+.015,-1.63,.19),.16,.62)
    b.begin("Cutter boom | shoulder")
    a=(-4.01,3.68,.16); k=(.24,5.05,.56); head=(5.26,3.53,.10)
    for z in (-.48,.38):
        off=Vector((0,0,z))
        beam("orange",Vector(a)+off,Vector(k)+off,.76,.42)
    beam("rustdk",a,k,.52,.78)
    ram((-3.43,2.92,.53),(.39,4.66,.77),.24)
    hose("slate",[(-4.70,2.97,.46),(-4.18,4.55,.61),(-2.68,4.74,.63),(-.64,5.65,.55),(.43,5.51,.43)],.12)
    b.begin("Cutter boom | telescoping arm")
    beam("verd",k,(3.79,4.03,.21),.94,.78)
    beam("pale",(2.78,4.33,.29),head,.54,.52)
    for t in (.15,.66):
        lo,hi=Vector(k),Vector((3.79,4.03,.21))
        beam("rust",lo+(hi-lo)*t,lo+(hi-lo)*(t+.095),1.0,.85)
    ram((.84,5.14,.83),(4.6,3.96,.48),.18)
    hose("rustdk",[(.42,5.07,.25),(1.21,4.09,-.18),(2.97,3.81,-.24),(4.74,3.66,.02)],.09)
    for name,point,r in [("Shoulder pin",a,.73),("Elbow pin",k,.57),("Wrist pin",head,.36)]:
        b.begin(name); pivot(*point,r)
    b.begin("Thermal shear")
    with b.push(T(*head) @ R("Z",-32)):
        slab("rust",[(0,.38),(.77,.37),(1.24,-.16),(1.15,-1.07),(.79,-1.46),(.67,-1.08),(.76,-.50),(.24,-.37),(-.25,-.33)],.01,.66)
        slab("orange",[(.06,.30),(.72,.28),(1.12,-.16),(1.02,-.61),(.83,-.67),(.68,-.36),(.23,-.22)],.40,.17)
        cylinder("gun",(.06,-.13,.02),(.02,-.84,.03),.29)
        lathe("steel",(.02,-.68,.03),(.0,-1.47,.03),[(.27,0),(.25,.24),(.13,.54),(.115,.74)])
        cylinder("ember",(0,-1.40,.03),(0,-1.49,.03),.10,8)
    b.begin("Shoulder wear")
    for x,y in [(-5.62,-3.68),(-6.72,1.71),(-6.43,-2.23),(-4.59,3.44),(-6.48,.79)]:
        slab("rust",[(x-.25,y-.07),(x-.01,y-.13),(x+.11,y-.07),(x+.31,y+.01),(x+.12,y+.09),(x+.04,y+.05),(x-.11,y+.11)],.585,.025)
    b.begin("Hydraulic supply")
    for y in (-1,1):
        hose("rustdk",[(-7,y*1.9,.24),(-6.57,y*3.18,.59),(-5.65,y*3.55,.58),(-4.83,y*3.09,.60)],.14)
        hose("orange",[(-6.83,y*1.95,.25),(-6.34,y*3.10,.70),(-5.54,y*3.39,.69),(-4.88,y*2.91,.58)],.06)

    b.begin("Hull doubler and pump inspection covers")
    for outline,color in [
        ([(-7.60,-1.22),(-6.12,-1.88),(-5.97,-1.36),(-7.38,-.69)],"rust"),
        ([(-7.41,-.69),(-6.00,-1.32),(-5.84,-.88),(-7.21,-.25)],"verd"),
        ([(-6.81,2.28),(-6.12,1.99),(-5.48,2.57),(-5.56,2.74),(-5.39,2.94),(-5.85,3.12)],"pale"),
        ([(-5.36,-3.53),(-4.91,-3.93),(-4.31,-3.54),(-4.32,-3.29),(-4.65,-3.20),(-4.84,-3.29),(-5.06,-3.19)],"rust")]:
        slab(color,outline,.635,.08)
    for i in range(4):
        beam("gun",(-6.55+i*.15,-2.98,.64),(-6.20+i*.15,-2.75,.64),.10,.13)
    b.begin("Boom inspection plates")
    av,kv=Vector(a),Vector(k)
    for start,end,color in ((.20,.39,"rust"),(.40,.73,"orange"),(.76,.84,"pale")):
        p,q=av+(kv-av)*start,av+(kv-av)*end
        beam(color,p+Vector((0,0,.61)),q+Vector((0,0,.61)),.46,.12)
    for i in (.28,.57,.82):
        p=av+(kv-av)*i
        cylinder("steel",p+Vector((0,0,.68)),p+Vector((0,0,.73)),.073,8)
    b.begin("Cab roof insert")
    with b.push(T(-5.25,-.16,1.04) @ R("Z",-11)):
        slab("rust",[(-.17,-.41),(.32,-.42),(.65,-.24),(.68,.23),(.39,.42),(-.16,.41)],.88,.105)
        slab("gun",[(-.10,-.33),(.28,-.34),(.56,-.19),(.57,.16),(.32,.33),(-.10,.33)],.955,.07)
        for y0 in (-.22,.03):
            slab("win",[(-.027,y0),(.27,y0),(.34,y0+.081),(-.027,y0+.093)],1.001,.028)
    b.begin("Mooring points and pipe guards")
    for x,y in ((-4.55,-4.08),(-5.8,3.35),(-5.76,-2.57)):
        beam("rustdk",(x-.27,y-.09,.66),(x-.16,y-.10,.93),.14)
        beam("steel",(x-.16,y-.10,.93),(x+.21,y-.08,.93),.14)
        beam("rustdk",(x+.21,y-.08,.93),(x+.29,y-.07,.66),.14)
    b.begin("Clamp wear strips")
    for j in range(3):
        with b.push(T(7.49+j*.25,-2.74,.825) @ R("Z",-22)):
            box("rust",(0,0,0),(.089,.35,.057),.012)
    for x,y in [(-1.0,-3.46),(2.37,-3.13),(5.28,-2.98)]:
        cylinder("steeldk",(x,y,.52),(x,y,.61),.16,10)
        cylinder("steel",(x,y,.60),(x,y,.64),.09,8)

def sled():
    b.begin("Twin plate runners")
    for sign in (-1,1):
        y=sign*.93
        beam("rustdk",(-2.75,y,-.32),(2.62,y,-.32),.37,.38)
        with b.push(T(0,y,0)):
            for x in (-2.67,2.52):
                box("verd",(x,0,-.22),(.78,.61,.42),.15)
                box("rust",(x,sign*.29,-.20),(.57,.12,.30),.04)
                cylinder("steeldk",(x-.14,sign*.31,-.22),(x-.14,sign*.38,-.22),.10)
    for x in (-1.68,.04,1.70):
        beam("gun",(x,-1.21,-.13),(x,1.21,-.13),.32,.32)
    b.begin("Nested hull plates")
    layers=[
        ("rust",[(-2.30,-.74),(1.84,-.89),(2.37,-.39),(2.30,.71),(-2.06,.82),(-2.38,.57)]),
        ("gun",[(-2.23,-.84),(1.57,-.87),(1.82,-.64),(2.30,-.58),(2.12,.74),(-1.95,.84),(-2.26,.61)]),
        ("verd",[(-2.44,-.71),(-1.82,-.90),(1.92,-.80),(2.42,-.31),(2.32,.40),(1.89,.45),(1.64,.71),(-2.08,.83)]),
        ("rustdk",[(-2.19,-.60),(1.78,-.73),(2.21,-.31),(2.04,.58),(1.43,.76),(-1.96,.82),(-2.16,.60)]),
        ("pale",[(-2.26,-.56),(-2.04,-.81),(1.74,-.77),(1.82,-.50),(2.23,-.37),(2.16,-.20),(2.31,-.12),
                 (2.06,.56),(1.68,.65),(1.50,.52),(1.27,.69),(-1.96,.72),(-2.30,.43)])]
    for i,(mat,points) in enumerate(layers):
        with b.push(R("Z",(-2,3,-3,2,1)[i])):
            slab(mat,points,.12+i*.141,.13)
    slab("orange",[(-1.49,-.71),(-.99,-.72),(-.97,-.42),(-1.08,-.33),(-.99,-.19),(-1.11,.46),(-1.21,.60),(-1.63,.57)],.76,.027)
    slab("verd",[(.68,-.67),(1.71,-.67),(1.78,-.48),(1.93,-.38),(1.64,-.32),(1.53,-.44),
                 (1.28,-.43),(1.14,-.34),(1.01,-.42),(.81,-.38)],.76,.027)
    b.begin("Cargo hold-downs")
    for x,s in ((-1.79,1),(1.08,-1)):
        with b.push(T(x,0,0) @ R("Z",s*8)):
            straps=[(-1.17,-.21),(-1.20,.06),(-.84,.72),(-.74,.82),(.71,.82),(.82,.76),(1.19,.03),(1.15,-.20)]
            for (y,z),(yt,zt) in zip(straps,straps[1:]):
                beam("rust",(0,y,z),(0,yt,zt),.156,.082)
            box("gun",(0,-.10,.887),(.29,.36,.14),.04)
            box("orange",(0,-.08,.966),(.203,.15,.065),.018)
            for s in (-1,1):
                box("rustdk",(0,s*1.19,-.16),(.33,.17,.28),.04)
    b.begin("Tow bridles")
    for x,s in ((-2.68,-1),(2.63,1)):
        for side in (-1,1):
            beam("rust",(x,.67*side,-.26),(x+.39*s,.21*side,-.26),.16,.15)
        beam("steel",(x+.39*s,-.21,-.26),(x+.39*s,.21,-.26),.17,.15)


def winch():
    b.begin("Axle housing")
    for side in (-1,1):
        with b.push(T(0,side*.55,0)):
            slab("verd",[(-1.24,-.15),(-1.36,.02),(-1.07,.23),(.53,.21),(.85,.06),(.79,-.18)],-.12,.51)
            slab("pale",[(-1.10,-.12),(-.99,.16),(-.62,.16),(-.55,-.12)],.18,.14)
        cylinder("gun",(-.31,side*.45,.12),(-.31,side*.79,.12),.58)
        cylinder("rust",(-.31,side*.72,.12),(-.31,side*.86,.12),.42)
        cylinder("steel",(-.31,side*.82,.12),(-.31,side*.90,.12),.19,8)
    b.begin("Cable drum")
    cylinder("steeldk",(-.31,-.47,.14),(-.31,.47,.14),.385)
    turns=8
    helix=[]
    for i in range(turns*14+1):
        angle=math.tau*i/14
        helix.append((-.31+.415*math.cos(angle),-.44+.88*i/(turns*14),.14+.415*math.sin(angle)))
    kit["tube"](b,"tan",helix,.060,sides=6,smooth=0)
    for side in (-1,1):
        cylinder("orange",(-.31,.43*side,.14),(-.31,.52*side,.14),.57,16)
    b.begin("Fairlead and captive line")
    for y in (-.43,.43):
        beam("steel",(.24,y,.06),(.70,y*.57,.26),.17,.22)
    cylinder("gun",(.68,-.27,.24),(.68,.27,.24),.14)
    hose("rope",[(.05,.43,.31),(.36,.26,.38),(.67,.08,.40),(.96,.0,.26),(1.26,-.10,.16)],.065)
    b.begin("Tow hook")
    with b.push(T(1.41,-.11,.15) @ R("Z",-10)):
        cylinder("gun",(-.27,0,0),(.06,0,0),.17)
        slab("orange",[(-.14,.08),(.10,.20),(.24,.43),(.56,.44),(.76,.23),(.56,.25),(.42,.22),(.28,.07),(.20,-.03),(.03,-.12)],0,.18)
        slab("gun",[(-.09,-.09),(.08,-.20),(.24,-.28),(.51,-.23),(.66,-.07),(.48,-.09),
                    (.29,-.11),(.18,.05),(.03,.11)],0,.17)
        cylinder("steel",(.1,.0,.075),(.1,.0,.14),.12,8)
    b.begin("Mount sockets")
    for y in (-.5,.5):
        cylinder("gun",(-.94,y,-.31),(-.94,y,-.48),.18)
        cylinder("rust",(.52,y,-.31),(.52,y,-.45),.14)


def cradle():
    b.begin("Rib saddle")
    slab("gun",[(-.69,-.53),(.43,-.54),(.73,-.31),(.63,.37),(.38,.54),(-.64,.47)],.16,.29)
    box("verd",(-.02,.00,.37),(.99,.77,.17),.12)
    for s in (-1,1):
        with b.push(T(0,.43*s,.04)):
            beam("rustdk",(-.43,0,.13),(-.43,.07*s,-.44),.26,.23)
            beam("rust",(-.43,.07*s,-.44),(.24,.07*s,-.47),.19,.15)
            beam("steel",(.24,.07*s,-.47),(.26,-.11*s,-.40),.20,.14)
            cylinder("steel",(-.43,.08*s,-.15),(-.42,.21*s,-.15),.135,8)
    cylinder("steeldk",(0,0,.38),(0,0,.63),.47,14)
    cylinder("rust",(0,0,.57),(0,0,.67),.43,14)
    b.begin("Cutter pedestal")
    box("verd",(0,0,.79),(.69,.68,.37),.105)
    shoulder=Vector((.13,.02,.86)); elbow=Vector((1.31,1.13,1.93))
    wrist=Vector((3.12,.10,1.42)); tip=Vector((3.58,-.31,-.08))
    b.begin("Short lift links")
    for side in (-1,1):
        o=Vector((0,side*.20,.04))
        beam("pale",shoulder+o,elbow+o,.21,.28)
    beam("gun",shoulder,elbow,.22,.22)
    ram((.01,-.20,.57),(1.02,.65,1.48),.106)
    b.begin("Cutting jib")
    v=wrist-elbow
    beam("orange",elbow,elbow+v*.69,.43,.31)
    beam("rust",elbow+v*.52,elbow+v*.65,.46,.34)
    beam("pale",elbow+v*.61,wrist,.27,.22)
    beam("verd",elbow+v*.19+Vector((0,0,.16)),elbow+v*.46+Vector((0,0,.16)),.18,.077)
    for p,r in [(shoulder,.25),(elbow,.27),(wrist,.19)]:
        off=Vector((0,r*1.26,0))
        cylinder("rustdk",p-off,p+off,r,12)
        cylinder("steel",p-.98*off,p-1.13*off,r*.56,8)
        cylinder("rust",p+.98*off,p+1.12*off,r*.71,10)
    b.begin("Cutting shoe")
    direction=(tip-wrist).normalized()
    lathe("gun",wrist,tip,[(.23,0),(.24,.24),(.19,.33),(.19,.64),(.22,.67),(.21,.83),(.13,1.04),(.12,1.21)])
    lathe("steel",wrist+direction*.96,tip,[(.14,0),(.14,.12),(.095,.27),(.052,.49),(.05,.57)])
    cylinder("ember",tip-direction*.104,tip,.045,8)
    with b.push(T(3.17,.10,1.03) @ R("X",14)):
        box("orange",(.16,.05,.04),(.37,.34,.29),.075)
        box("steeldk",(.21,-.12,-.07),(.31,.17,.17),.055)
        box("win",(.22,-.20,-.1),(.16,.035,.055),.009)
    b.begin("Air and power")
    box("gun",(-.39,-.05,.66),(.49,.48,.42),.09)
    hose("slate",[(-.43,-.12,.72),(-.37,-.52,.46),(.21,-.73,.32),(.61,-.36,.56),
         (1.0,.41,1.15),(1.43,.93,1.68),(1.99,.44,1.30),(2.49,.08,1.12),(2.91,-.08,1.10),(3.26,-.13,.62)],.097)
    hose("rust",[(1.24,1.20,1.79),(1.40,1.45,1.68),(1.84,1.21,1.31),(2.42,.65,1.18),(2.68,.54,1.32)],.053)

def save(tag, name, build, ink_width):
    global b
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit["INK"] = ink_width
    b=kit["Builder"]()
    build()
    materials=kit["materials"]()
    materials["ember"] = kit["glow"]("ember",kit["GLOW"]["ember"])
    root,tris=b.finish(name,materials,bpy.context.scene)
    collection=bpy.data.collections[name]
    shell=bpy.data.collections["Ink preview (render only)"]
    for obj in list(shell.objects):
        collection.objects.link(obj)
        shell.objects.unlink(obj)
        if any(s in obj.name.lower() for s in ("wear","cab","cable drum","cargo hold")):
            obj.modifiers["ink"].strength*=.43
    bpy.data.collections.remove(shell)
    bpy.context.preferences.filepaths.save_version=0
    destination=HERE.parents[1]/"blend"/f"{tag}.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(destination),compress=True)
    print(name,"bounds",tuple(round(v,2) for v in b.low),tuple(round(v,2) for v in b.high),"tris",tris)


save("breaker-rig","Breaker rig",cutter,.042)
save("plate-sled","Plate sled",sled,.025)
save("tow-winch","Tow winch",winch,.020)
save("cutting-cradle","Cutting cradle",cradle,.021)
