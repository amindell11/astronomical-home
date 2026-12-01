"""Rebuild the stripped warship with blender -b -P hulk.py."""
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector


folder=Path(__file__).resolve().parents[1]
source=folder.parent/"shoal-fable-r1/scripts/shoal_fable_r1.py"
kit={"__file__":str(source)}
args=sys.argv
try:
    sys.argv=[args[0],"--",".","."]
    exec(compile(source.read_text().rsplit("\nmain()",1)[0],str(source),"exec"),kit)
finally:
    sys.argv=args
bpy.ops.wm.read_factory_settings(use_empty=True)
b=kit["Builder"]()
T,R=kit["T"],kit["R"]
kit["INK"]=.069
kit["PALETTE"].update(chalk="#B7AE92",faded="#9A917B",oxide="#865B45")
profile=[(-17.8,.30,.35,-.36),(-16.2,1.36,.86,-.22),(-13.1,3.02,1.67,-.12),
         (-9.0,4.95,2.45,-.03),(-5.1,6.35,2.88,.0),(-.8,7.07,3.07,.0),
         (4.2,7.52,3.03,.0),(8.3,7.40,2.88,.0),(12.3,6.86,2.72,-.10),
         (15.57,6.04,2.38,-.16)]


def dimensions(x):
    for a,c in zip(profile,profile[1:]):
        if x<=c[0]:
            t=max(0,(x-a[0])/(c[0]-a[0]))
            return tuple(a[k]+t*(c[k]-a[k]) for k in (1,2,3))
    return profile[-1][1:]


def hull_point(x,phi,offset=0):
    width,height,z=dimensions(x)
    rad=math.radians(phi)
    s,c=math.sin(rad),math.cos(rad)
    cross=math.copysign(abs(s)**.81,s)
    up=math.copysign(abs(c)**.76,c)
    sweep=.78*max(0,min(1,(x+17.8)/5))*(1-up)*(.62+.38*cross)
    return Vector((x+sweep,-(width+offset)*cross,z+(height+offset)*up))


def band(mat,xa,xb,pa,pb,*,lift=0,thick=.15,rag=0,seed=0,open_edge=False):
    nx=max(3,math.ceil((xb-xa)/1.0))
    if open_edge:
        nx=max(nx,12)
    na=max(3,math.ceil((pb-pa)/9.0))
    rng=random.Random(seed)
    teeth=[rng.uniform(-.40,1.0)*rag for j in range(na+1)]
    upper,under,faces=[],[],[]
    for j in range(na+1):
        for i in range(nx+1):
            t=i/nx
            cut=(0,0,2,1,8,7,10,9,16,17,8,10,3)[round(t*12)] if open_edge else 0
            phi=pa+(pb-cut-pa)*j/na
            x=xa+(xb-teeth[j]-xa)*t
            if -16.4<x<14.6:
                x+=.29*math.sin(math.radians(phi*1.88))+(.17+.02*math.sin(x))*math.sin(math.radians(phi*3.1))
            upper.append(hull_point(x,phi,lift))
            under.append(hull_point(x,phi,lift-thick))
    for j in range(na):
        for i in range(nx):
            n=j*(nx+1)+i
            faces.append((n,n+1,n+nx+2,n+nx+1))
    kit["thicken"](b,mat,upper,under,faces)


def deck_plate(mat,outline,z,thickness):
    kit["flat"](b,mat,outline,thickness,T(0,0,z))


def beam(mat,first,last,w,h):
    b.prism(mat,first,last,w,h,min(w,h)*.12,taper=1.0)


def skin_patch(mat,coordinates):
    top=[hull_point(x,p,.081) for x,p in coordinates]
    lower=[hull_point(x,p,.045) for x,p in coordinates]
    kit["thicken"](b,mat,top,lower,[tuple(range(len(top)))])


def remaining_skin():
    b.begin("Armor | intact port skin")
    # Each belt follows the original hull and ends at a different shear on the cut side.
    belts=[
        (-188,-147, [(-17.61,-12.0,"gun"),(-11.92,-5,"steeldk"),(-4.91,1.8,"rustdk"),(1.9,7.2,"gun"),(7.3,13.1,"rustdk")]),
        (-146,-107, [(-17.6,-11.2,"rust"),(-11.10,-6.3,"verd"),(-6.20,-1.8,"rust"),(-1.71,4.6,"gun"),(4.70,9.75,"verd"),(9.84,14.7,"rust")]),
        (-106,-68, [(-17.61,-13.1,"verd"),(-12.99,-7.5,"oxide"),(-7.40,-3.6,"rust"),(-3.5,1.55,"verd"),(1.65,6.8,"gun"),(6.90,10.5,"verd"),(10.6,15.10,"rust")]),
        (-67,-38, [(-17.72,-12.7,"verd"),(-12.60,-8.6,"verd"),(-8.5,-4.5,"rust"),(-4.41,1.65,"verd"),(1.75,7.0,"verd"),(7.10,11.6,"rust"),(11.70,15.15,"verd")]),
        (-37,-13, [(-17.72,-13.1,"oxide"),(-13.01,-8.15,"faded"),(-8.06,-4.4,"verd"),(-4.3,1.0,"gun"),(1.1,5.54,"verd"),(7.24,11.95,"oxide"),(12.05,15.45,"faded")]),
        (-12,10, [(-17.71,-12.95,"verd"),(-12.85,-8.8,"verd"),(-8.71,-5.2,"rust"),(-5.1,-.5,"verd"),(-.4,3.65,"rust"),(3.75,7.0,"verd"),(10.12,13.75,"rust")]),
        (11,36, [(-17.70,-14.0,"rust"),(-13.89,-9.65,"verd"),(-9.54,-5.8,"faded"),(-5.7,-2.8,"oxide")]),
        (37,66, [(-17.65,-13.35,"verd"),(-13.26,-9.65,"verd"),(-9.56,-6.95,"faded")]),
        (67,100,[(-17.55,-13.0,"rust"),(-12.9,-9.0,"rust"),(-8.90,-6.60,"verd")]),
        (101,132,[(-17.55,-12.50,"rustdk"),(-12.42,-8.1,"verd"),(-8.0,-3.7,"rust")]),
        (133,171,[(-17.6,-11.35,"gun"),(-11.25,-7.15,"rust"),(-7.05,-.15,"rustdk"),(-.05,3.20,"gun")])]
    for row,(pa,pb,plates) in enumerate(belts):
        for i,(xa,xb,mat) in enumerate(plates):
            cut_on_side=pa==-12 and i in (3,4,5,6) or pa==11 and i==3
            band(mat,xa,xb,pa,pb,rag=.79 if i==len(plates)-1 else .07,seed=77*row+i,open_edge=cut_on_side)
    for xa,xb,pa,pb,mat,seed in [(6.6,8.6,29,51,"rust",22),(6.96,8.15,51,66,"verd",39),
                    (11.8,14.5,87,109,"rust",9),(12.04,13.55,110,135,"verd",14),
                    (.8,2.14,113,132,"rust",31),(-4.14,-2.47,145,170,"rust",12)]:
        band(mat,xa,xb,pa,pb,rag=.58,seed=seed)
    b.begin("Paint | old rescue stripe and oxide")
    patches=[
        ("orange",[(-17.72,-10),(-16.25,-15),(-13.65,-23),(-9.91,-42),(-9.76,-35),(-13.3,-14),(-16.31,-6),(-17.67,3)]),
        ("orange",[(-17.73,6),(-16.25,8),(-12.95,19),(-9.92,34),(-9.76,41),(-13.01,28),(-16.19,16),(-17.73,15)]),
        ("pale",[(-13.34,-48),(-12.89,-50),(-12.14,-47),(-11.88,-49),(-11.60,-45),(-12.35,-42),(-12.84,-45)]),
        ("rust",[(-15.40,-4),(-14.61,-8),(-14.03,-5),(-14.30,-.8),(-13.82,1),(-14.43,4),(-15.18,.2)]),
        ("rust",[(-7.99,-26),(-6.48,-31),(-6.32,-25),(-6.69,-24),(-6.33,-19),(-7.34,-20),(-7.48,-23)]),
        ("rustdk",[(-11.93,14),(-10.69,19),(-10.54,23),(-10.97,21),(-11.25,22),(-11.59,18)]),
        ("pale",[(3.64,-44),(5.40,-50),(5.36,-46),(4.89,-42),(4.95,-37),(4.29,-39),(4.13,-36)]),
        ("rust",[(9.06,-30),(10.22,-33),(10.63,-27),(10.23,-25),(10.35,-22),(9.64,-18),(9.68,-24)]),
        ("rustdk",[(11.48,-62),(13.39,-54),(13.56,-48),(12.63,-50),(12.53,-46),(11.85,-54)]),
        ("verd",[(-11.47,70),(-10.43,71),(-10.25,77),(-10.86,82),(-11.13,79),(-11.41,81)]),
        ("orange",[(13.31,-96),(14.04,-98),(14.11,-83),(13.37,-81)]),
        ("chalk",[(-11.45,32),(-10.55,28),(-10.68,32),(-10.33,31),(-10.38,34),(-9.90,34),
                  (-10.04,39),(-10.41,40),(-10.32,43),(-11.11,47),(-11.03,43),(-11.25,44),(-11.22,38)]),
        ("chalk",[(4.07,-62),(4.74,-65),(5.29,-62),(6.12,-65),(6.36,-63),(7.26,-67),
                  (7.18,-62),(6.36,-58),(6.45,-54),(5.74,-57),(5.52,-52),(5.06,-55),(4.50,-52)]),
        ("rust",[(-11.75,-35),(-10.95,-30),(-10.36,-30),(-10.31,-28),(-9.70,-30),(-9.62,-32),
                 (-10.05,-33),(-10.36,-32),(-10.64,-35),(-11.02,-33)]),
    ]
    for mat,coords in patches:
        skin_patch(mat,coords)


def frame_run(x,start,end,width=.43):
    count=max(2,round((end-start)/8))
    for mat,outer,inner,flange in (("rust",-.21,-.32,width),("girder",-.31,-.62,width*.50),
                                   ("gun",-.60,-.70,width*.88)):
        rings=[]
        for k in range(count+1):
            p=start+(end-start)*k/count
            ox=hull_point(x,p,outer)
            ix=hull_point(x,p,inner)
            lean=.39*math.sin(x*1.42)*max(0,math.sin(math.radians(p)))+.16*math.sin(math.radians(p*2))
            ox.x+=lean
            ix.x+=lean
            axis=Vector((flange/2,0,0))
            rings.append([ox-axis,ox+axis,ix+axis,ix-axis])
        b.emit(mat,*kit["loft"](rings))


def skeleton():
    b.begin("Frames | transverse flanged ribs")
    for x,start,end in [(-13.0,-179,179),(-9.1,-179,179),(-6.0,-179,150),(-2.8,-151,102),
                        (.65,-154,159),(4.2,-160,88),(7.8,-144,134),(11.15,-133,92),(14.42,-138,119)]:
        frame_run(x,start,end,.47 if x>0 else .41)
        if 0<x<12:
            frame_run(x,145 if x>6 else 163,206,.39)
    b.begin("Keel | deep girder and port stringers")
    rules=[(172,-17.45,15.50,.49,.55,"steel"),(-24,-16.6,15.56,.27,.40,"girder"),
           (-65,-15.9,14.44,.24,.35,"rustdk"),(52,-10.6,-4.49,.32,.30,"girder"),
           (76,5.5,8.56,.25,.29,"rust"),(101,10.45,14.95,.29,.33,"gun")]
    for phi,xa,xb,w,h,m in rules:
        points=[hull_point(x,phi,-.46) for x in [xa,*[p[0] for p in profile if xa<p[0]<xb],xb]]
        for a,c in zip(points,points[1:]):
            beam(m,a,c,w,h)
    for x,phi,reach in [(-2.8,89,1.06),(.65,121,.69),(4.2,76,.72),(11.15,74,1.07)]:
        p=hull_point(x,phi,-.42)
        beam("rust",p,p+Vector((reach,-.15,-.09)),.18,.20)
    for x in (-2.8,.65,4.2,7.8):
        p=hull_point(x,9,-.39)
        beam("gun",p,hull_point(x+2.5,-24,-.55),.15,.19)
    b.begin("Decks | severed accommodations")
    for z,outline in [(-.60,[(-8.42,-3.16),(-6.6,-4.42),(-5.75,-3.48),(-4.8,-3.7),(-4.6,-2.3),
                   (-2.00,-2.3),(-1.55,-1.1),(.1,-1.3),(.14,-.44),(2.3,-.41),(2.64,.38),
                   (4.9,.50),(5.15,1.12),(8.5,1.11),(8.82,1.58),(12.5,1.64),(12.5,3.80),(-8.42,3.70)]),
                (-1.74,[(-8.01,-3.67),(-4.2,-3.93),(-4.01,-4.4),(-3.31,-4.19),(-3.2,-3.24),
                    (.01,-3.26),(.4,-2.55),(3.0,-2.42),(3.4,-1.25),(5.3,-1.32),
                    (5.33,-.50),(7.21,-.25),(8.10,.63),(10.0,.61),(10.0,3.52),(-8.01,3.50)])]:
        deck_plate("steel" if z> -1 else "rustdk",outline,z,.14)
    for i in range(11):
        x=-5.75+i*1.57
        y=1.02 if i<5 else 2.18
        kit["box"](b,"steeldk",(x,y,.10),(1.51,.28,1.23),.045)
        kit["box"](b,"rust" if i%4==0 else "gun",(x,y-.18,.11),(1.25,.14,.98),.05)
        kit["box"](b,"slate",(x+.19,y-.275,.16),(.45,.09,.64),.03)
        beam("tan",(x-.60,y-.28,-.48),(x-.60,y-.28,.59),.084,.10)
        if i in (1,2,7):
            kit["box"](b,"win",(x+.19,y-.334,.37),(.18,.026,.065),.01)


def engine():
    b.begin("Engineering | surviving thrust bell")
    y,z=2.91,-.44
    def can_x(mat,start,profile):
        kit["can"](b,mat,(start,y,z),(start+1,y,z),profile,12,.5)
    can_x("gun",12.63,[(1.22,0),(1.63,1.22),(1.54,2.10)])
    can_x("rust",14.46,[(1.62,0),(1.69,.27),(1.63,.50)])
    can_x("steeldk",14.9,[(1.17,0),(1.30,.88),(1.81,2.53),(1.80,2.74),(1.60,2.74),
                         (1.16,1.75),(.68,.86)])
    can_x("gun",17.19,[(1.74,0),(1.84,.24),(1.83,.48),(1.61,.48),(1.59,.18)])
    for k in range(8):
        a=k*math.tau/8
        sy,cz=math.sin(a),math.cos(a)
        beam("steel",(15.10,y+sy*1.19,z+cz*1.19),(16.97,y+sy*1.62,z+cz*1.62),.125,.11)
    b.begin("Engineering | empty drive cradle")
    y,z=-1.49,-.46
    can_x("girder",12.55,[(1.24,0),(1.46,.38),(1.40,.55),(1.06,.56),(.92,.43)])
    for k in range(4):
        a=math.pi*.25+k*math.pi/2
        p=Vector((13.03,y+math.sin(a)*1.12,z+math.cos(a)*1.12))
        beam("steel",p,p+Vector((1.8+.22*k,.16,-.11)),.22,.29)
    kit["pipe"](b,"rust",[(12.1,.55,.22),(12.70,.55,.4),(13.72,-.1,.57),(14.2,-.29,.1)],
                .14,bend=.11)


def old_armament():
    b.begin("Forecastle | armored battery")
    x,y,z=-9.90,.17,2.22
    def vert(mat,dz,profile):
        kit["can"](b,mat,(x,y,z+dz),(x,y,z+dz+1),profile,12,.5)
    vert("steeldk",-.18,[(1.60,0),(1.63,.28),(1.45,.48)])
    vert("rust",.10,[(1.48,0),(1.46,.32),(1.28,.42)])
    kit["shell"](b,"gun",[(x-1.47,1.99,.60,.22,z+.74),(x-.77,2.58,1.0,.30,z+.84),
                          (x+.98,2.51,1.1,.35,z+.84),(x+1.40,1.94,.73,.22,z+.73)])
    deck_plate("verd",[(x-1.1,y-.75),(x-.53,y-1.01),(x+.76,y-.91),(x+1.08,y-.63),
                       (x+.95,y+.78),(x-.52,y+.92),(x-1.1,y+.65)],z+1.399,.10)
    for side,length in [(-.49,2.66),(.49,3.36)]:
        yc=y+side
        kit["can"](b,"rustdk",(x-1.17,yc,z+.74),(x-2.0,yc,z+.74),[(.35,0),(.33,.65)],8)
        kit["can"](b,"gun",(x-1.64,yc,z+.74),(x-2.5,yc,z+.74),[(.22,0),(.19,length)],8)
        kit["can"](b,"steel",(x-1.64-length,yc,z+.74),(x-2.64-length,yc,z+.74),
                   [(.208,0),(.21,.18),(.12,.18)],8)
    b.begin("Aft conning stump")
    x,y,z=8.55,3.11,2.54
    kit["box"](b,"rustdk",(x,y,z+.35),(3.52,2.55,.8),.34)
    kit["box"](b,"gun",(x+.17,y,z+.87),(2.78,1.96,.57),.23)
    kit["box"](b,"verd",(x+.25,y,z+1.22),(2.95,2.05,.20),.25)
    for i in range(4):
        kit["box"](b,"steeldk",(x-.72+i*.47,y-.987,z+.91),(.35,.055,.21),.025)
    for yy in (y+.54,y-.12):
        beam("rust",(x+.82,yy,z+1.18),(x+1.08,yy,z+2.28),.135,.18)


def foundation():
    b.begin("Salvage | habitation foundation")
    for x,y,sx,sy in [(-2.8,1.85,5.6,3.5),(2.25,2.05,3.65,3.55)]:
        kit["box"](b,"rustdk",(x,y,2.90),(sx,sy,.52),.19)
        kit["box"](b,"gun",(x,y,3.15),(sx,sy,.10),.16)
    b.begin("Salvage | exposed deck hardpoint")
    kit["box"](b,"gun",(-1.50,-2.67,-1.60),(1.35,.82,.14),.08)
    b.begin("Salvage | cut witness marks")
    for x,phi in [(-2.8,100),(4.2,86),(11.15,91)]:
        p=hull_point(x,phi,-.30)
        beam("tan",p-Vector((.25,0,0)),p+Vector((.25,0,.05)),.14,.12)


def surviving_fittings():
    b.begin("Machinery | blister vents")
    for x,angle,xspan,pspan in [(-11.88,38,1.54,13),(5.2,-61,2.18,12),(-7.38,-44,1.56,10)]:
        band("rustdk",x,x+xspan,angle,angle+pspan,lift=.16,thick=.17)
        for i in range(4):
            start=x+.10+i*(xspan-.15)/4
            band("gun",start,start+(xspan-.34)/7,angle+1,angle+pspan-1,lift=.236,thick=.11)
    b.begin("Forecastle | hatch and recoil sleeves")
    kit["can"](b,"rustdk",(-9.23,.49,3.61),(-9.23,.49,3.9),[(.40,0),(.40,.095)],10)
    kit["can"](b,"tan",(-9.23,.49,3.71),(-9.23,.49,3.99),[(.32,0),(.30,.055)],10)
    for side in (-.49,.49):
        for dx in (0,.36):
            kit["can"](b,"steel",(-11.89-dx,.17+side,2.96),(-12.89-dx,.17+side,2.96),[(.255,0),(.25,.12)],8)
    b.begin("Engineering | aft access ladder")
    a,c=Vector((6.90,2.19,2.66)),Vector((7.05,2.19,3.82))
    for dy in (0,.33):
        off=Vector((0,dy,0))
        beam("girder",a+off,c+off,.054,.045)
    for i in range(6):
        p=a.lerp(c,(i+.3)/6)
        beam("tan",p,p+Vector((0,.33,0)),.03,.035)
    for x in (7.58,8.04,8.50):
        beam("steel",(x,3.26,3.885),(x,3.78,3.885),.10,.08)
    b.begin("Salvage | sawn longitudinal channel")
    for xa,xb in [(-3.42,1.29),(3.48,8.06)]:
        verts=[hull_point(x,103,-.54) for x in (xa,(xa+xb)*.5,xb)]
        for p,q in zip(verts,verts[1:]):
            beam("girder",p,q,.19,.23)
            v=Vector((0,0,.13))
            beam("rust",p+v,q+v,.30,.054)
    b.begin("Salvage | severed services")
    for x in (1.00,4.14):
        p=hull_point(x,-2,-.69)
        line=[p,p+Vector((.30,-.13,-.43)),p+Vector((.49,-.61,-1.06)),
              p+Vector((.63,-.69,-1.75)),p+Vector((.91,-.82,-2.26))]
        kit["tube"](b,"girder",line,.073,smooth=3)
    b.begin("Paint | scars at the cutter line")
    for x,angle in [(-5.42,14.2),(-5.18,17.3),(-4.95,20.0),(-2.3,-.5),(-2.13,1.2),
                    (6.91,-51.6),(7.19,-49.7),(11.02,-35.7)]:
        skin_patch("rustdk",[(x,angle),(x+.47,angle+.08),(x+.87,angle+1.0),
                             (x+.55,angle+1.32),(x+.24,angle+.65)])
    b.begin("Paint | weathered plate edges")
    for x,angle in [(-11.6,53),(-8.7,-61),(-3.3,-36),(4.1,-17),(6.69,-78),(12.32,-73)]:
        skin_patch("rust",[(x,angle),(x+.37,angle+.35),(x+.62,angle-2.1),
                           (x+.77,angle-1.73),(x+.88,angle-4.7),(x+.4,angle-3.8),
                           (x+.31,angle-4.88),(x+.15,angle-3.1)])


def peeled_armor():
    b.begin("Armor | lifted plating at the cut")
    for base,tip,angles,reach,rise,outer in [
        (-7.74,-4.59,[27,32,37,40,46,52],[.04,.29,-.19,.42,-.12,-.49],.91,"chalk"),
        (5.05,6.69,[-35,-32,-27,-21,-15],[.17,.0,.29,-.41,-.09],.64,"verd")]:
        rows,inner=[],[]
        for i,angle in enumerate(angles):
            row,back=[],[]
            for t in (0,.38,.67,.88,1):
                x=base+t*(tip+reach[i]-base)
                p=hull_point(x,angle,.045)
                curl=rise*t**2.1*(.61+.48*i/(len(angles)-1))
                p.z+=curl
                p.y-=curl*.31
                p.x-=curl*.20
                row.append(p)
                back.append(p+Vector((.026,.025,-.10)))
            rows.append(row)
            inner.append(back)
        for pts,mat in ((rows,outer),(inner,"rustdk")):
            v=[p for row in pts for p in row]
            faces=[(i*5+j,i*5+j+1,i*5+j+6,i*5+j+5) for i in range(len(angles)-1) for j in range(4)]
            b.emit(mat,v,faces)
        for i in range(len(angles)-1):
            b.emit("oxide",[rows[i][-1],rows[i+1][-1],inner[i+1][-1],inner[i][-1]],[(0,1,2,3)])
        for i in (0,-1):
            for j in range(4):
                b.emit("oxide",[rows[i][j],rows[i][j+1],inner[i][j+1],inner[i][j]],[(0,1,2,3)])
    b.begin("Armor | opened service channel")
    for phi in (-27,-20):
        p=hull_point(5.12,phi,-.35)
        q=hull_point(7.67,phi,-.35)
        beam("gun",p,q,.19,.32)
        beam("tan",p+Vector((0,0,.12)),q+Vector((0,0,.12)),.09,.18)


remaining_skin()
skeleton()
engine()
old_armament()
foundation()
surviving_fittings()
peeled_armor()
scene=bpy.context.scene
root,tris=b.finish("Scrap ship",kit["materials"](),scene)
col=bpy.data.collections["Scrap ship"]
ink=bpy.data.collections["Ink preview (render only)"]
for ob in list(ink.objects):
    if ob.name.startswith(("Paint |","Decks |","Salvage | cut")):
        ob.modifiers["ink"].strength=.026
    col.objects.link(ob)
    ink.objects.unlink(ob)
    ob.hide_set(True)
bpy.data.collections.remove(ink)
for ob in col.objects:
    if ob.type=="EMPTY":
        ob.empty_display_size=.1
bpy.context.view_layer.update()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/"blend/scrap-ship.blend"),compress=True)
print("HULK",tuple(round(v,3) for v in b.high-b.low),"solid triangles",tris)
