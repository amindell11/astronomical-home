"""Rebuild the snapped bridge with blender -b -P bridge.py."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


here = Path(__file__).resolve()
previous = here.parents[2] / "shoal-fable-r1/scripts/shoal_fable_r1.py"
kit = {"__file__": str(previous)}
argv = sys.argv
sys.argv = [*sys.argv[:1], "--", ".", "."]
try:
    exec(compile(previous.read_text().rsplit("\nmain()", 1)[0], str(previous), "exec"), kit)
finally:
    sys.argv = argv

bpy.ops.wm.read_factory_settings(use_empty=True)
kit["INK"] = .049
b = kit["Builder"]()
R, T = kit["R"], kit["T"]


def level(z, width, depth, chamfer, offset=0):
    return [Vector((x, y + offset, z)) for x, y in kit["chamfered"](width, depth, chamfer)]


def beam(mat, p, q, width, height=None):
    b.prism(mat, p, q, width, height or width, min(.035, width * .2), taper=1)


def layer(mat, *rings):
    b.emit(mat, *kit["loft"](rings))


def surface(mat, pts, thick, normal):
    pts = [Vector(p) for p in pts]
    d = Vector(normal).normalized() * thick
    kit["thicken"](b, mat, pts, [p - d for p in pts], [tuple(range(len(pts)))])


def body():
    b.begin("Torn pedestal")
    # Separate shell plates expose the internal deck and snapped stringers at the fracture.
    rim = level(-.3, 2.64, 2.35, .30)
    torn = [(-2.74, -3.30, -2.81), (-2.62, -3.01, -2.73), (-2.16, -2.73, -2.19),
            (-1.78, -2.30, -1.90), (-1.66, -2.07, -1.80), (-1.90, -2.22, -1.75),
            (-2.96, -3.35, -2.80), (-2.88, -3.37, -3.07)]
    colors = ["verd", "rust", "verd", "rustdk", "pale", "gun", "verd", "pale"]
    for k, (p, q) in enumerate(zip(rim, rim[1:] + rim[:1])):
        a, c = p.lerp(q, .025), p.lerp(q, .975)
        normal = Vector(((q-p).y, -(q-p).x, 0)).normalized()
        def skin(t, z):
            v = a.lerp(c, t)
            return Vector((v.x + .28*(z+.3), v.y + .09*(z+.3), z))
        z1, z2, z3 = torn[k]
        if k==7:
            front=[("pale",[(.012,-.30),(.50,-.30),(.50,-.68),(.39,-.71),(.40,-.88),
                            (.25,-.91),(.26,-1.04),(.13,-1.12),(.17,-1.58),(.12,-2.02),
                            (.18,-1.88),(.11,-2.18),(.11,-2.47),(.012,-2.71)]),
                   ("pale",[(.53,-.30),(.99,-.30),(.99,-2.94),(.91,-2.81),(.91,-2.52),
                            (.84,-2.55),(.83,-2.27),(.88,-2.15),(.86,-1.98),(.92,-1.87),
                            (.88,-1.80),(.90,-1.20),(.76,-1.16),(.78,-.94),(.53,-.80)]),
                   ("orange",[(.014,-1.67),(.23,-1.67),(.20,-1.80),(.15,-1.79),(.13,-2.08),
                              (.07,-2.18),(.07,-2.31),(.014,-2.36)]),
                   ("orange",[(.906,-1.64),(.986,-1.64),(.986,-2.23),(.90,-2.17),
                              (.87,-2.19),(.90,-2.11),(.88,-2.00),(.94,-1.87),(.90,-1.80)])]
            for color,poly in front:
                off=.034 if color=="orange" else 0
                surface(color,[skin(t,z)+normal*off for t,z in poly],.13 if not off else .029,normal)
            for color,poly in [("rust",[(.015,-.32),(.21,-.32),(.18,-.42),(.13,-.40),(.12,-.53),(.05,-.49),(.015,-.62)]),
                               ("verd",[(.90,-.32),(.99,-.32),(.99,-.95),(.95,-1.08),(.88,-.99),(.89,-.79),(.82,-.81),(.86,-.64),(.82,-.57)]),
                               ("rustdk",[(.36,-.72),(.37,-.75),(.35,-.86),(.31,-.88),(.32,-.79)]),
                               ("rust",[(.90,-2.12),(.96,-2.16),(.94,-2.30),(.88,-2.34)])]:
                surface(color,[skin(t,z)+normal*.046 for t,z in poly],.025,normal)
            b.begin("Fracture | panel fasteners")
            for t,z in ((.06,-.68),(.42,-.44),(.60,-.47),(.95,-1.41),(.08,-1.25)):
                v=skin(t,z)+normal*.041
                kit["can"](b,"rustdk",v,v+normal*.022,[(.028,0),(.025,.022)],6)
            b.begin("Torn pedestal")
            continue
        outline = [skin(0, -.28), skin(1, -.28), skin(1,z1), skin(.69,z1+.12),
                   skin(.59,z2), skin(.38,z2+.14), skin(.44,z3+.17), skin(.10,z3), skin(0,z3-.22)]
        surface(colors[k], outline, .12, normal)
        if k in (0,1,7):
            surface("orange", [skin(t,z)+normal*.025 for t,z in
                               [(0,-1.68),(1,-1.68),(1,-2.2),(.86,-2.23),(.79,-2.12),
                                (.53,-2.17),(.47,-2.28),(.17,-2.19),(0,-2.22)]], .029, normal)
    layer("steeldk", level(-.9,2.25,2,.19),level(-.75,2.25,2,.19))
    for x,y,z in [(-.95,-.80,-3.58),(.91,-.75,-2.86),(-.91,.86,-2.68),(.92,.74,-2.29)]:
        beam("girder",(x,y,-.58),(x+(z+.3)*.28,y+(z+.3)*.09,z),.16,.23)
    beam("girder",(-.04,-.66,-2.26),(-.63,-.87,-3.37),.115,.17)
    beam("rustdk",(-1.00,-.53,-2.80),(.94,-.53,-1.02),.13,.18)
    beam("steel",(-1.24,.76,-1.90),(.83,.76,-1.90),.14)


def exposed_decks():
    for number,floor in enumerate((-1.57,-2.17),1):
        b.begin("Deck %d | severed floor and passage" % number)
        with b.push(T(.28*(floor+.3),.09*(floor+.3),floor)):
            outline=[(-.93,-1.04),(-.62,-1.04),(-.60,-.97),(-.35,-1.03),
                     (-.04,-1.03),(.02,-.92),(.16,-.97),(.19,-.92),(.69,-1.03),(.98,-.94),
                     (.98,.67),(-.93,.67)]
            kit["flat"](b,"gun",outline,.069)
            kit["box"](b,"steeldk",(0,-.66,.258),(1.88,.045,.45),.012)
            beam("tan",(-.91,-.92,.49),(.85,-.92,.49),.061,.048)
            lamp_x=.25 if number==1 else -.19
            kit["box"](b,"win",(lamp_x,-.955,.484),(.090,.013,.017),.003)
            for j in range(6):
                x=-.84+j*.336
                beam("girder",(x,-.91,.02),(x,-.91,.49),.046,.080)
                if j<5:
                    kit["box"](b,"steel",(x+.14,-.696,.27),(.20,.016,.22),.014)
                    kit["box"](b,"gun",(x+.14,-.712,.29),(.174,.016,.145),.009)
                    if (number+j)%3==0:
                        kit["box"](b,"win",(x+.14,-.727,.35),(.10,.008,.024),.004)
            for x in (-.5,.25):
                beam("steel",(x,-.90,-.052),(x+.19,-.93,-.09),.055,.035)


def cabin():
    b.begin("Bridge fascia")
    sill = level(.31,3.45,2.53,.45,-.10)
    brow = level(1.23,4.18,2.99,.54,-.12)
    layer("verd",level(-.32,2.63,2.35,.30),level(.05,3.44,2.53,.45,-.1),sill)
    layer("gun",sill,brow)
    for i, (p,q) in enumerate(zip(sill,sill[1:]+sill[:1])):
        d = Vector(((q-p).y,-(q-p).x,0)).normalized()
        p1, q1 = brow[i], brow[(i+1)%8]
        def pane(t,h,offset=.024):
            return p.lerp(q,t).lerp(p1.lerp(q1,t),h) + offset*d
        def panel(material,left,right,low,high,offset):
            surface(material,[pane(left,low,offset),pane(right,low,offset),pane(right,high,offset),pane(left,high,offset)],.020,d)
        count=max(2,round((p-q).length/.31))
        b.begin("Bridge fascia")
        panel("verd" if i%3 else "rust",.014,.986,.035,.29,.024)
        panel("pale",.01,.99,.65,.98,.025)
        b.begin("Bridge | watch windows")
        panel("steeldk",.015,.985,.30,.645,.040)
        for j in range(count):
            lit=i in (0,6,7) and (j+2*i)%7!=3
            panel("win" if lit else "steel",(j+.18)/count,(j+.86)/count,.372,.573,.064)
        b.begin("Bridge fascia")
    layer("rustdk",level(1.23,4.53,3.4,.52,-.12),level(1.37,4.51,3.37,.52,-.12))
    low = level(1.36,4.52,3.38,.52,-.12)
    high = level(1.75,3.79,2.68,.42,-.06)
    layer("pale",low,high)
    def roof_patch(mat,outline,z=1.80):
        kit["flat"](b,mat,outline,.032,T(0,0,z))
    roof_patch("tan",[(-1.79,-.84),(-1.49,-1.24),(-.28,-1.24),(-.41,-.57),(-1.77,-.56)])
    roof_patch("pale",[(-.19,-1.26),(.82,-1.26),(.77,-.53),(-.32,-.53)])
    roof_patch("verd",[(.92,-1.26),(1.45,-1.26),(1.80,-.87),(1.8,-.33),(1.58,-.44),
                       (1.47,-.39),(1.48,-.58),(1.32,-.54),(1.08,-.72),(.84,-.71)])
    roof_patch("rust",[(-1.73,-.83),(-1.50,-1.21),(-1.17,-1.21),(-1.23,-1.11),
                       (-1.39,-1.08),(-1.47,-.90),(-1.61,-.94)],1.831)
    roof_patch("rustdk",[(-.35,-1.21),(-.44,-.88),(-.54,-.79),(-.48,-.99),(-.56,-1.02)],1.831)
    roof_patch("rust",[(1.75,-.84),(1.76,-.47),(1.61,-.53),(1.58,-.71),(1.49,-.69),(1.51,-.86)],1.831)
    for i, material in [(0,"verd"),(2,"rust"),(4,"gun")]:
        j=(i+1)%8
        n=Vector(((low[j]-low[i]).y,-(low[j]-low[i]).x,.7)).normalized()
        surface(material,[p+n*.024 for p in (low[i],low[j],high[j],high[i])],.022,n)
    for i,t in [(7,.20),(7,.72),(5,.76)]:
        j=(i+1)%8
        n=Vector(((low[j]-low[i]).y,-(low[j]-low[i]).x,.7)).normalized()
        surface("rust",[low[i].lerp(low[j],t+u).lerp(high[i].lerp(high[j],t+u),v)+n*.032
                        for u,v in [(0,.15),(.09,.15),(.10,.42),(.072,.38),(.08,.84),(.040,.79),(.036,.52)]],.024,n)
    kit["flat"](b,"gun",[(-1.22,-.47),(-.42,-.47),(-.31,-.32),(-.31,.35),(-1.22,.35)],.09,T(0,0,1.79))
    for x in (-1.04,-.79,-.54):
        beam("steel",(x,-.36,1.85),(x,.24,1.85),.065,.075)


def balcony(side,z):
    label="Port" if side<0 else "Starboard"
    width=3.66 if side < 0 else 3.94
    entry=1.63 if side<0 else 1.77
    b.begin(label+" | open gallery")
    outer=[(entry,-.87),(width-.22,-.87),(width,-.65),(width,.52),(width-.22,.74),(entry,.74)]
    inner=[(entry+.42,-.45),(width-.57,-.45),(width-.42,-.30),(width-.42,.17),
           (width-.57,.32),(entry+.42,.32)]
    for i in range(6):
        j=(i+1)%6
        shape=(outer[i],outer[j],inner[j],inner[i])
        kit["flat"](b,"pale" if i!=2 else "verd",[(side*x,y) for x,y in shape],.07,T(0,0,z))
    for y in (-.71,.57):
        beam("girder",(side*1.32,y,z-1.06),(side*(width-.40),y,z-.060),.08,.105)
        beam("steel",(side*1.27,y,z-.068),(side*(width-.18),y,z-.068),.07,.068)
    b.begin(label+" | deck joints")
    for y in (-.66,.53):
        x=entry+.13
        while x<width-.30:
            beam("tan",(side*x,y-.175,z+.040),(side*x,y+.175,z+.040),.013,.009)
            x+=.26
    deck=z+.035
    rail_height=.21
    def railing(vertices,closed=False):
        points=[Vector((side*x,y,deck)) for x,y in vertices]
        if closed:
            points.append(points[0])
        for a,c in zip(points,points[1:]):
            distance=(c-a).length
            divisions=max(1,round(distance/.43))
            for k in range(divisions):
                foot=a.lerp(c,k/divisions)
                beam("gun",foot,foot+Vector((0,0,.032)),.043,.04)
                beam("steel",foot,foot+Vector((0,0,rail_height)),.017,.019)
            for h,mat,w in [(.106,"steel",.011),(.21,"orange",.022)]:
                lift=Vector((0,0,h))
                beam(mat,a+lift,c+lift,w,w)
        if not closed:
            beam("steel",points[-1],points[-1]+Vector((0,0,rail_height)),.017,.019)
    b.begin(label+" | gallery handrails")
    outside=[(entry,-.17),(entry,-.84),(width-.22,-.84),(width-.03,-.65),
             (width-.03,.52),(width-.22,.71),(entry,.71),(entry,.17)]
    railing(outside)
    railing(inner,True)
    b.begin(label+" | crew access")
    # The airlock throat extends back through the sheathing of the tilted pedestal.
    back=entry-(.77 if side<0 else .62)
    kit["box"](b,"verd",(side*(back+entry)/2,0,deck+.247),(entry-back,.39,.494),.034)
    kit["box"](b,"rust",(side*(entry+.010),0,deck+.216),(.029,.243,.434),.008)
    kit["box"](b,"steeldk",(side*(entry+.028),0,deck+.205),(.022,.196,.410),.007)
    kit["box"](b,"steel",(side*(entry+.044),0,deck+.205),(.016,.171,.378),.006)
    kit["box"](b,"win",(side*(entry+.057),0,deck+.294),(.010,.079,.051),.006)
    kit["box"](b,"orange",(side*(entry+.057),-.068,deck+.186),(.01,.024,.047),.002)
    b.begin(label+" | fractured conduits")
    deep=z-(1.25 if side<0 else 1.80)
    kit["tube"](b,"rust",[(side*1.71,-.61,z-.1),(side*2.08,-.63,deep+.27),
                          (side*2.45,-.63,deep),(side*(width-.65),-.57,deep+.45),
                          (side*(width-.44),-.50,z-.10)],.067,smooth=4)


def dish_and_masts():
    b.begin("Aerial array")
    for x,y,height in [(-.8,.67,4.05),(-1.48,.26,3.09)]:
        kit["can"](b,"girder",(x,y,1.74),(x,y,height),[(.12,0),(.10,.19),(.060,height-1.74)],8)
        kit["can"](b,"pale",(x,y,height-.66),(x,y,height),[(.046,0),(.033,.66)],8)
        kit["can"](b,"orange",(x,y,2.0),(x,y,2.10),[(.15,0),(.15,.10)],8)
    beam("orange",(-1.49,.25,2.05),(.02,.63,2.05),.10)
    b.begin("Dish and yoke")
    kit["can"](b,"gun",(.81,.20,1.74),(.81,.20,2.78),[(.34,0),(.33,.22),(.16,.31),(.13,1.04)],8)
    beam("rust",(.80,.18,2.33),(1.09,.29,2.68),.17)
    with b.push(T(.86,.20,3.12) @ R("Y",-30) @ R("X",-12)):
        n=20
        def ring(r,z):
            return [Vector((r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),z)) for i in range(n)]
        outer,mid,inner=ring(1.00,.19),ring(.56,-.06),ring(.11,-.18)
        for i in range(n):
            j=(i+1)%n
            mat="orange" if i in (2,3,4,5) else "pale"
            surface(mat,[outer[i],outer[j],mid[j],mid[i]],.055,(0,0,1))
            surface(mat,[mid[i],mid[j],inner[j],inner[i]],.055,(0,0,1))
        kit["tube"](b,"rustdk",outer,.045,smooth=0,closed=True)
        for i in (1,8,15):
            beam("steel",mid[i],(0,0,.30),.042)
        kit["can"](b,"gun",(0,0,.24),(0,0,.41),[(.10,0),(.067,.17)],8)


with b.push(R("Z",-9) @ R("X",-64) @ R("Z",28)):
    body()
    exposed_decks()
    cabin()
    balcony(-1,-1.01)
    balcony(1,.03)
    dish_and_masts()

scene=bpy.context.scene
root,tris=b.finish("Snapped bridge tower",kit["materials"](),scene)
collection=bpy.data.collections["Snapped bridge tower"]
ink=bpy.data.collections["Ink preview (render only)"]
for ob in list(ink.objects):
    if "gallery handrails" in ob.name or "deck joints" in ob.name:
        ob.modifiers["ink"].strength=.003
    elif "crew access" in ob.name or "watch windows" in ob.name or "panel fasteners" in ob.name or ob.name.startswith("Deck "):
        ob.modifiers["ink"].strength=.009
    collection.objects.link(ob)
    ink.objects.unlink(ob)
    ob.hide_set(True)
bpy.data.collections.remove(ink)
for ob in scene.objects:
    if ob.type == "EMPTY":
        ob.empty_display_size=.05
root.location=-(b.high+b.low)/2
bpy.context.view_layer.update()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(here.parents[1]/"blend/snapped-bridge.blend"), compress=True)
print("BRIDGE", tuple(round(v,2) for v in b.high-b.low), "triangles",tris)
