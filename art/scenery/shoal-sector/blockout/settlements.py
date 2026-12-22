from geometry import *


def fuselage_home():
    rings=[(-3.25,.70,.66,-.1),(-2.7,1.2,.92,-.1),(-1.5,1.47,1.23,0),
           (.8,1.29,1.12,.1),(2.2,.91,.85,.06),(2.95,.57,.62,0)]
    verts=[]
    for x,w,h,cz in rings:
        for j in range(32):
            a=j*TAU/32
            verts.append((x,w*cos(a),cz+h*sin(a)))
    faces=[(i*32+j,i*32+(j+1)%32,(i+1)*32+(j+1)%32,(i+1)*32+j) for i in range(5) for j in range(32)]
    faces.extend([tuple(reversed(range(32))),tuple(range(160,192))])
    body=mesh("Cut-down courier fuselage",verts,faces,HULL)
    for p in body.data.polygons:p.use_smooth=len(p.vertices)==4
    for flank in [-1,1]:
        plate("Clipped wing root",[(-1.8,flank*.95),(.49,flank*1.05),(-.7,flank*2.02),(-1.61,flank*1.83)],-.26,.35,PATCH)
    wheelhouse(.83,0,.79,2.24,1.72,.77,0)
    rod("Aft docking collar",(-3.39,0,-.07),(-3.05,0,-.07),.86,IRON,20)
    for j in range(3):
        x=-2.18+j*.56
        disk("Rooflight bezel",x,.10,1.10,.235,.13,IRON)
        disk("Rooflight",x,.10,1.2,.176,.085,LIGHT)
    pipe("External water line",[(-2.85,-.83,-.02),(-2.35,-1.15,.53),(-1.4,-1.30,.62),(.5,-1.17,.55),(1.55,-.92,.27)],.12,PATCH)


def stacked_home():
    with at(0,0,-.17,9):tank("Lower pressure can",0,0,0,4.55,1.11)
    with at(.48,.52,1.06,-24):
        tank("Upper sleeping can",0,0,0,3.85,.87,PATCH)
        for x in [-1.12,-.45,.22,.89]:
            box("Raised window socket",x,-.43,.69,.52,.47,.20,IRON)
            box("Upper bunk window",x,-.44,.79,.36,.32,.12,LIGHT)
    with at(-1.12,-.73,.20,16):
        box("Airlock vestibule",0,0,0,1.52,1.51,1.37,HULL,.48)
        disk("Escape hatch",0,0,.66,.48,.17,PATCH)
    pipe("Waste return",[(-1.8,.75,.40),(-1.2,1.34,.83),(.7,1.34,1.32),(1.92,.43,1.20)],.15,IRON)


def turbine_home():
    disk("Scrapped compressor case",0,0,-.52,1.71,1.16,IRON,32)
    arc("Duct rim",0,0,.58,1.69,1.20,.36,mat=HULL)
    for j in range(8):
        a=j*45
        arc("Armour segment",0,0,.79,1.75,1.33,.29,a+2,a+39,PATCH if j%3==0 else HULL)
        with at(angle=a):
            box("Cooling lug",1.53,0,.15,.68,.27,.72,IRON)
    disk("Circular cabin skylight",0,0,.65,1.24,.12,LIGHT)
    for y in [-.47,.47]:
        rod("Glazing rib",(-1.14,y,.81),(1.14,y,.81),.091,IRON,6)
    with at(1.58,-.28,-.12,-12):
        tank("Docking sleeve",0,0,0,2.02,.65,HULL)
    box("Buried pump housing",-.8,-1.2,-.18,1.44,1.22,.97,PATCH)


def lantern_rock():
    # A horseshoe of basalt surrounds open space; only bridges and balconies span the cleft.
    def section(t):
        a=radians(t)
        inner=7.6+1.32*sin(a*3+.55)+.84*cos(a*5)
        outer=16.6+2.25*sin(3*a-.6)+1.4*cos(7*a)
        shelf=1.66*sin(2*a+.4)+1.12*cos(3*a)
        return inner,outer,shelf
    def ledge(t,r,z):
        a=radians(t)
        return (1.16*r*cos(a),.92*r*sin(a),z)
    verts=[]
    for j in range(45):
        t=4+j*337/44
        ri,ro,z=section(t)
        for r,h in [(ri+.5,z-4.6),(ri-.14,z-.9),(ri+1.3,z-.12),(ri+3.35,z+.30),
                    (ro-3.4,z+2.7),(ro-1.8,z+3.5),(ro,z+1.0),(ro-.3,z-2.7),(ro-3.6,z-6.2),(ri+3,z-6.3)]:
            verts.append(ledge(t,r,h))
    faces=[(i*10+j,i*10+(j+1)%10,(i+1)*10+(j+1)%10,(i+1)*10+j) for i in range(44) for j in range(10)]
    faces.extend([tuple(range(10)),tuple(reversed(range(440,450)))])
    fractured_rock("Hollow basalt ridge",verts,faces,1.85)
    dwellings=[(17,stacked_home,-20,.94),(52,hab,23,.90),(88,fuselage_home,-8,1.12),
               (121,turbine_home,36,1.02),(154,stacked_home,-12,1.16),(190,hab,28,1),
               (223,fuselage_home,5,.96),(269,turbine_home,8,1.06),(305,stacked_home,-28,1.02)]
    for t,make,turn,size in dwellings:
        ri,ro,z=section(t)
        x,y,_=ledge(t,ri+1.85,z)
        with at(x,y,z+.18,t+90+turn,size):
            if make==hab:hab(0,0,-.09,4.9,2.85,1.68)
            else:make()
        if t in [52,121,190,269]:
            x,y,_=ledge(t,ro-2,z)
            outcrop(x,y,z+1.5,7.4,4.7,5,t+95,25)
    for t in [52,154,223]:
        ri,ro,z=section(t)
        x,y,_=ledge(t,ri+3.9,z)
        outcrop(x,y,z+1.09,4.0,2.65,2.12,t+83,31)
    decks=[]
    for t,l,w in [(185,4.2,3.2),(221,4.6,2.8),(261,4.0,3.4),(307,3.7,2.7)]:
        ri,_,z=section(t)
        x,y,_=ledge(t,ri-.8,z)
        level=z-.38
        with at(x,y,level,t+90):
            box("Cliff balcony",0,0,0,l,w,.48,HULL,.37)
            for dx in [-l*.33,l*.33]:
                rod("Balcony knee",(dx,-w*.86,-1.6),(dx,w*.31,-.17),.19,IRON,6)
            box("Gathering bench",-.25,.30,.28,l*.6,.53,.43,PATCH)
        decks.append(Vector((x,y,level+.17)))
    for a,b in zip(decks,decks[1:]):
        truss("Court footbridge",a,b,.91,.46,5)
        rod("Bridge walking grate",a,b,.43,HULL,4)
    for p in [decks[0],decks[-1]]:
        rod("Lantern mast",p,p+Vector((0,0,2.35)),.15,HULL)
    a,b=decks[0],decks[-1]
    path=[a.lerp(b,j/8)+Vector((0,0,2.35-.6*sin(pi*j/8))) for j in range(9)]
    pipe("Hollow light cable",path,.085,IRON)
    for p in path[1:-1]:disk("Court lamp",p.x,p.y,p.z-.30,.22,.38,LIGHT)
    p=decks[-1]
    truss("Arrival boom",p,(17,-6,p.z-.6),1.27,.8,8)


def meeting_hall():
    # The surviving shell curves up from two separate hold floors to broken sheer strakes.
    frames=[(-12.2,4.3),(-9.5,5.5),(-6.4,5.8),(-3.4,5.9),(-.25,5.8),(2.8,5.55),
            (5.8,5.3),(8.8,4.9),(11.65,4.45),(14.2,3.75)]
    def rib(x,w,s,f):
        a=f*1.68
        return Vector((x+.48*f*f,s*w*sin(a),-2.48+4.3*(1-cos(a))))
    for i,(x,w) in enumerate(frames):
        for s in [-1,1]:
            cap=.68 if (i+s)%5==1 else 1.02 if (i-s)%3 else .84
            p=[rib(x,w,s,cap*j/12) for j in range(13)]
            pipe("Open hold frame",p,.24,HULL,6)
            q=[v+Vector((.36,0,.10)) for v in p]
            pipe("Frame flange",q,.15,PATCH,6)
            for j in [2,5,8,11]:rod("Frame web",p[j-1],q[j],.15,IRON,4)
            if i==len(frames)-1:continue
            xn,wn=frames[i+1]
            max_f=[.52,.98,.33,.73,.9,.38,.65][(i+s)%7]
            for j in range(2):
                level=.08 if j==0 else max_f*.49
                top=max_f*.53 if j==0 else max_f
                v=[]
                for k in range(6):
                    u=k/5
                    tear=[0,.07,-.11,.06,-.14,.01][(k+i)%6] if j else .015
                    for h in range(4):
                        f=level+(top-level+tear)*h/3
                        v.append(rib(x+(xn-x)*u,w+(wn-w)*u,s,f)+Vector((0,s*.24,-.04)))
                shell_grid("Torn outer strake",v,6,4,.19,HULL if (i+j)%3 else PATCH)
    for s in [-1,1]:
        truss("Cargo hull longeron",(-13,s*2.35,-1.78),(14,s*2.35,-1.78),.58,.65,16)
        for start,stop in [(0,3),(4,7),(7,9)]:
            pipe("Severed service main",[rib(x,w,s,.48)+Vector((0,s*.31,.10)) for x,w in frames[start:stop+1]],.24,IRON)
    for x,z in [(-11.6,-1.22),(-.45,-1.60),(12.5,-1.01)]:
        box("Pressure bulkhead",x,0,z,.52,8.15,2.25,IRON,.3)
        for y in [-3.32,-1.7,.1,2,3.55]:
            box("Bulkhead knee",x+.3,y,z+.34,.52,.29,2.64,HULL)
    with at(-6.1,.1,-1.49,-3):
        box("Aft hold sole",0,0,-.25,10.35,6.67,.52,IRON)
        plate("Salvaged music stage",[(-4.65,-2.98),(-1.3,-3.01),(.22,-1.38),(.08,2.7),(-4.55,2.91)],0,.61,PATCH)
        for x in [-3.86,-2.54,-1.16]:
            box("Stage floor section",x,-.1,.65,1.18,4.82,.15,HULL)
        for y in [-2.24,2.12]:
            box("Speaker stack",-3.86,y,1.31,1.03,.97,1.43,IRON)
            disk("Monitor driver",-3.86,y,2.01,.36,.14,HULL)
        for j in range(3):box("Audience bench",1.26+j*.98,.20,.35+j*.15,.58,4.5-j*.72,.58+j*.31,HULL)
    with at(6.20,-.32,-1.85,3):
        box("Forward hold sole",0,0,-.29,11.5,6.85,.6,IRON)
        for j in range(5):
            with at(-4+j*1.85,(-1)**j*.13,0,(-1)**j*3):
                box("Reclaimed court panel",0,0,.10,1.82,4.9-(j%2)*.5,.22,HULL if j in [0,2,3] else PATCH,.28)
        for y in [-2.7,2.72]:
            pipe("Salvage game rebound rail",[(-4.65,y,.36),(-1.6,y*1.07,.42),(1.35,y*.84,.42),(4.35,y*.92,.36)],.18,IRON)
        for y in [-1.55,.3,1.78]:
            with at(4.10,y,.19):
                arc("Upright catching pocket",0,0,.08,.56,.34,.49,-75,195,PATCH,25)
    for x,y,l,r in [(-13.15,-2.60,5.7,1.43),(-14.0,.67,4.7,1.10),(-12.32,3.07,3.85,.85)]:
        box("Drive thrust block",x+1.17,y,-.61,2.38,2.08,1.93,IRON)
        engine(x,y,-.71,l,r)
    with at(14,1.77,-.85,15):
        tank("Surviving bow pressure cell",0,0,0,5.4,1.91)
        wheelhouse(.40,.10,1.18,3.0,2.35,1.05,-7)
    for j in range(4):
        x,w=frames[5+j]
        root=rib(x,w,-1,.60)
        truss("Sheared roof spar",root,root+Vector((.5+j*.13,-2.8+j*.29,.42-j*.25)),.36,.46,3)


def hab_a():
    basalt("Narrow basalt splinter",[(-6,-1.2),(-4.5,-2.5),(-2,-2),(1,-2.4),(4.4,-1.7),(6,0),(3.7,1),(1.6,2.5),(-1.3,2.2),(-4.2,2.9)],0,3.8)
    outcrop(-2.2,1.55,-.63,5.7,2.8,3.25,9,25)
    outcrop(3.4,-.45,-.55,3.4,2.6,2.75,-23,-19)
    outcrop(-3.8,-.85,-.26,3.9,2.7,3.3,51,-20)
    with at(-.45,-.1,-.21,13):fuselage_home()
    with at(1.6,-1.45,-.13,13):
        tank("Water barrel",0,0,.36,2.3,.47)
    truss("Porch",(-3.1,-.4,.1),(-5.6,-1.2,.1),.8,.35,3)


def hab_b():
    basalt("Basalt horn",[(-6,-3.5),(-3.8,-6.1),(.1,-5.8),(2,-3),(2,0),(4.8,1.8),(5.1,4.7),(1.9,5.6),(-1,3.8),(-3.8,3),(-4,0)],0,5)
    basalt("Horn tip",[(1.8,1.9),(4.3,1.5),(6.4,3.5),(7,6.5),(4.8,7),(2.4,5.2)],-.45,3.3)
    outcrop(-3.5,-3.6,-.65,5,3.1,3.7,-38,30)
    outcrop(3.8,4.7,-.62,4.8,2.8,3.6,-25,29)
    outcrop(-1.0,-3.52,-.35,4.8,2.15,3.8,28,18)
    with at(-2.45,-1.82,-.24,72):stacked_home()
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
    outcrop(5.8,-.9,-.35,3.9,2.4,3.3,72,-33)
    with at(4.15,0,-.13,-47,1.15):turbine_home()
    rail("Crossing rail",[(-2.8,1.47,.55),(2.7,1.47,.55)],.35)


def dome(x,y,z,r):
    disk("Greenhouse curb",x,y,z-.38,r*1.06,.53,IRON)
    sides=32 if r>1 else 24
    bands=8 if r>1 else 6
    def glazing(a,t):
        return (x+r*cos(a)*cos(t),y+r*cos(a)*sin(t),z+.12+r*.82*sin(a))
    verts=[glazing(k*pi/(2*bands),j*TAU/sides) for k in range(bands) for j in range(sides)]
    top=len(verts)
    verts.append(glazing(pi/2,0))
    faces=[(k*sides+j,k*sides+(j+1)%sides,(k+1)*sides+(j+1)%sides,(k+1)*sides+j)
           for k in range(bands-1) for j in range(sides)]
    faces.extend(((bands-1)*sides+j,(bands-1)*sides+(j+1)%sides,top) for j in range(sides))
    glass=mesh("Vaulted greenhouse glazing",verts,faces,PATCH)
    for p in glass.data.polygons:p.use_smooth=True
    ribs=6 if r>1 else 4
    for j in range(ribs):
        pipe("Dome mullion",[glazing(k*pi/(2*bands),j*TAU/ribs) for k in range(bands+1)],max(.044,r*.039),IRON,6)
    for k in ([2,5] if r>1 else [4]):
        pipe("Glazing hoop",[glazing(k*pi/16,j*TAU/sides) for j in range(sides)],max(.042,r*.029),IRON,6,True)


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
