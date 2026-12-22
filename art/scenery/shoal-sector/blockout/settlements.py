from geometry import *


def lantern_rock():
    basalt("Basalt with sheltered lee", [(-21,-2),(-18,-9),(-11,-13),(-3,-12),(1,-9),(6,-10),(13,-7),(18,-4),(21,1),(17,7),(13,9),(7,12),(3,11),(-1,14),(-9,12),(-14,13),(-19,8)],0,9)
    for stone in [(-14,6,-1.0,13,7,8,56,17),(-14,-5,-1.6,12,8,7,-55,38),(-5,11,-1.3,11,6,7,3,22),(7,9,-1.3,11.8,6.5,7,-24,-25),(15,-.5,-1.9,10,6,6,64,25),(2,-9,-1.5,13,6,5,12,-12),(-10,-8,-1.8,7,5,6,51,13),(-18,1,-1.7,8,6,5.2,88,37)]:
        outcrop(*stone)
    # The family's court occupies the low shoulder between the two inhabited ridges.
    plate("Sunken court apron",[(-9,-5),(0,-6),(8,-4),(8,1),(3,5),(-7,4),(-10,1)],.35,.38,IRON)
    for i in range(6):
        box("Salvaged court deck",-6.4+i*2.45,-.1,.81,2.36,5.6,.16,HULL)
    for x,y,l,w,h,ang in [(-12,2,8,3.6,2.6,76),(-10,7,6.8,3.3,2.3,28),(-4,8,5.4,3.3,2.4,12),(2.5,8.1,6.3,3.2,2.1,-8),(8.8,6,5.8,3.5,2.4,-30),(12,2,6.3,3.5,2.2,74),(-6,-7.1,6,3,2.1,13),(1,-7.1,6.8,3,2,7)]:
        with at(x,y,.24,ang):
            box("Hull footing",0,0,-.24,l*1.02,w*.88,1.5,IRON)
            if x in [-12,2.5,1]:
                tank("Converted tanker cabin",0,0,.60,l,w*.49)
                wheelhouse(-.2,0,1.50,l*.58,w*.73,h*.7)
                for k in [-.27,.27]:
                    disk("Air intake",l*k,0,1.68,w*.15,.27,PATCH)
            elif x in [-10,8.8]:
                wheelhouse(0,0,.65,l,w,h)
            else:hab(0,0,.55,l,w,h)
            box("Threshold balcony",0,-w*.53,.27,l*.57,.66,.31,PATCH)
    for path in [[(-10,-1.7,.86),(-7,-2,.86)],[(-3,3,.87),(-3,6.8,.87)],[(4.2,-3,.87),(4.2,-6.5,.64)]]:
        truss("Court access",*path,.87,.48,3)
    for x in [-4,0,4]:
        box("Court table",x,1,1.18,1.6,.62,.64,PATCH)
        for y in [.4,1.63]: box("Family bench",x,y,1.03,1.8,.30,.29,HULL)
    for x in [-7.5,7.5]:
        rod("Festival mast",(x,-2,.8),(x,-2,3.1),.12,PATCH)
    path=[(x,-2,2.5+.6*(x/7.5)**2) for x in [-7.5,-5,-2.5,0,2.5,5,7.5]]
    pipe("Court light cable",path,.065,IRON)
    for x,y,z in path[1:-1]: disk("Court lantern",x,y,z-.32,.17,.34,LIGHT)
    truss("Arrival gangway",(8,-2,1),(20,-5,.3),1.55,.9,8)
    rail("Arrival rail",[(8,-1.25,1),(20,-4.25,.3)])
    for x,y,angle in [(-15,-5,24),(13,5,-38),(-2,10,-5)]:
        with at(x,y,0,angle):
            tank("Water cistern",0,0,.6,4.3,1.05)


def meeting_hall():
    outline=[(-16,-4.4),(-13,-6.6),(8,-6.2),(13,-4.7),(17,-1.9),(16.6,2.7),(11,5.5),(-10,6.3),(-15.5,4.7)]
    solid("Stripped hauler bilge",[(x*.94,y*.62,-2.65) for x,y in outline],[(x,y,-.35) for x,y in outline],IRON)
    plate("Hold deck",outline,-.36,.28,HULL)
    for side in [-1,1]:
        for i in range(6):
            x=-12+i*4.15
            with at(x,side*(5.1-.18*max(i-3,0)),0,-side*(3 if i>3 else -1)):
                box("Hold coaming",0,0,.32,4,1.1,1.15,HULL)
                box("Coaming cap",-.2,0,.94,3.3,1.14,.13,PATCH if i%2 else IRON)
                for k in [-1.4,1.4]:
                    rod("Exposed hull knee",(k,side*.65,-.45),(k,-side*.55,1),.16,IRON,6)
    box("Reclaimed game floor",-1,-.3,.025,11.2,6.3,.23,IRON)
    for y in [-2.95,2.35]: box("Court sideline",-1,y,.155,10.2,.12,.035,PATCH)
    for x in [-6.04,-1,4.04]: box("Court line",x,-.3,.155,.12,5.3,.035,PATCH)
    arc("Centre circle",-1,-.3,.15,1.07,.94,.04,mat=PATCH)
    for x in [-5.95,3.95]:
        arc("Goal crease",x,-.3,.15,1.6,1.48,.04,-90 if x<0 else 90,90 if x<0 else 270,PATCH)
    box("Music stage",-11.1,0,.43,4.5,7.1,1.1,PATCH)
    for i in range(3): box("Stage step",-8.45+i*.37,0,.33-i*.12,.44,4, .63-i*.21,HULL)
    for y in [-2.9,2.9]:
        box("Stage speaker",-12.5,y,1.45,1.15,.88,1.5,IRON)
        rod("Awning upright",(-13.4,y,-.1),(-13.4,y,3.55),.16,IRON)
    solid("Stage half canopy",[(-14,-3.5,3.54),(-10,-3.5,2.98),(-10,3.5,2.98),(-14,3.5,3.54)],[(-14,-3.5,3.68),(-10,-3.5,3.12),(-10,3.5,3.12),(-14,3.5,3.68)],HULL)
    for i in range(3):
        box("Spectator terrace",6.4+i*1.14,0,i*.26,1.23,6.7-i*.38,.55+i*.5,HULL)
        box("Timber bench",6.54+i*1.14,0,.34+i*.51,.53,6.3-i*.38,.14,PATCH)
    wheelhouse(12.4,.1,.12,5,4.1,2.0,4)
    for s in [-1,1]:
        engine(-14,s*3.3,-.91,5.6,1.01)
        for j in range(5):
            x=-10+j*4.2
            plate("Deck patch",[(x,s*3.98),(x+2.6,s*3.95),(x+2.5,s*4.54),(x+.23,s*4.6)],-.065,.10,PATCH if j%3 else IRON)
        pipe("Bow wear rail",[(9,s*5,-.49),(12,s*4.3,-.51),(16,s*2,-.49)],.16,PATCH)
    for j in range(5):
        x=-13.66+j*.72
        box("Canopy batten",x,0,3.67-(x+14)*.14,.10,6.99,.09,IRON)


def hab_a():
    basalt("Narrow basalt splinter",[(-6,-1.2),(-4.5,-2.5),(-2,-2),(1,-2.4),(4.4,-1.7),(6,0),(3.7,1),(1.6,2.5),(-1.3,2.2),(-4.2,2.9)],0,3.8)
    outcrop(-2.2,1.55,-.63,5.7,2.8,3.25,9,25)
    outcrop(3.4,-.45,-.55,3.4,2.6,2.75,-23,-19)
    hab(-.45,0,.12,6.1,2.45,1.32,13)
    with at(1.6,-1.45,-.13,13):
        tank("Water barrel",0,0,.36,2.3,.47)
    truss("Porch",(-3.1,-.4,.1),(-5.6,-1.2,.1),.8,.35,3)


def hab_b():
    basalt("Basalt horn",[(-6,-3.5),(-3.8,-6.1),(.1,-5.8),(2,-3),(2,0),(4.8,1.8),(5.1,4.7),(1.9,5.6),(-1,3.8),(-3.8,3),(-4,0)],0,5)
    basalt("Horn tip",[(1.8,1.9),(4.3,1.5),(6.4,3.5),(7,6.5),(4.8,7),(2.4,5.2)],-.45,3.3)
    outcrop(-3.5,-3.6,-.65,5,3.1,3.7,-38,30)
    outcrop(3.8,4.7,-.62,4.8,2.8,3.6,-25,29)
    hab(-2.4,-2,.27,5.4,2.6,1.55,65)
    wheelhouse(2.75,3.25,.22,3.7,2.05,1.23,-32)
    truss("Covered footbridge",(-1.6,-.4,.86),(2.4,2.7,.86),.92,.5,5)
    rail("Bridge rail",[(-1.88,-.02,.86),(2.12,3.08,.86)],.29,.035)


def hab_c():
    basalt("Basalt western spur",[(-7,-4),(-4,-5.3),(-1.7,-3.4),(-1,.5),(-2.7,3.1),(-4.7,5.3),(-6,4.1),(-7.8,.5)],0,4.4)
    basalt("Basalt eastern spur",[(.6,-3),(3.5,-4.4),(6,-3),(7.4,-.3),(6.5,2.1),(4.4,3.4),(2.1,3.1),(1.2,1)],-.35,3.8)
    truss("Ravine crossing",(-4,.8,.45),(4,.8,.45),1.45,.84,6)
    box("Crossing deck",.2,.8,.52,6.9,1.32,.19,PATCH)
    outcrop(-5.9,.65,-.80,5.6,3,4.1,98,24)
    outcrop(5.45,1,-.60,5,2.4,3.3,67,37)
    hab(-4.7,-1,.2,3.8,2.30,1.4,77)
    wheelhouse(-4.6,2.5,.12,2.9,2.15,1.4,43)
    hab(4.4,.0,0,4.65,2.75,1.48,-54)
    rail("Crossing rail",[(-2.8,1.47,.55),(2.7,1.47,.55)],.35)


def dome(x,y,z,r):
    disk("Greenhouse curb",x,y,z-.38,r*1.06,.53,IRON)
    verts=[];faces=[]
    for k in range(5):
        a=k*pi/10
        for i in range(12):
            t=TAU*i/12
            verts.append((x+r*cos(a)*cos(t),y+r*cos(a)*sin(t),z+.12+r*.74*sin(a)))
    for k in range(4):
        for i in range(12):
            a=k*12+i;b=k*12+(i+1)%12
            faces.extend([(a,b,b+12),(a,b+12,a+12)])
    verts.append((x,y,z+.12+r*.74))
    faces += [(48+i,48+(i+1)%12,60) for i in range(12)]
    mesh("Faceted greenhouse glazing",verts,faces,PATCH)
    for i in range(0,12,2):
        pipe("Dome mullion",[verts[k*12+i] for k in range(5)]+[verts[-1]],r*.028,IRON,5)
    for k in [1,3]:pipe("Glazing bar",verts[k*12:k*12+12],r*.026,IRON,5,True)


def grow_terrace():
    basalt("Terraced shelf",[(-6.7,-2.4),(-5,-4.8),(-1.7,-5.2),(1,-4.3),(4.2,-4.4),(6.7,-2),(5.7,.5),(4.1,2),(3.4,4.3),(.3,5),(-2.1,3.9),(-4.8,3.5),(-6.1,1)],0,3.6)
    outcrop(-4.9,-.4,-.6,5,2.7,3.0,75,29)
    outcrop(.3,3.7,-.33,5.7,2.7,3.3,-8,31)
    outcrop(4.8,-.8,-.83,4.2,2.8,2.9,60,-20)
    for x,y,z,r in [(-3.4,.7,.41,2.05),(.0,2,.79,1.79),(3.15,1.65,1.03,1.26)]:
        disk("Stepped greenhouse sill",x,y,-.42,r*1.06,z+.46,HULL)
        dome(x,y,z,r)
    for i in range(3):
        x=-3.5+i*3.25
        with at(x,-2.22,.10+i*.10,5):
            box("Planting trough",0,0,-.14,2.94,2.08,.92,IRON)
            for j in range(5):
                box("Hydroponic row",0,-.77+j*.38,.35,2.62,.21,.21,PATCH)
    pipe("Water header",[(-4.8,-.9,.41),(-1,-.8,.44),(3,-.4,.62),(4,.7,.83)],.12,HULL)


def play_yard():
    arc("Engine containment ring",0,0,-.55,3.9,3.0,.92,mat=IRON)
    for i in range(10):
        arc("Salvaged engine jacket",0,0,.06,4,3.22,.44,i*36+1,i*36+34,PATCH if i%3==1 else HULL,5)
        a=i*TAU/10
        rod("Net anchor",(3.58*cos(a),3.58*sin(a),.32),(2.79*cos(a),2.79*sin(a),.93),.1,IRON)
    for z,r in [(.86,2.81),(-.22,2.62)]:
        pipe("Play net rim",[(r*cos(TAU*i/24),r*sin(TAU*i/24),z) for i in range(24)],.065,PATCH,8,True)
    for i in range(28):
        a=TAU*i/28
        for s in [-1,1]:
            b=a+s*.47
            rod("Woven safety net",(2.61*cos(a),2.61*sin(a),-.22),(2.81*cos(b),2.81*sin(b),.86),.037,PATCH,5)
    for i in range(-5,6):
        v=i*.46
        reach=(2.62**2-v*v)**.5
        for path in [[(-reach,v,-.22),(0,v,-.49),(reach,v,-.22)],[(v,-reach,-.22),(v,0,-.49),(v,reach,-.22)]]:
            pipe("Suspended play net",path,.036,HULL,5)
    arc("Game hoop",.15,0,-.46,.53,.43,.1,mat=PATCH)
    box("Boarding step",3.72,0,-.05,1.1,1.45,.4,HULL)
