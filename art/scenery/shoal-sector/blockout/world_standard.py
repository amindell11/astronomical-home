"""Three approved comparison subjects. Run directly in Blender 5.1 with -- build or -- render."""
from pathlib import Path
import sys,tempfile,json
ROOT=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(ROOT))
import bpy
from world_shapes import *
from style_test import original_stone,finish
from worked_basalt import Site


def deck_walk(name,points,width):
    pts=list(map(Vector,points));vs=[]
    for i,p in enumerate(pts):
        prev=pts[max(0,i-1)];nxt=pts[min(len(pts)-1,i+1)]
        f=Z.cross(p-prev).normalized() if i else Z.cross(nxt-p).normalized()
        g=Z.cross(nxt-p).normalized() if i<len(pts)-1 else f
        side=(f+g)/(1+f.dot(g))*width*.5
        vs.extend([p-side-Z*.14,p+side-Z*.14,p+side,p-side])
    fs=[(3,2,1,0),tuple(range(len(vs)-4,len(vs)))]
    fs.extend((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j) for i in range(len(pts)-1) for j in range(4))
    mesh(name,vs,fs,HULL)


def stair_flight(a,b):
    a,b=Vector(a),Vector(b)
    side=Z.cross(b-a).normalized()
    n=max(2,round(abs(b.z-a.z)/.044))
    for s in [-1,1]:
        off=side*.35*s
        beam("Folded stair stringer",a+off-Z*.085,b+off-Z*.085,.082,.21,IRON)
    for i in range(n):
        p=a.lerp(b,i/n);q=a.lerp(b,(i+1)/n)
        q.z=p.z
        beam("Stair tread",p-Z*.022,q-Z*.022,.71,.044,HULL)


def home(name,x,y,az,base,l,w,h,kind):
    from math import radians
    a=radians(az)
    def walkpoint(u):
        v=-w*.5-.215
        return Vector((x+u*cos(a)-v*sin(a),y+u*sin(a)+v*cos(a),base+.146))
    with at(x,y,base,az):
        slab("Occupied bench sill",0,0,l-.13,w-.09,-.69,.175,.24,.055,mat=IRON)
        housing(name,l,w,h,(.23,min(l*.54,2.4)),form={"barrel":"can","stores":"shed","gallery":"lookout","loft":"standard"}[kind])
        if kind=='barrel':
            pressure_bottle(-.24,w*.60,h-.36,l*.78,.43)
            slab("Air transfer box",l*.29,.12,.68,.40,h-.13,h+.19,.105,.045)
            louvres(l*.29,.12,h+.19,.54,.33,3)
        elif kind=='stores':
            wing=[(-1.17,.14),(.64,.14),(.92,.42),(.82,.81),(-.88,.81),(-1.17,.60)]
            plate("Stores roof extension",wing,h-.035,h+.16,.048,mat=PATCH)
            access(l*.27,.005,h,.27)
        elif kind=='gallery':
            wing=[(-l*.43,.08),(-.30,.08),(.16,.46),(.05,w*.42),(-l*.40,w*.42)]
            plate("Replaced gallery roof sheet",wing,h-.034,h+.083,.033,mat=PATCH)
            louvres(l*.26,.18,h,1.02,.54,4)
            pipe_run("Extract duct",[(l*.42,.30,h-.04),(l*.42,.65,h+.10),(.72,.68,h+.10),(.56,.40,h+.06)],.079)
        else:
            slab("Loft head over sleeping berths",.19,w*.24,l*.65,w*.40,h-.07,h+.23,.24,.060)
            access(-.61,w*.25,h+.23,.34)
            pipe_run("Roof water return",[(-l*.41,.57,h-.07),(-l*.32,.70,h+.04),(.56,.70,h+.04),(.73,.59,h+.02)],.075,PATCH)
    return walkpoint(-l*.5+.18),walkpoint(l*.5-.18)


def west():
    site=Site(-9.75,.20,78,510)
    upper=[(-5.46,1.96),(-4.60,1.30),(.28,1.30),(1.27,1.84),(4.38,1.84),(5.45,2.95),
           (5.17,5.54),(3.78,6.20),(-2.88,6.20),(-5.46,4.91)]
    lower=[(-5.55,-.94),(-4.23,-2.27),(.10,-2.27),(1.30,-1.72),(3.39,-1.72),
           (4.89,-.61),(4.89,2.81),(3.94,3.35),(-4.59,3.35),(-5.55,2.49)]
    site.cut("Upper habitation cut",upper,2.49,15)
    site.cut("Lower habitation cut",lower,1.30,15)
    ridge=[(-4.48,5.38),(-2.6,5.75),(-.16,5.65),(1.76,5.26),(4.09,5.60),(4.76,7.65),
           (3.85,8.44),(.15,8.10),(-2.93,8.74),(-4.55,7.84)]
    spur=[(3.43,-1.20),(4.35,-2.44),(6.79,-1.35),(7.42,.27),(6.71,2.02),(4.26,2.47)]
    site.cut("Back row of the west bench",ridge,3.94,16)
    site.cut("Housing in the north notch",spur,2.15,16)
    with site.space():
        plate("Lower residential terrace",lower,.78,2.16,.085,mat=IRON)
        plate("Upper residential terrace",upper,1.94,3.22,.095,mat=HULL)
        low_a=home("Converted pressure-can home",-3.18,.23,7,2.16,3.86,1.66,1.06,'barrel')
        low_b=home("Family stores and living quarters",2.11,.21,-11,2.16,3.39,1.62,1.32,'stores')
        high_a=home("West gallery home",-2.75,3.84,-3,3.22,4.54,2.15,1.37,'gallery')
        high_b=home("Stepped loft home",1.84,4.20,-11,3.22,3.92,1.96,1.66,'loft')
        plate("Back row bearing terrace",ridge,3.44,4.45,.075,mat=IRON)
        plate("Northern landing extension",spur,1.60,2.64,.075,mat=HULL)
        ridge_a=home("Former assay crew bunkhouse",-2.33,7.20,-8,4.45,3.62,1.50,1.13,'stores')
        ridge_b=home("Short upper family hab",2.05,6.99,10,4.45,3.03,1.53,1.40,'barrel')
        north=home("North notch dwelling",5.66,.02,50,2.64,3.00,1.46,1.05,'gallery')
        ridgemid=(ridge_a[1]+ridge_b[0])*.5
        deck_walk("Back terrace gallery",[*ridge_a,ridgemid,*ridge_b],.49)
        deck_walk("North notch gallery",list(north),.49)
        stair_flight(low_b[1],north[0])
        side=Vector((-5.13,2.11,3.366));turn=Vector((-5.08,5.90,4.596))
        deck_walk("West stair foot",[high_a[0],side],.44)
        stair_flight(side,turn)
        deck_walk("Back terrace head",[turn,ridge_a[0]],.44)
        with at(.12,7.18,4.45,90):
            slab("Shared water sled",0,0,1.51,.79,0,.16,.11,.04)
            pressure_bottle(0,0,.40,1.39,.26)
        pipe_run("Back terrace water supply",[(-2.12,6.35,4.62),(-.44,6.37,4.62),(-.08,6.67,4.73),(.13,6.67,4.87)],.073)
        slab("Delivery pallet",4.70,-.77,.83,.55,2.63,2.76,.08,.035,mat=IRON)
        slab("Transfer stores case",4.68,-.77,.72,.47,2.74,3.16,.09,.038)
        lowmid=(low_a[1]+low_b[0])*.5
        highmid=(high_a[1]+high_b[0])*.5
        deck_walk("Lower door gallery",[*low_a,lowmid,*low_b],.49)
        deck_walk("Upper door gallery",[*high_a,highmid,*high_b],.49)
        stair_flight(lowmid+Y*.20,highmid-Y*.20)
        bridge("Pressurised link between upper houses",(-.78,3.84,4.13),(.24,4.31,4.20),.68,.71)
        bridge("Lower service and access tunnel",(-1.65,1.09,2.76),(.92,1.15,2.76),.47,.46)
        slab("Pantry loading bench",-2.64,-1.64,.98,.46,2.14,2.38,.13,.036,mat=IRON)
        slab("Shared food locker",-2.64,-1.64,.83,.37,2.35,2.69,.08,.034,mat=PATCH)
        for a,b in [(low_a[1],low_b[0]),(high_a[1],high_b[0])]:
            short_truss("Gallery transfer beam",a-Z*.17,b-Z*.17,.34,.17,3)
        # The upper gallery crosses the old service cut; its end shoes sit on the terrace.
        for p in [*low_a,*low_b,*high_a,*high_b]:
            slab("Gallery bearing shoe",p.x,p.y,.31,.47,p.z-.245,p.z-.12,.065,.028,mat=IRON)
        pipe_run("Shared habitation water main",[(-4.75,1.26,2.57),(-3.84,1.48,2.60),(-.99,1.48,2.60),
                 (-.58,1.67,2.71),(-.39,1.74,3.48),(-.20,2.15,3.52),(1.66,2.15,3.52),(2.16,2.55,3.52)],.09)
        slab("Common stores pallet",3.99,-.89,.97,.67,2.145,2.31,.14,.045,mat=IRON)
        slab("Household provision locker",3.98,-.92,.78,.50,2.28,2.77,.11,.052)
        slab("Locker lid",3.98,-.92,.80,.51,2.74,2.83,.09,.026,mat=PATCH)


def wharf():
    site=Site(13.18,4.56,-13,884)
    deck=[(-4.85,-.98),(-3.75,-2.06),(.44,-2.06),(1.18,-3.70),(2.89,-3.70),
          (3.50,-2.83),(3.50,-.94),(4.76,-.08),(4.76,2.70),(3.72,3.48),(-4.04,3.48),(-4.85,2.48)]
    back=[(-4.15,2.62),(-3.10,1.88),(3.44,1.88),(4.21,2.72),(3.93,5.59),(2.94,6.03),(-3.50,5.68),(-4.15,4.79)]
    site.cut("Freight approach",deck,1.36,17)
    site.cut("Receiver foundations",back,2.79,17)
    with site.space():
        plate("Cargo wharf casting",deck,.59,2.96,.09)
        plate("Shore manifold plinth",back,2.31,3.68,.08,mat=IRON)
        tank_bay(-.15,3.96,3.64,5.30,3.16,.47)
        machinery("Capstan gearbox",-2.90,.24,2.89,1.00,.58)
        bridge("Cargo handling boom",(-2.90,.24,3.37),(.78,-1.16,3.78),.73,.34)
        slab("Hoist carriage",.70,-1.12,.92,.59,3.54,3.87,.16,.067)
        for y in [-2.67,-2.00]:slab("Dock capture shoe",2.12,y,1.04,.30,2.92,3.14,.09,.044,mat=IRON)
        with at(1.41,.77,2.96):housing("Quay dispatch booth",2.92,1.13,.89,(.18,1.28))
        deck_walk("Crew access apron",[(.17,.0,3.105),(2.59,.0,3.105)],.42)
        slab("Wharf access sill",1.37,.0,2.49,.40,2.925,3.034,.075,.035)
        for xx in [-2.64,-.91,.89]:
            slab("Freight sole plate",xx,-.82,1.62,1.05,2.935,3.008,.105,.024,mat=PATCH if xx< -2 else HULL)
        pipe_run("Receiver delivery main",[(2.52,4.00,4.08),(3.23,4.00,4.08),(3.50,3.71,3.92),
                 (3.50,1.68,3.38),(3.14,1.43,3.21),(2.67,1.38,3.21)],.096,IRON)
        louvres(-3.25,2.72,3.67,1.13,.62,4)
        access(3.49,-.48,2.965,.35)
        short_truss("Dock throat cross frame",(.34,-1.69,2.79),(1.78,-2.62,2.79),.47,.28,3)
        with at(-1.22,.0,2.99,-20):
            slab("Guide bearing access",0,0,.98,.51,-.04,.073,.11,.032,mat=PATCH)


def outposts():
    site=Site(1.36,9.93,-19,471)
    seat=[(-2.66,-1.20),(-2.0,-1.54),(1.72,-1.54),(2.51,-.29),(2.22,1.2),(-1.80,1.23),(-2.66,.65)]
    site.cut("North relay bench",seat,.55,14)
    with site.space():
        plate("Relay terrace",seat,.09,1.32,.074)
        home("North relay and watch quarters",0,.04,0,1.32,3.63,1.46,1.00,'stores')
        deck_walk("Watch quarters access",[(-1.70,-.90,1.466),(1.40,-.90,1.466)],.42)
        wheel("Receiver rotor",1.60,.60,1.25,.52,1.10,[(0,.73),(.20,.86),(.79,.86),(.82,1),(1,1)],IRON)
    site=Site(5.60,-10.18,158,915)
    seat=[(-2.75,-1.22),(-2.19,-1.58),(1.66,-1.58),(2.76,-.38),(2.42,1.34),(-1.88,1.34)]
    site.cut("Water works cut",seat,-1.52,14)
    with site.space():
        plate("Water station • cut steel shoe",seat,-1.83,-.44,.075)
        for y in [.18,.88]:pressure_bottle(-.72,y,-.12,2.62,.32)
        home("Pump attendant quarters",1.04,-.26,0,-.44,2.50,1.28,1.03,'gallery')
        deck_walk("Pump room access",[(-.14,-1.10,-.294),(2.04,-1.10,-.294)],.42)
        pipe_run("Pump inlet",[(.48,.87,-.12),(.87,.87,-.12),(1.03,.65,.01),(1.03,.31,.04)],.087)
    site=Site(-4.46,-10.63,146,912)
    seat=[(-2.41,-.96),(-1.86,-1.49),(.46,-1.49),(2.45,-.62),(2.22,1.20),(-1.26,1.20),(-2.41,.30)]
    site.cut("Survey refuge socket",seat,2.26,14)
    with site.space():
        plate("Refuge seat",seat,1.93,2.85,.078)
        home("Survey refuge",-.17,.07,0,2.85,3.62,1.40,1.10,'barrel')
        deck_walk("Refuge entry deck",[(-1.96,-.83,2.996),(1.29,-.83,2.996)],.42)


def lantern():
    west();wharf();outposts()
    bpy.context.scene['review_focus']=(-11.6,.95,3.7)


def bell(x,y,z,r,l):
    profile=[(0,.72),(-.24,.60),(-.59,.56),(-.94,.86),(-1,1),(-.83,1),(-.35,.72),(0,.82)]
    turned("Drive bell and rolled lip",Vector((x,y,z)),X,Y,Z,[(p*l,k*r) for p,k in profile],IRON,24)


def scrap():
    # The bearer lattice is visible through both sides of the pocket.
    aft=[(-3.49,-.66),(-3.07,-1.22),(-2.40,-1.28),(-1.86,-.87),(-1.86,.72),(-2.40,1.30),(-3.15,1.12),(-3.49,.59)]
    plate("Drive yoke",aft,-.41,.54,.060)
    for y in [-.55,.55]:bell(-3.22,y,-.02,.325 if y>0 else .36,.78 if y<0 else .68)
    with at(-2.69,.37,.53,90):
        cylinder("Derrick brake drum",(-.37,0,.12),(.38,0,.12),.21,IRON,24)
        for u in [-.33,.32]:
            slab("Brake stand",u,0,.20,.52,-.06,.24,.06,.03,mat=IRON)
            cylinder("Brake cheek",(u-.07,0,.12),(u+.07,0,.12),.255,HULL,24)
    louvres(-2.72,-.52,.536,.73,.45,3)
    pipe_run("Brake feed",[(-2.15,-.67,.47),(-2.08,-.52,.61),(-2.08,.46,.61),(-2.43,.46,.68)],.069,PATCH)
    bow=[(1.59,-1.18),(2.25,-1.24),(3.75,-.87),(4.00,-.33),(3.83,.61),(3.19,1.06),(2.21,1.17),(1.59,.61)]
    plate("Clipped collision bow",bow,-.42,.38,.058)
    with at(2.71,.01,.35,90):
        housing("Armoured loadmaster's cab",1.85,1.24,.62,(.01,1.02),False)
        access(-.52,.27,.618,.29)
    fish=[(1.67,-.99),(2.27,-1.06),(2.59,-.89),(2.53,-.71),(1.74,-.65)]
    plate("Welded collision doubler",fish,.364,.453,.025,mat=PATCH)
    for y in [-1.03,1.02]:
        short_truss("Pocket lattice girder",(-2.11,y,-.08),(1.90,y,-.08),.48,.26,6)
        beam("Lower longitudinal",(-2.11,y,-.37),(1.92,y,-.37),.16,.14,HULL)
        for x in [-1.84,-1.22,-.57,.11,.78,1.49]:
            beam("Frame knee",(x,y,-.35),(x+.23,y,.00),.098,.10,HULL)
    for x in [-1.65,-.86,-.03,.79,1.41]:
        beam("Load transverse",(x,-1.06,-.245),(x,1.05,-.245),.145,.17,IRON)
    for y in [-.43,.37]:
        beam("Cargo skid",(-1.83,y,-.13),(1.51,y,-.13),.16,.14,HULL)
    slab("Sealed salvage case",-1.08,-.02,1.35,.92,-.066,.55,.092,.033)
    for j in range(4):
        xx=-1.56+j*.31
        beam("Case side presswork",(xx,-.46,.02),(xx,-.46,.50),.086,.058,HULL)
    slab("Flush container lid",-1.08,-.02,1.29,.89,.53,.606,.065,.024,mat=PATCH)
    for x in [-1.50,-.67]:
        pipe_run("Case restraint",[(x,-.54,-.09),(x,-.49,.59),(x,-.43,.636),
                                  (x,.40,.636),(x,.46,.57),(x,.50,-.09)],.043,IRON)
    for j,(y,x1) in enumerate([(-.43,1.49),(-.06,1.28),(.28,1.41)]):
        start=-.32+.085*j
        for h in [-.015,.245]:
            beam("Salvaged beam flange",(start,y,h),(x1,y,h+.044*j),.23,.068,PATCH if j==1 else HULL)
        beam("Salvaged beam web",(start,y,.119),(x1,y,.119+.044*j),.073,.218,IRON)
    for x in [.02,1.0]:
        pipe_run("Bundle tie",[(x,-.64,-.12),(x,-.58,.31),(x,-.48,.35),
                               (x,.38,.35),(x,.47,.28),(x,.49,-.12)],.050,IRON)
    # The stow shoe is outboard of the loading rectangle.
    machinery("Derrick slew bearing",1.34,1.00,-.105,.36,.75)
    bridge("Derrick heel", (1.34,1.00,.77),(-.06,1.30,.91),.44,.24)
    bridge("Folded lifting jib",(-.06,1.30,.91),(-1.53,.92,.62),.31,.19)
    cylinder("Elbow pin",(-.06,1.09,.83),(-.06,1.48,.83),.144,PATCH,18)
    slab("Jib stow saddle",-1.52,.97,.46,.45,-.14,.48,.065,.036,mat=IRON)
    beam("Grab at rest",(-1.72,.92,.48),(-1.34,.92,.48),.24,.20,HULL)


def drive_drum(x,y,z,r,h,returning=False):
    # Axial sections of the casting create a closed web, a wear band and a separate bearing cap.
    wheel("Closed return drum" if returning else "Closed drive sprocket",x,y,z,r,h,
          [(0,.84),(.08,.94),(.14,.99),(.25,.99),(.28,.94),(.69,.94),(.72,1),(.87,1),
           (.96,.96),(.96,.84),(.86,.805),(.86,.38),(.96,.34)],HULL,48)
    wheel("Bearing housing",x,y,z+h*.91,r*.35,h*.41,[(0,1),(.28,1),(.32,.88),(.80,.88),(1,.78)],IRON,32)
    slab("Bearing inspection cover",x,y,r*.49,r*.43,z+h*1.29,z+h*1.41,r*.08,min(.04,h*.045),mat=PATCH)
    if not returning:
        from geometry import arc
        for start,end in [(112,210),(223,310)]:
            arc("Replaceable face plate",x,y,z+h*.852,r*.798,r*.565,h*.105,start,end,PATCH,18)
        for a in [10,40,70,100]:
            with at(x,y,z,a):
                slab("Replaceable chain dog",r-.02,0,.32,.41,h*.31,h*.69,.072,.046,mat=HULL)


def forged_link(a,b,tilt,mat):
    d=(b-a).normalized()
    side=Z.cross(d).normalized();up=d.cross(side)
    v=side*cos(tilt)+up*sin(tilt)
    n=d.cross(v).normalized()
    bar=.186;rad=.67
    straight=(b-a).length*.5+bar-rad
    center=(a+b)*.5
    ring=[]
    # Two forged bows and two long bearing faces form one complete, interlocked link.
    for sign in [1,-1]:
        for i in range(13):
            t=-pi/2+i*pi/12+(0 if sign==1 else pi)
            outward=d*cos(t)+v*sin(t)
            p=center+d*straight*sign+outward*rad
            width=bar*(1.04+.12*abs(cos(t)))
            ring.append([p+outward*(width*r)+n*(bar*h) for r,h in
                         [(-1,-.57),(-.65,-1),(.62,-1),(1,-.57),(1,.57),(.62,1),(-.65,1),(-1,.57)]])
    m=len(ring);count=8
    mesh("Edgewise forged link" if tilt>.6 else "Flat forged link",sum(ring,[]),
         [(i*count+j,i*count+(j+1)%count,((i+1)%m)*count+(j+1)%count,((i+1)%m)*count+j)
          for i in range(m) for j in range(count)],mat)


def ferry():
    bed=[(-11.9,7.7),(-10.38,6.32),(-11.47,6.05),(-10.72,5.22),(-11.49,4.59),(-10.04,4.32),
         (-11.62,1.09),(-8.36,1.37),(-7.03,.56),(-4.01,.95),(-1.92,2.39),(-1.78,5.36),
         (-3.28,7.10),(-6.28,7.48),(-8.75,7.14)]
    plate("Severed machine deck",bed,-.96,.26,.075)
    drive_drum(-4.51,4.12,.215,2.40,.85)
    cowl=[(-10.86,6.33),(-9.86,2.14),(-8.54,1.60),(-6.24,1.70),(-5.57,2.21),
          (-6.76,3.18),(-7.27,4.31),(-6.81,5.26),(-5.68,6.15),(-6.52,6.81),(-9.78,6.99)]
    plate("Clipped reduction housing",cowl,.12,1.32,.090)
    with at(-8.25,4.20,1.32,97):
        cover=[(-1.50,-.62),(1.22,-.62),(1.58,-.26),(1.40,.54),(-1.22,.54),(-1.50,.30)]
        plate("Split gearbox lid",cover,-.02,.092,.033,mat=PATCH)
        louvres(.89,-.02,.092,.91,.65,4)
        access(-1.07,-.04,.094,.36)
    pipe_run("Gear-oil return",[(-9.78,5.94,1.15),(-9.83,5.65,1.48),(-10.03,4.59,1.48),
             (-9.55,2.66,1.47),(-9.13,2.34,1.47),(-8.68,2.32,1.30)],.112,IRON)
    with at(-9.21,5.84,1.40,17):
        cylinder("Oil cooler header",(-.50,0,0),(.50,0,0),.17,HULL,20)
    for y in [2.22,5.86]:
        beam("Sheared deck girder",(-11.65,y,-.58),(-6.68,y+.23,-.54),.30,.43,IRON)
    path=list(map(Vector,[(-4.55,6.36,.60),(-1.73,6.75,.56),(1.37,6.48,.48),(4.32,5.68,.34),(7.13,4.12,.15),(9.24,2.03,.02),(10.03,-.70,-.13),(9.63,-3.48,-.27),(7.83,-5.64,-.13),(4.98,-6.75,.09),(1.96,-6.66,.24),(-.42,-5.64,.42)]))
    for i,(a,b) in enumerate(zip(path,path[1:])):
        forged_link(a,b,(72 if i%2 else -10)*pi/180,IRON if i%2 else HULL)
    for sign in [-1,1]:
        pts=[]
        for i in range(4):
            p=path[i];t=path[min(i+1,3)]-path[max(0,i-1)]
            pts.append(p+Z.cross(t).normalized()*(1.015*sign))
        for p,q in zip(pts,pts[1:]):
            beam("Guide channel web",p-Z*.48,q-Z*.48,.18,.89,IRON)
            beam("Upper wear flange",p-Z*.05,q-Z*.05,.30,.14,HULL)
        short_truss("Guide support bay",pts[0]-Z*.59,pts[-1]-Z*.59,.29,.20,4)
    for i in range(4):
        p=path[i];t=path[min(i+1,3)]-path[max(0,i-1)];off=Z.cross(t).normalized()*1.06
        beam("Channel floor tie",p-off-Z*.86,p+off-Z*.86,.25,.20,IRON)
    with at(-.05,6.70,.51,-5):
        for s in [-1,1]:
            slab("Inspection bridge foot",0,s*1.04,1.50,.27,-.16,1.07,.10,.05,mat=IRON)
        slab("Guide access hood",0,0,1.95,2.49,1.00,1.29,.30,.070)
        slab("Hood overlap",-.42,0,.74,2.17,1.27,1.35,.13,.033,mat=PATCH)
    drive_drum(-1.43,-4.85,.02,1.32,.49,True)
    beam("Idler bearing arm",(-1.68,-4.67,.12),(-.29,-5.71,.26),.43,.34,IRON)
    with at(9.93,-.76,.03,77):
        for y in [-.75,.75]:slab("Ferry chain jaw",0,y,1.79,.36,-.29,.56,.15,.064,mat=IRON)
        deck=[(-1.70,-1.57),(-1.28,-1.98),(.91,-1.98),(1.72,-1.28),(1.72,1.45),
              (1.19,1.77),(-1.24,1.77),(-1.70,1.26)]
        plate("Transfer pallet",deck,.48,.76,.075,.12,.075)
        slab("Recovered power cassette",-.10,-.18,2.51,1.98,.65,1.45,.36,.075)
        slab("Cassette service end",.63,-.19,.64,1.65,1.42,1.54,.14,.039,mat=PATCH)
        louvres(.66,-.19,1.53,.46,.95,2,90)
        for x in [-.77,.41]:
            beam("Hold-down", (x,-1.22,.72),(x,-1.02,1.34),.19,.14,IRON)
            beam("Hold-down", (x,.91,1.30),(x,1.22,.72),.19,.14,IRON)


SUBJECTS={1:lantern,13:scrap,18:ferry}


def build():
    rows=json.loads((ROOT/'manifest.json').read_text())
    import geometry as g
    with tempfile.TemporaryDirectory(dir=ROOT,prefix='.world-src-') as tmp:
        for r in rows:
            i=r['id']
            if i not in SUBJECTS:continue
            keep=set()
            if i==1:keep=original_stone(r,Path(tmp))
            else:g.reset(i)
            SUBJECTS[i]()
            r.update(finish(r['name'],ROOT/r['file'],60000 if i!=13 else 25000,i!=1,keep))
            print('WORLD',i,r['dimensions'],r['triangles'],flush=True)
    (ROOT/'manifest.json').write_text(json.dumps(rows,indent=2)+'\n')


if __name__=='__main__':
    mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'all'
    if mode in ['build','all']:build()
    if mode in ['render','all']:
        from world_compare import render
        render()
