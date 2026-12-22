from geometry import *


def hopper(x,y,z,l,w,h):
    for side in [-1,1]:
        solid("Flared hopper cheek",[(x-l*.5,y+side*w*.18,z),(x+l*.5,y+side*w*.18,z),(x+l*.5,y+side*w*.5,z+h),(x-l*.5,y+side*w*.5,z+h)],[(x-l*.5,y+side*(w*.18+.1),z),(x+l*.5,y+side*(w*.18+.1),z),(x+l*.5,y+side*(w*.5+.1),z+h),(x-l*.5,y+side*(w*.5+.1),z+h)],HULL)
    box("Hopper throat",x,y,z,l,w*.40,.18,DARK)
    for i in range(6):
        xx=x-l*.41+i*l*.164
        rod("Grizzly bar",(xx,y-w*.44,z+h*.84),(xx,y+w*.44,z+h*.84),w*.033,PATCH,6)


def headframe():
    radii=[17,17.9,15.2,12.4,10.3,9.8,8.9,10.3,10.8,13,15.3,16,15.6,14.4,13.7,14.2,9.7,5.8,3.7,3.5,4.3,6.4,9.8,13.3]
    verts=[]
    for fraction,level,rough in [(0,.33,0),(.48,.18,.42),(.85,-.50,.89),(1,-1.9,.98),(.89,-5.4,1.1),(.57,-7.3,.73),(0,-5.9,0)]:
        for j,outer in enumerate(radii):
            t=TAU*j/len(radii)
            r=2.48+fraction*(outer-2.48)
            verts.append((-2+r*cos(t),2+r*sin(t),level+rng.uniform(-rough,rough)))
    faces=[]
    n=len(radii)
    for k in range(7):
        for j in range(n):
            a=k*n+j;b=k*n+(j+1)%n;c=((k+1)%7)*n+(j+1)%n;d=((k+1)%7)*n+j
            faces.extend([(a,d,c),(a,c,b)])
    fractured_rock("Bored quarry wall",verts,faces,1.15)
    basalt("Excavated toe",[(-15,-7),(-11,-10),(-8,-11),(-4,-10),(-4,-8),(-7,-6),(-8,-3),(-12,-2)],-.6,5)
    for stone in [(-12,5,-.35,11,7,7.2,34,20),(-10,-5,-1.5,8,5.8,5,53,14),(1,8,.08,13,5,7.4,-9,41),(12,3,-1.3,8,5.4,5,30,20),(-7,-8,-1.55,6.7,4,4.2,-17,37)]:
        outcrop(*stone)
    arc("Shaft lining",-2,2,-3.4,2.56,2.38,4.05,mat=IRON,n=16)
    disk("Shaft sump",-2,2,-3.35,2.42,.18,DARK,16)
    arc("Shaft collar",-2,2,.06,3.25,2.39,.51,mat=IRON,n=16)
    for x in [-7,3.2]:
        truss("Rock-bolted tower bearer",(x,-2.15,-.3),(x,6.8,-.29),.84,.94,6)
        box("Leg shoe",x,-1.28,-.32,1.17,2.3,.44,PATCH)
    arc("Cut shaft lip",-2,2,.59,3.02,2.44,.16,mat=PATCH,n=14)
    for s in [-1,1]:
        foot=(-7,2+s*4,-.55); top=(-.6,2+s*1.62,7)
        heel=(3.2,2+s*3,-.35)
        rod("Headframe backstay",foot,top,.35,HULL,6)
        rod("Battered winding leg",heel,top,.44,PATCH,6)
        for f,g in [(.17,.49),(.49,.73)]:
            a=Vector(foot).lerp(Vector(top),f)
            b=Vector(heel).lerp(Vector(top),g)
            rod("Tower lattice",a,b,.2,IRON,5)
            rod("Tower lattice",Vector(heel).lerp(Vector(top),f),Vector(foot).lerp(Vector(top),g),.2,IRON,5)
    rod("Head sheave axle",(-.6,-.05,7),(-.6,4.1,7),.29,IRON)
    for y in [.45,3.55]:
        rod("Sheave rim",(-.6,y-.17,7),(-.6,y+.17,7),1.25,HULL,16)
        rod("Hoist wire",(-9,y,.95),(-1.1,y,8.1),.082,IRON)
        rod("Hoist return",(.38,y,7.3),(-1.42,y,.6),.082,IRON)
    with at(-8.9,2,.4,90):tank("Winding drum",0,0,.69,4.85,1.13)
    truss("Ore conveyor",(1.1,1.8,2.2),(11,-5,.5),2.4,1.25,8)
    with at(5.95,-1.6,1.36,-34.55):
        solid("Sloping ore chute",[(-6,-.74,.73),(6,-.74,-.97),(6,.74,-.97),(-6,.74,.73)],[(-6,-.74,.85),(6,-.74,-.85),(6,.74,-.85),(-6,.74,.85)],HULL)
        for s in [-1,1]: rod("Chute lip",(-6,s*.81,1.03),(6,s*.81,-.67),.18,PATCH,6)
    truss("Loading ledge",(8,2,-.13),(13,-6,-.13),2.7,1.15,6)
    with at(13,-5.8,-.18,-3):
        box("Cantilevered loading deck",0,0,-.25,6.2,4.6,.68,HULL)
        rail("Loading ledge",[(3,-2.1,.08),(3,2.1,.08),(-.3,2.1,.08)])
        crate(.55,.9,.56,1.7,1.2,.95)
    hab(7,4.5,.22,5.1,2.6,1.5,14)


def sorter():
    for y in [-2.18,2.18]:
        tank("Barge buoyancy hull",0,y,-.35,13.45,.83)
    for x in [-5.5,-2,1.3,4.9]:box("Transverse bearer",x,0,-.28,.67,5,.64,IRON)
    box("Machinery deck",-1,0,.10,10,4,.48,HULL)
    hopper(-3.15,-.1,.38,4.65,3.15,1.28)
    with at(1.25,-.05,1,2):
        tank("Rotating sizing screen",0,0,0,3.8,1.11,IRON)
        for x in [-1.5,-.9,-.3,.3,.9,1.5]:
            rod("Screen hoops",(x-.05,0,0),(x+.05,0,0),1.17,PATCH,12)
        for a in [0,.6,1.2,1.8,2.4,3.0]:
            rod("Trommel rails",(-1.6,cos(a)*1.12,sin(a)*1.12),(1.6,cos(a)*1.12,sin(a)*1.12),.07,HULL,6)
    for s in [-1,1]:
        truss("Discharge belt",(3,0,.91),(6.95,s*2.9,.41),1,.56,4)
        rod("Ore belt",(3,0,.91),(6.95,s*2.9,.41),.36,HULL,4)
    with at(-.2,1.35,.40):
        tank("Screen drive motor",0,0,.18,2.12,.43)
        for x in [-.72,.72]:box("Motor mount",x,0,-.16,.43,.91,.51,IRON)
    hab(-4.9,2,.31,2.9,1.65,1.05)
    rail("Service catwalk",[(-3.2,-2.6,.33),(2.8,-2.6,.33)])


def drill_a():
    basalt("Borehole boulder",[(-4.3,-2.1),(-2.2,-3.9),(.4,-3.4),(2.7,-2.2),(3.5,.1),(2.9,2.3),(.3,3.5),(-2.6,3),(-4.8,1)],0,3.8)
    outcrop(-2.65,-.55,-.65,4.4,2.3,3.4,74,31)
    outcrop(1.8,1.78,-.59,3,2.1,2.7,-21,23)
    outcrop(.26,-2.55,-.83,3.5,1.55,2.75,-22,38)
    disk("Bore casing",.1,0,.0,1.6,.39,IRON)
    arc("Bore flange",.1,0,.38,1.55,.82,.18,mat=PATCH,n=12)
    for i in range(3):
        a=i*TAU/3+.3
        rod("Tripod strut",(.1+2.35*cos(a),2.35*sin(a),-.04),(.18,0,3.1),.17,HULL,6)
    disk("Percussion head",.18,0,2.15,.55,1.05,PATCH,10)
    rod("Drill stem",(.18,0,.35),(.18,0,2.4),.16,IRON)
    with at(-2.35,1.1,.24,65):tank("Compressor",0,0,.25,2.8,.53)
    pipe("Compressor hose",[(-2.3,1,.7),(-1.4,1.8,.48),(.4,1.7,.51),(.7,.5,1.6),(.25,0,2.4)],.09,DARK)
    truss("Core sample rack",(-1,-2.2,.42),(2.5,-2.5,.34),.85,.5,3)


def drill_b():
    basalt("Long fractured ore seam",[(-5.6,-1.4),(-4.4,-2.9),(-1.5,-2.3),(.9,-2.5),(4.1,-1.9),(5.7,-.7),(5,1.1),(2,1.5),(.7,2.7),(-1.7,2.2),(-4,2.6)],0,2.9)
    outcrop(-2.2,-1.65,-.55,5.6,1.65,2.55,5,-23)
    outcrop(3.6,.7,-.43,3.5,2.2,2.8,-13,19)
    outcrop(-1.6,1.7,-.62,4.52,2.19,3.2,22,37)
    with at(-.1,-.2,.25,15):
        box("Feed bed",0,0,.14,8.9,1.52,.61,IRON)
        for s in [-1,1]:rod("Feed rail",(-4.6,s*.7,.58),(3.95,s*.7,.58),.14,PATCH)
        tank("Drifter piston",-1.85,0,.89,3.65,.69)
        rod("Horizontal drill steel",(-.4,0,.89),(4.65,0,.81),.22,IRON)
        for j in range(21):
            a=j*.74;b=(j+1)*.74
            rod("Auger flight",(-.1+j*.184,.37*cos(a),.87+.37*sin(a)),(-.1+(j+1)*.184,.37*cos(b),.87+.37*sin(b)),.14,PATCH,6)
        box("Drive carriage",-3.8,0,.75,1.09,2.05,1.26,HULL)
    hab(-2.2,1.5,.08,2.8,1.45,.97,10)


def drums():
    truss("Load keel",(-8.5,0,.35),(8.5,0,.35),.88,.85,12)
    for i in range(5):
        x=-6.4+i*3.2
        for s in [-1,1]:
            with at(x,s*1.91,-.2,90):
                tank("Ore drum",0,0,0,2.64,1.04,HULL if (i+s)%3 else PATCH)
                box("Locking saddle",-s*.98,0,.15,1.18,.78,.61,IRON)
    disk("Tow coupling",-8.33,0,.3,.55,.25,PATCH)
    arc("Tow eye",8.8,0,.12,.73,.43,.3,mat=PATCH,n=12)


def hauler():
    truss("Freight keel",(-3.5,.0,-.12),(3.4,0,-.12),2.15,.53,6)
    box("Salvage hold",-.1,0,-.17,5.15,2.6,.51,IRON)
    for x,y,l,w,h in [(-1.6,.03,1.23,2.18,1.04),(-.16,.3,1.25,1.67,.86)]:
        crate(x,y,.3,l,w,h)
    for s in [-1,1]:
        engine(-2.9,s*1.38,-.1,1.8,.53)
        rod("Guard rail",(-2.7,s*1.32,.24),(2.2,s*1.32,.24),.11,HULL,6)
    with at(1.18,-.02,.15,77):
        for j in range(3):
            yy=(j-1)*.37
            truss("Recovered girder",(-1.23+.12*j,yy,0),(1.10-.12*j,yy,.16+j*.04),.34,.25,4)
        for xx in [-.64,.64]:
            pipe("Load strap",[(xx,-.57,-.14),(xx,-.57,.10),(xx,.60,.34),(xx,.60,-.13)],.055,IRON)
    with at(-1.72,1.05,.50,67):
        tank("Derrick cable winch",0,0,0,1.22,.37,IRON)
        for x in [-.53,.53]:
            rod("Winch end shield",(x-.08,0,0),(x+.08,0,0),.49,PATCH,16)
        pipe("Winch hose",[(-.39,.22,.17),(-.77,.44,-.12),(-.88,.10,-.44)],.083,HULL)
    with at(-.15,.31,.77,-10):
        plate("Bundled salvage shield",[(-.63,-.58),(.54,-.52),(.64,.36),(.41,.58),(.25,.36),(-.17,.57),(-.69,.36)],0,.16,HULL)
        for y in [-.3,.24]:
            pipe("Shield stiffener",[(-.52,y,.16),(-.05,y,.26),(.51,y,.15)],.094,PATCH)
    wheelhouse(2.68,-.35,.02,1.77,1.55,.88,-6)
    truss("Deck derrick",(-1.9,1.29,.46),(1.3,1.95,1.2),.38,.35,4)
    rod("Derrick stay",(-2.15,.95,-.06),(-1.9,1.29,.46),.14,PATCH)
    rod("Hook line",(1.3,1.95,1.2),(1.3,1.95,.14),.045,IRON)
    arc("Load hook",1.41,1.95,.09,.21,.11,.14,44,326,PATCH,n=22)


def houseboat():
    from settlements import dome
    with at(-.17,0,-.16,-11):
        tank("Central pressure vessel",0,0,0,4.08,1.11,HULL,bands=False)
    with at(-.8,1.05,.21,38):
        hab(0,0,.10,2.8,1.55,.98)
    with at(1.1,-.65,-.28,-41):
        box("Salvaged ice locker",0,0,.01,2.28,1.82,1.62,HULL,.48)
        plate("Locker armour",[(-1.06,-.70),(.38,-.85),(1.08,-.41),(.92,.47),(-.64,.70)],.80,.18,PATCH)
    with at(1.27,1.30,.08,3):
        box("Garden pressure neck",-.14,-.10,-.08,1.55,1.52,.77,IRON,.65)
        dome(0,0,.32,.96)
    with at(-1.65,-.94,-.18,69):
        tank("Water reclamation tank",0,0,0,2.22,.55,PATCH,bands=False)
    with at(.14,-1.61,-.14,-22):
        wheelhouse(0,0,0,1.72,1.18,.77)
        rod("Bridge access tunnel",(-.24,.25,-.03),(-.48,1.22,-.06),.42,IRON,12)
    engine(-2.25,.24,-.30,1.93,.68)
    turned("Vernier thruster",Vector((-1.86,1.37,-.19)),Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)),
           [(-.43,.19),(-.63,.33),(-.60,.40),(-.32,.29),(-.14,.23),(.48,.27)],HULL,16)
    pipe("Garden water feed",[(-1.75,-1.38,.10),(-1.59,-.74,.72),(-.53,-.05,1.01),(.17,.62,.78),(.62,.91,.47)],.099,IRON)
    rod("Service airlock",(1.48,-.17,0),(2.35,.04,.11),.53,HULL,20)


def tug():
    outline=[(-1.95,-.84),(-1.37,-1.13),(.52,-.85),(.79,-.54),(.77,.65),(-.9,1.14),(-1.95,.85)]
    plate("Tug machinery hull",outline,-.47,.75,HULL)
    for s in [-1,1]:
        engine(-1.58,s*.83,.04,1.25,.43)
        with at(1.0,s*.99,-.05,s*23):
            box("Pusher shoulder",0,0,0,2.06,.59,.64,IRON)
            box("Fender shoe",.78,0,0,.59,.95,.86,HULL)
            for y in [-.26,0,.26]:box("Fender tread",1.08,y,.04,.15,.15,.58,DARK)
    wheelhouse(-.42,.08,.30,1.51,1.30,.76,-9)
    for s in [-1,1]:
        rod("Pusher ram",(.03,s*.82,.26),(1.43,s*1.21,.28),.095,PATCH)
        rod("Hydraulic sleeve",(.01,s*.82,.26),(.64,s*1.01,.27),.14,IRON)
    disk("Tow winch",.59,.07,.24,.4,.28,PATCH)


def skiff():
    with at(0,.29,0):
        outline=[(-1.42,-.42),(.62,-.42),(1.49,-.10),(1.24,.28),(.52,.45),(-1.29,.41)]
        solid("Open ore punt",[(x*.94,y*.7,-.34) for x,y in outline],[(x,y,.13) for x,y in outline],HULL)
        box("Cargo well",-.17,0,.145,1.39,.62,.06,DARK)
        for x in [-.57,-.12,.34]:box("Well slat",x,0,.19,.09,.63,.07,PATCH)
        wheelhouse(.88,.0,.13,.66,.66,.36)
    for x in [-.76,.53]:rod("Outrigger crossarm",(x,.24,-.04),(x,-.77,-.05),.095,IRON)
    tank("Outrigger float",-.13,-.79,-.08,2.05,.215)
    engine(-1.08,.28,.04,.74,.30)
