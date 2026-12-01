"""Rebuild the stripped warship with blender -b -P hulk.py."""
import math
import random
import runpy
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
profile=[(-7.9,1.82,1.52,-.10),(-6.0,3.86,2.48,-.04),(-4.4,4.98,3.03,0),
         (-1.2,5.61,3.09,0),(3.55,5.48,3.04,0),(6.2,4.88,2.75,-.04),
         (8.9,3.55,2.06,-.12)]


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


def armor(mat,points,thickness):
    points=list(map(Vector,points))
    kit["thicken"](b,mat,points,[p-Vector((0,0,thickness)) for p in points],[tuple(range(len(points)))])


def box(mat,center,size,chamfer=.10):
    kit["box"](b,mat,center,size,chamfer)


def tube_axis(mat,p,axis,profile,sides=12):
    kit["can"](b,mat,p,Vector(p)+Vector(axis),profile,sides,.5)


def spine_shell(mat,sections):
    kit["shell"](b,mat,sections)


jaw=[(-6.82,-15.61,-11.72,.94),(-6.30,-16.03,-11.75,1.19),
     (-5.83,-16.34,-12.22,1.26),(-3.38,-17.38,-12.48,1.47),(-1.16,-17.53,-11.19,1.66),
     (1.24,-17.49,-11.12,1.68),(4.38,-16.90,-12.54,1.45),(6.28,-16.07,-12.17,1.33),
     (8.38,-15.29,-10.86,1.10),(9.14,-14.85,-11.75,.70),(10.20,-14.05,-13.55,.16)]


def jaw_dims(y):
    for a,c in zip(jaw,jaw[1:]):
        if y<=c[0]:
            t=max(0,(y-a[0])/(c[0]-a[0]))
            return [a[k]+t*(c[k]-a[k]) for k in (1,2,3)]
    return jaw[-1][1:]


def brow_point(y,t,raise_by=0):
    f,a,h=jaw_dims(y)
    zshape=[(0,.08),(.11,.49),(.37,.97),(.64,1),(.84,.83),(1,.51)]
    for (t0,z0),(t1,z1) in zip(zshape,zshape[1:]):
        if t<=t1:
            z=(z0+(t-t0)/(t1-t0)*(z1-z0))*h
            return Vector((f+(a-f)*t,y,z+raise_by))


def brow_tile(mat,coords,z):
    armor(mat,[brow_point(y,t,z) for y,t in coords],.055)


def armored_prow():
    b.begin("Ram | transverse impact belt")
    rings=[]
    for y,f,a,h in jaw:
        top=[brow_point(y,t) for t in (0,.11,.37,.64,.84,1)]
        rings.append([*top,Vector((a-.10,y,-h*.60)),Vector((a-(a-f)*.36,y,-h*1.02)),
                      Vector((f+(a-f)*.12,y,-h*.69)),Vector((f-.09,y,-h*.24))])
    verts,faces=kit["loft"](rings)
    b.emit("gun",verts,faces[:-2]+[faces[-1]])
    b.begin("Ram | armored cheeks")
    for i,(a,c) in enumerate(zip(jaw,jaw[1:])):
        yl,yr=a[0]+.032,c[0]-.032
        for j,(left,right,colors) in enumerate([
            (.014,.108,("oxide","rust","tan")), (.122,.363,("faded","verd","verd","verd","faded","faded")),
            (.38,.632,("verd","rust","oxide","verd","verd")), (.646,.83,("gun","verd","gun","oxide")),
            (.849,.98,("oxide","gun","rust"))]):
            rows=[]
            for t in (left,right):
                rows.append([brow_point(y,t,.07) for y in (yl,yr)])
            armor(colors[i%len(colors)],rows[0]+rows[1][::-1],.09)
        f0,_,h0=jaw_dims(yl)
        f1,_,h1=jaw_dims(yr)
        armor("rustdk",[(f0-.11,yl,-.15*h0),(f1-.11,yr,-.15*h1),
                        (f1+.15,yr,-.40*h1),(f0+.15,yl,-.40*h0)],.06)
    # Two breaks in the old ochre stripe let the individual plates show through.
    b.begin("Ram | faded battlegroup markings")
    for lo,hi in [(-6.63,-5.91),(-5.76,-3.48),(-3.31,-1.36),(3.03,4.25),(4.48,6.12)]:
        brow_tile("orange",[(lo,.24),(hi,.24),(hi,.287),(lo,.287)],.135)
    for y,t,w in [(-5.0,.51,.78),(4.9,.67,.51),(1.42,.30,.49),(-6.6,.32,.47)]:
        brow_tile("rust",[(y,t),(y+w*.4,t-.04),(y+w,t-.02),(y+w*.79,t+.015),
                           (y+w*.40,t+.01),(y+w*.19,t+.05)],.148)
    b.begin("Ram | recessed forward rangefinder")
    for y in (-5.3,5.47):
        p=brow_point(y,.62,.125)
        box("steeldk",p,(.87,2.04,.26),.095)
        box("verd",p+Vector((.12,0,.18)),(.73,1.94,.19),.09)
        for dy in (-.56,.05,.65):
            box("gun",p+Vector((-.393,dy,.040)),(.11,.31,.10),.02)
    b.begin("Ram | torn laminated port jaw")
    armor("faded",[(-15.46,-6.40,.44),(-14.53,-6.54,1.0),(-13.73,-6.71,.89),
                   (-13.37,-7.14,.78),(-13.74,-7.03,.81),(-13.87,-7.24,.74),
                   (-14.16,-7.19,.75),(-14.31,-7.49,.60),(-14.59,-7.40,.55),(-15.31,-6.98,.44)],.15)
    armor("oxide",[(-15.07,-6.48,-.38),(-13.88,-6.42,-.68),(-11.97,-6.49,-.47),
                   (-12.09,-7.09,-.51),(-12.31,-7.05,-.58),(-12.47,-7.42,-.65),
                   (-12.80,-7.32,-.69),(-13.21,-7.73,-.75),(-13.64,-7.53,-.74),(-14.01,-7.66,-.63),
                   (-13.99,-7.47,-.65),(-14.45,-7.40,-.61),(-14.76,-6.98,-.39)],.20)
    for x,extra in [(-14.94,.08),(-13.50,.26),(-12.40,.10)]:
        p=(x,-6.51,.02)
        q=(x+.07,-7.14-extra,-.07)
        beam("steeldk",p,q,.18,.40)
        beam("steel",(x,-6.55,.22),(x+.07,-7.13-extra,.13),.27,.065)
    b.begin("Ram | far chisel wear strip")
    for lo,hi in [(7.05,8.30),(8.46,9.07),(9.23,10.09)]:
        brow_tile("faded",[(lo,.13),(hi,.13),(hi,.34),(lo,.28)],.12)


def neck():
    b.begin("Neck | armored keel and narrowed shoulders")
    spine_shell("gun",[(-14.05,3.24,2.75,.48,-.03),(-12.12,4.16,3.14,.57,-.08),
                       (-10.56,3.03,2.78,.56,-.03),(-8.87,2.96,2.72,.50,.04),
                       (-7.01,4.07,3.36,.59,.12),(-5.41,5.96,4.64,.59,.09)])
    for y in (-1,1):
        rail=[(-12.86,y*1.81,.03),(-11.1,y*1.91,-.18),(-10.15,y*1.56,-.25),
              (-8.85,y*1.57,-.21),(-7.21,y*2.21,-.04),(-6.37,y*2.63,.02)]
        for p,q in zip(rail,rail[1:]):
            beam("oxide",p,q,.21,.32)
    b.begin("Neck | ramming load shoulders")
    for side in (-1,1):
        short=.42 if side<0 else 0
        support=[Vector((x,side*(y-short),z)) for x,y,z in
                 [(-13.56,5.27,.04),(-11.69,4.25,.16),(-10.66,3.47,.16),(-8.43,1.65,.04)]]
        for p,q in zip(support,support[1:]):
            beam("gun",p,q,.41,.62)
            top=Vector((0,0,.31))
            beam("faded" if side<0 else "verd",p+top,q+top,.59,.15)
        armor("oxide",[(-11.55,side*(4.36-short),.43),(-10.39,side*(3.58-short),.40),
                        (-9.81,side*(2.60-short),.38),(-10.73,side*(3.18-short),.47),
                        (-11.56,side*(3.79-short),.47)],.12)
    armor("faded",[(-12.29,-1.50,1.51),(-10.72,-1.10,1.41),(-9.06,-1.06,1.40),
                   (-8.38,-1.19,1.51),(-8.38,1.19,1.51),(-9.06,1.06,1.40),
                   (-10.72,1.1,1.41),(-12.29,1.50,1.51)],.14)
    for x in (-11.94,-10.03,-8.79):
        beam("steel",(x,-1.11,1.47),(x,1.11,1.47),.19,.14)
    b.begin("Neck | old command barbette")
    tube_axis("rustdk",(-13.43,0,1.29),(0,0,1),[(1.44,0),(1.66,.32),(1.56,.63)],14)
    tube_axis("steel",(-13.43,0,1.91),(0,0,1),[(1.46,0),(1.40,.25)],14)
    spine_shell("gun",[(-14.68,1.50,.52,.19,2.34),(-14.19,2.62,.93,.27,2.49),
                       (-12.72,2.46,1.03,.24,2.54),(-12.22,1.81,.69,.24,2.49)])
    deck_plate("verd",[(-14.24,-.88),(-13.90,-1.09),(-12.69,-1.0),(-12.43,-.66),
                       (-12.43,.64),(-12.74,1.02),(-14.15,.91)],3.064,.13)
    # Stub gun on one side leaves the recoil sleeve bare beside its intact partner.
    for y,length in ((-.47,.68),(.47,2.27)):
        tube_axis("rust",(-14.43,y,2.43),(-1,0,0),[(.33,0),(.31,.60)],10)
        tube_axis("gun",(-14.91,y,2.43),(-1,0,0),[(.23,0),(.20,length)],10)
        tube_axis("steel",(-14.88-length,y,2.43),(-1,0,0),[(.223,0),(.218,.18),(.125,.18)],10)


def citadel():
    b.begin("Citadel | staggered belt armor")
    belts=[(-186,-127,[(-7.8,-3.82,"gun"),(-3.73,2.50,"rustdk"),(2.59,8.01,"gun")]),
           (-126,-84,[(-7.79,-4.01,"rust"),(-3.92,.05,"gun"),(.13,3.85,"verd"),(3.91,8.09,"rust")]),
           (-83,-45,[(-7.8,-4.32,"verd"),(-4.24,-.20,"oxide"),(-.12,4.86,"verd"),(4.96,8.2,"oxide")]),
           (-44,-13,[(-7.79,-5.0,"faded"),(-4.88,.04,"verd"),(.13,4.2,"verd"),(4.31,8.52,"rust")]),
           (-12,14,[(-7.81,-4.52,"rust"),(-4.43,-1.03,"verd"),(-.95,3.24,"oxide"),(3.30,5.77,"faded")]),
           (15,53,[(-7.82,-4.63,"verd"),(-4.53,-3.55,"faded"),(3.42,4.53,"rust")]),
           (54,100,[(-7.75,-5.6,"rust"),(-5.55,-4.87,"gun"),(5.11,6.15,"faded")]),
           (101,140,[(-7.59,-4.72,"rustdk"),(-4.64,-3.48,"rust"),(2.41,3.18,"verd")]),
           (141,173,[(-7.56,-3.9,"gun"),(-3.82,-.54,"rustdk"),(-.45,3.01,"gun")])]
    for row,(lo,hi,plates) in enumerate(belts):
        for i,(xa,xb,mat) in enumerate(plates):
            band(mat,xa,xb,lo,hi,rag=.53 if i==len(plates)-1 else .05,seed=row*31+i,
                 open_edge=(lo==-12 and i>0) or (lo==15 and i==1))
    b.begin("Citadel | transverse frames")
    for x,start,end in [(-6.8,-178,179),(-4.5,-179,142),(-2.7,-151,90),(.69,-157,153),
                         (3.79,-153,100),(6.12,-125,132),(8.12,-139,65)]:
        frame_run(x,start,end,.43)
        if x in (.69,3.79,6.12):
            frame_run(x,154,201,.37)
    for x1,x2,phi in [(-7.3,8.25,-39),(-6.49,7.65,163),(-2.95,1.24,109),(3.44,6.86,78)]:
        points=[hull_point(x,phi,-.41) for x in (x1,(x1+x2)/2,x2)]
        for p,q in zip(points,points[1:]):
            beam("girder",p,q,.29,.34)
    b.begin("Armor | retired livery")
    for mat,coords in [
        ("faded",[(-6.28,9),(-5.02,12),(-5.10,17),(-5.36,18),(-5.21,22),(-5.79,25),(-5.91,18)]),
        ("rust",[(-3.92,-46),(-2.85,-50),(-2.37,-44),(-3.1,-45),(-3.37,-42)]),
        ("chalk",[(3.81,-53),(4.42,-57),(4.8,-54),(5.38,-56),(5.23,-51),(4.52,-47),(4.50,-49)]),
        ("rust",[(4.7,-1),(5.05,-5),(5.35,-4),(5.17,-1),(5.30,.8),(4.86,1.4)])]:
        skin_patch(mat,coords)
    b.begin("Decks | cut open through two storeys")
    outlines=[
        (-.60,[(-6.35,-2.53),(-4.6,-3.36),(-3.65,-2.08),(-2.4,-2.13),(-1.91,-1.03),(-.55,-1.10),
               (-.24,-.47),(1.65,-.42),(2.35,.30),(4.67,.31),(5.21,1.08),(7.33,1.06),(7.44,2.82),(-6.33,2.48)]),
        (-1.74,[(-6.35,-2.5),(-4.67,-3.98),(-3.46,-4.0),(-3.03,-3.27),(-.25,-3.31),(.50,-2.39),
                (1.74,-2.41),(2.27,-1.64),(3.88,-1.61),(4.20,-.71),(6.10,-.53),(7.2,.85),(7.21,2.66),(-6.35,2.14)])]
    for i,(z,outline) in enumerate(outlines):
        deck_plate("steel" if i==0 else "rustdk",outline,z,.14)
    for i in range(9):
        x=-5.11+i*1.44
        y=1.06 if i<5 else 1.93
        box("steeldk",(x,y,.095),(1.40,.30,1.28),.06)
        box("gun" if i%3 else "rust",(x,y-.19,.09),(1.14,.13,.97),.05)
        box("slate",(x+.14,y-.29,.15),(.46,.075,.64),.034)
        beam("tan",(x-.54,y-.24,-.54),(x-.54,y-.24,.64),.065,.08)
        if i in (2,6):
            box("win",(x+.14,y-.342,.36),(.16,.016,.047),.005)


def broadside(x,y,side,angle,broken=False):
    b.begin(("Near" if side<0 else "Far")+f" broadside | casemate {x:g}")
    turn=R("Z",angle) @ R("Z",180 if side<0 else 0)
    with b.push(T(x,y,.44 if broken else .64) @ turn):
        def turret_lip(mat,poly,z0,z1,topscale):
            center=Vector((0,.25,0))
            rings=[]
            for z,s in ((z0,1),(z1,topscale)):
                ring=[]
                for u,v in poly:
                    p=center+(Vector((u,v,0))-center)*s
                    ring.append(Vector((p.x,p.y,z)))
                rings.append(ring)
            b.emit(mat,*kit["loft"](rings))
        footprint=[(-1.67,-.66),(-1.29,-1.05),(1.28,-1.05),(1.62,-.57),
                   (1.49,1.37),(.89,1.68),(-.91,1.68),(-1.55,1.33)]
        turret_lip("gun",footprint,-.65,-.09,1.03)
        deck_plate("steeldk",footprint,-.035,.10)
        for s in (-1,1):
            shoulder=[(s*.47,-.78),(s*1.25,-.78),(s*1.61,-.42),(s*1.48,1.34),
                      (s*1.10,1.53),(s*.62,1.17),(s*.46,.38)]
            turret_lip("rustdk",shoulder,-.02,.30,1.0)
            turret_lip("faded" if broken and s==1 else "verd",shoulder,.30,.90,.84)
        box("rust",(.0,-.53,.51),(2.42,.67,.69),.21)
        for s in (-1,1):
            length=1.90 if s==1 and broken else 2.77
            tube_axis("steel",(s*.285,-.11,.40),(0,1,0),[(.275,0),(.27,1.09),(.235,1.27)],10)
            tube_axis("gun",(s*.285,.82,.40),(0,1,0),[(.185,0),(.155,length-.82)],10)
            tube_axis("rustdk",(s*.285,length,.40),(0,1,0),[(.18,0),(.19,.23),(.10,.23)],10)
            tube_axis("steel",(s*.285,length-.20,.40),(0,1,0),[(.174,0),(.175,.13)],10)
        deck_plate("gun",[(-.89,-.80),(.88,-.80),(.81,-.30),(.45,-.07),(-.59,-.10),(-.91,-.31)],.96,.085)


def drives():
    b.begin("Stern | armored port drive spindle")
    with b.push(T(0,3.25,-.19)):
        spine_shell("gun",[(6.22,2.51,2.66,.48,0),(8.62,4.09,3.50,.71,0),
                           (11.14,4.18,3.61,.66,0),(13.96,3.39,3.16,.56,0)])
        for x0,x1,w,z,mat in [(7.40,9.25,1.39,1.85,"oxide"),(9.38,11.35,1.46,1.91,"verd"),
                              (11.47,13.62,1.21,1.84,"faded")]:
            armor(mat,[(x0+.15,-w+.23,z),(x0+.48,-w,z),(x1+.28,-w+.17,z),
                       (x1-.13,w-.07,z),(x0-.19,w,z),(x0-.27,w-.22,z)],.15)
        for x,shift in ((9.41,-.04),(11.50,.10)):
            beam("gun",(x+.31,-1.20,1.934),(x+shift,1.23,1.934),.13,.10)
        for x in (10.07,12.35):
            box("steeldk",(x,.12,1.959),(.83,1.17,.08),.10)
            for n in (-.26,0,.26):
                beam("steel",(x+n-.080,-.29,2.014),(x+n+.080,.53,2.014),.075,.061)
        for mat,xa,prof in [
            ("gun",13.12,[(1.61,0),(1.96,.26),(2.02,.47),(1.97,.81),(1.60,1.02)]),
            ("rust",13.48,[(1.99,0),(2.05,.11),(2.04,.30),(1.98,.41)]),
            ("steel",13.97,[(1.36,0),(1.30,.65),(1.50,1.14)]),
            ("steeldk",14.79,[(1.38,0),(1.78,1.62),(1.94,2.79),(1.93,3.01),(1.65,3.01),(1.27,2.02),(.78,1.0)]),
            ("gun",17.43,[(1.92,0),(1.99,.22),(1.98,.44),(1.71,.44),(1.67,.19)])]:
            tube_axis(mat,(xa,0,0),(1,0,0),prof)
        for k in range(8):
            a=k*math.tau/8
            u,v=math.sin(a),math.cos(a)
            beam("steel",(14.99,1.37*u,1.37*v),(17.28,1.87*u,1.87*v),.14,.155)
    b.begin("Stern | torn starboard engine bed")
    with b.push(T(0,-3.16,-.62)):
        spine_shell("rustdk",[(6.49,1.55,1.56,.3,.05),(8.40,3.32,2.47,.59,.08),
                              (10.42,2.69,2.26,.51,.14)])
        tube_axis("gun",(10.02,0,.10),(1,0,0),[(1.25,0),(1.44,.42),(1.43,.63),(1.10,.63),(.98,.40)])
        for s in (-1,1):
            stations=[(10.38,s*.98,.32),(12.39,s*1.30,.12),(14.15,s*1.39,-.07),
                      ((15.35 if s>0 else 16.17),s*(1.11 if s>0 else 1.72),(-.48 if s<0 else .04))]
            for p,q in zip(stations,stations[1:]):
                beam("oxide",p,q,.28,.46)
                beam("steel",Vector(p)+Vector((0,0,.22)),Vector(q)+Vector((0,0,.22)),.43,.10)
        armor("verd",[(10.81,-.81,.50),(12.18,-1.02,.39),(13.21,-1.19,.20),(13.70,-1.34,.17),
               (13.52,-1.59,.10),(13.68,-1.76,.09),(13.22,-1.72,.15),(13.12,-1.96,.14),
               (12.77,-1.86,.22),(12.65,-2.06,.22),(11.51,-1.85,.40)],.09)
        kit["pipe"](b,"rust",[(10.4,.45,.71),(11.30,.61,.65),(11.89,.75,.22),(12.59,.82,.09)],
                    .10,bend=.10)


def camp_and_citadel_fittings():
    b.begin("Salvage | habitation foundation")
    for x,y,sx,sy in [(-2.8,1.85,5.6,3.5),(2.25,2.05,3.65,3.55)]:
        box("rustdk",(x,y,2.83),(sx,sy,.66),.19)
        box("gun",(x,y,3.15),(sx,sy,.10),.16)
    b.begin("Salvage | exposed deck hardpoint")
    box("gun",(-1.50,-2.67,-1.60),(1.35,.82,.14),.08)
    b.begin("Citadel | conning hood")
    with b.push(T(5.98,1.67,2.29)):
        spine_shell("rustdk",[(-1.55,2.17,.76,.26,.20),(-.94,2.81,1.21,.32,.38),(1.42,2.52,1.02,.3,.47)])
        spine_shell("gun",[(-1.26,1.61,.46,.18,.97),(-.69,2.21,.80,.24,1.09),(1.22,1.94,.64,.20,1.08)])
        deck_plate("verd",[(-1.07,-.67),(-.56,-1.02),(.98,-.89),(1.23,-.62),
                           (1.19,.67),(.96,.85),(-.66,.96),(-1.08,.53)],1.51,.13)
        for x in (-.56,-.15,.26,.67):
            box("steeldk",(x,-1.00,1.13),(.31,.10,.17),.024)
        for y in (.36,.68):
            beam("rust",(.65,y,1.50),(1.07,y,2.60),.13,.19)
    b.begin("Decks | severed coolant line")
    kit["tube"](b,"rust",[(2.61,-1.58,1.58),(2.74,-1.63,.96),(2.89,-1.90,.43),
                          (3.14,-1.89,-.04),(3.39,-1.98,-.24)],.08,smooth=3)



def build_hull(forebody, destination):
    forebody()
    citadel()
    broadside(-4.64,4.29,1,-10)
    broadside(-.05,5.04,1,1)
    broadside(4.45,4.64,1,12)
    broadside(-5.46,-3.19,-1,-15,broken=True)
    drives()
    camp_and_citadel_fittings()
    scene=bpy.context.scene
    root,tris=b.finish("Scrap ship",kit["materials"](),scene)
    col=bpy.data.collections["Scrap ship"]
    ink=bpy.data.collections["Ink preview (render only)"]
    for ob in list(ink.objects):
        if ob.name.startswith(("Armor | retired","Decks |","Ram | faded")):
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
    bpy.ops.wm.save_as_mainfile(filepath=str(destination),compress=True)
    print("HULK",tuple(round(v,3) for v in b.high-b.low),"solid triangles",tris)


if __name__ == "__main__":
    bastioned = runpy.run_path(str(folder / "bow-studies/bastioned.py"))["build"]
    build_hull(lambda: bastioned(globals()), folder/"blend/scrap-ship.blend")
