"""Working dimensions are game units. Module doors face -X and the skid rests at Z=0."""
from math import cos, sin, pi, ceil
from mathutils import Vector
from geometry import at, mesh, solid, turned, pipe, IRON, DARK, HULL, PATCH, LIGHT

TAU=2*pi
X=Vector((1,0,0))
Y=Vector((0,1,0))
Z=Vector((0,0,1))


def panel(name,x,y,z,l,w,h,mat=HULL,corner=.025,lip=.009):
    """A pressed box with a constant, narrow edge break, independent of hull size."""
    c=min(corner,l*.18,w*.18)
    e=min(lip,h*.21,c*.55)
    def loop(a,b,height):
        return [(x+i,y+j,z+height) for i,j in [(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]]
    a,b=l/2,w/2
    if min(l,w)<.10 or (h<.03 and c<.013):
        footprint=[(x-a,y-b),(x+a,y-b),(x+a,y+b),(x-a,y+b)]
        return solid(name,[(i,j,z-h/2) for i,j in footprint],[(i,j,z+h/2) for i,j in footprint],mat,False)
    if min(l,w,h)<.075:
        return loft(name,[loop(a,b,-h/2),loop(a,b,h/2)],mat)
    rings=[loop(a-e,b-e,-h/2),loop(a,b,-h/2+e),loop(a,b,h/2-e),loop(a-e,b-e,h/2)]
    return loft(name,rings,mat)


def loft(name,rings,mat):
    n=len(rings[0])
    faces=[tuple(reversed(range(n)))]
    faces += [(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(rings)-1) for i in range(n)]
    faces.append(tuple(range((len(rings)-1)*n,len(rings)*n)))
    return mesh(name,sum(rings,[]),faces,mat)


def beam(name,a,b,width,depth,mat=IRON):
    a,b=Vector(a),Vector(b)
    d=(b-a).normalized()
    side=Z.cross(d).normalized() if abs(d.z)<.995 else Y
    up=d.cross(side).normalized()
    ring=[side*i*width*.5+up*j*depth*.5 for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    return solid(name,[a+p for p in ring],[b+p for p in ring],mat,False)


def cylinder(name,a,b,r,mat=IRON,n=16,r2=None):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized()
    u=axis.cross(Z if abs(axis.z)<.95 else Y).normalized()
    v=axis.cross(u)
    return turned(name,a,axis,u,v,[(0,r),((b-a).length,r if r2 is None else r2)],mat,n)


def line(name,pts,r=.016,mat=IRON):
    return pipe(name,pts,r,mat,6)


def pressure_shell(name,x,y,z,l,r,mat=HULL,n=24):
    end=min(r*.49,l*.15)
    shape=[(-l/2,r*.74),(-l/2+end*.19,r*.86),(-l/2+end*.55,r*.965),(-l/2+end,r),
           (l/2-end,r),(l/2-end*.55,r*.965),(l/2-end*.19,r*.86),(l/2,r*.74)]
    return turned(name,Vector((x,y,z)),X,Y,Z,shape,mat,n)


def band(name,x,y,z,r,w=.046,mat=IRON):
    return turned(name,Vector((x,y,z)),X,Y,Z,[(-w/2,r*.986),(-w*.32,r+.012),(w*.32,r+.012),(w/2,r*.986)],mat,24,False)


def vent(x,y,z,l,w,n=6):
    panel("Recessed air intake",x,y,z,l,w,.031,DARK)
    for j in range(n):
        xx=x-l*.42+j*l*.84/max(1,n-1)
        beam("Angled intake louvre",(xx,y-w*.40,z+.021),(xx+.015,y+w*.40,z+.032),l/(n*2.7),.016,PATCH)


def hatch(x,y,z):
    panel("Gasketed access coaming",x,y,z,.218,.208,.032,DARK)
    panel("Service hatch • 0.17 clear",x,y,z+.018,.187,.184,.023,PATCH)
    beam("Hatch pull",(x-.035,y+.047,z+.036),(x+.035,y+.047,z+.036),.012,.012,IRON)


def ports(x,y,z,direction=1,count=2):
    for i in range(count):
        a=Vector((x+i*.30,y,z))
        d=Vector((0,direction*.55,.83))
        cylinder("Welded sight-port boss",a-d*.017,a+d*.012,.034,IRON,12)
        cylinder("Pressure glazing • 0.045 clear",a+d*.012,a+d*.017,.0225,LIGHT,12)


def door(x,y,floor):
    panel("Pressure door gasket",x,y,floor+.22,.038,.242,.483,DARK,.012,.004)
    panel("Inward opening door",x-.022,y,floor+.22,.020,.20,.44,HULL,.007,.002)
    panel("Door handle",x-.036,y-.069,floor+.202,.014,.014,.057,PATCH,.002,.001)
    panel("Threshold",x-.066,y,floor-.006,.16,.29,.023,PATCH,.008,.002)
    panel("Door service light",x-.029,y,floor+.477,.041,.091,.026,IRON,.005)
    panel("Light lens",x-.052,y,floor+.476,.009,.052,.012,LIGHT,.002,.001)


def ladder(x,y,z0,z1):
    for v in [-.056,.056]:
        cylinder("Ladder stile",(x,y+v,z0),(x,y+v,z1+.065),.0065,PATCH,6)
    for j in range(max(1,int((z1-z0)/.065))+1):
        z=z0+j*.065
        beam("Ladder rung",(x,y-.056,z),(x,y+.056,z),.012,.011,PATCH)


def skid(l,w):
    for s in [-1,1]:
        beam("Mounting channel",(-l/2,s*w*.40,.055),(l/2,s*w*.40,.055),.066,.108)
    for x in [-l*.34,l*.34]:
        beam("Skid cross tie",(x,-w*.49,.10),(x,w*.49,.10),.08,.075,HULL)


def fishplate(name,x,y,z,length,width,thick,mat=PATCH,fall=0):
    a,b=length/2,width/2
    outline=[(-a,-b*.68),(-a*.78,-b),(.30*a,-b),(a,-.70*b),(a,.66*b),(.73*a,b),(-.64*a,b),(-a,.43*b)]
    base=[(x+u,y+v,z+fall*v) for u,v in outline]
    solid(name,base,[(u,v,h+thick) for u,v,h in base],mat,False)


def shell_patch(name,x,y,z,length,r,start,end,mat=PATCH,thickness=.035):
    rings=[]
    for j in range(8):
        a=(start+(end-start)*j/7)*pi/180
        half=length*(.41 if j in [0,7] else .5)
        edge=.08*length if j==6 else 0
        rings.append([(xx,y+rr*sin(a),z+rr*cos(a)) for xx,rr in
                      [(x-half,r-.008),(x+half-edge,r-.008),(x+half-edge,r+thickness),(x-half,r+thickness)]])
    loft(name,rings,mat)


def service_bay(x,y,z,l,w):
    panel("Exposed service tray",x,y,z+.022,l,w,.052,DARK,.025)
    for sign in [-1,1]:
        beam("Cover seat",(x-l*.49,y+sign*w*.46,z+.055),(x+l*.48,y+sign*w*.46,z+.055),.032,.09,HULL)
    for f in [-.37,-.02,.34]:
        beam("Exposed tray rib",(x+l*f,y-w*.44,z+.049),(x+l*f,y+w*.44,z+.049),.031,.055,PATCH)
    for f in [-.22,.12]:
        line("Service tray tubing",[(x-l*.50,y+w*f,z+.043),(x-l*.39,y+w*f,z+.088),
             (x+l*.14,y+w*f,z+.088),(x+l*.25,y+w*(f+.13),z+.088),(x+l*.46,y+w*(f+.13),z+.057)],.022,IRON if f<0 else PATCH)
    fishplate("Remaining service cover",x-l*.34,y,z+.088,l*.35,w*.98,.033,HULL)


def bunk_can(variant=0):
    delta=(0,.48,-.35,.22)[variant%4]
    l,w=3.18+delta,.82
    with at(delta/2,0,0):skid(l,w)
    pressure_shell("Six-berth pressure hull",delta/2,0,.48,l,.395,n=28)
    shell_patch("Recovered boiler cladding",-.34+variant%3*.16,0,.48,.88,.395,-82,-13,PATCH,.034)
    shell_patch("Lap over split cladding",-.62+variant%3*.16,0,.48,.28,.426,-63,-26,HULL,.020)
    if variant%3==1:
        band("Inserted barrel splice",1.28,0,.48,.397,.12,PATCH)
        service_bay(-1.12,0,.854,.56,.24)
    elif variant%3==2:
        panel("Rebuilt end services box",1.12,0,.72,.34,.50,.17,IRON)
        vent(1.11,0,.811,.23,.34,4)
    for x in [-1.13,1.13+delta]:
        band("Saddle strap",x,0,.48,.396,.058)
        panel("Saddle crosshead",x,0,.16,.21,.68,.17,IRON)
    panel("Flat airlock face",-1.54,0,.39,.13,.47,.56,HULL)
    door(-1.615,0,.12)
    ports(-.60,-.26,.777,-1)
    panel("Air handler fairing",.97,0,.84,.75,.40,.15,HULL,.035)
    vent(1.10,0,.92,.29,.26,5)
    hatch(.74,.005,.923)
    line("Return duct",[(1.28,.16,.87),(1.41,.23,.78),(1.41,.32,.65),(1.30,.38,.55)],.030)
    panel("Make-up air valve chest",.64,.268,.737,.28,.14,.14,IRON,.014)
    for i in range(3):
        x=.55+i*.089
        cylinder("Valve bonnet",(x,.265,.79),(x,.265,.842),.027,PATCH,10)
    line("Make-up air branch",[(.78,.265,.78),(.90,.265,.78),(.94,.199,.83)],.018,IRON)
    line("Condensate line",[(-1.29,.36,.52),(-1.21,.398,.53),(.92,.398,.53),(1.03,.31,.69),(1.03,.18,.83)],.014,PATCH)


def crew_box(variant=0):
    delta=(0,-.20,.40,.16)[variant%4]
    l,w,h=1.94+delta,.62,.62
    with at(delta/2,0,0):skid(l,w)
    panel("Two-berth insulated container",delta/2,0,.41,l,w,h,HULL,.012,.006)
    for x in [-.94,.94+delta]:
        for y in [-.305,.305]:
            beam("Container corner post",(x,y,.10),(x,y,.74),.034,.039,PATCH)
    for y in [-.30,.30]:
        beam("Upper side rail",(-.95,y,.728),(.95+delta,y,.728),.035,.041,IRON)
    for x in [-.74,-.54,-.34,.33,.54,.74]:
        for s in [-1,1]:
            beam("Pressed side rib",(x,s*.313,.18),(x,s*.313,.654),.019,.022,HULL)
    for s in [-1,1]:
        beam("Corner-to-corner sill",(-.96,s*.31,.11),(.96+delta,s*.31,.11),.034,.035,IRON)
    panel("Shore-services recess",.78,-.318,.38,.24,.031,.29,DARK,.008)
    for x in [.715,.815]:
        cylinder("Capped supply coupling",(x,-.33,.41),(x,-.365,.41),.025,HULL,10)
    door(-.97,0,.12)
    hatch(.63,0,.73)
    vent(.28,.09,.728,.23,.16,4)
    if variant%4!=2:panel("Roof patch",-.69+.22*(variant%3),.018,.727,.39+.07*(variant%3),.40,.014,PATCH,.009,.003)
    if variant%4 in [0,3]:fishplate("Lapped ceiling repair",-.35+.13*(variant%3),-.08,.724,.51,.36,.034,HULL if variant%2 else PATCH)
    if variant%4==1:service_bay(-.53,.04,.718,.43,.24)
    for x in [-.09,.12]:
        panel("Clerestory frame",x,-.279,.727,.088,.055,.020,IRON,.005)
        panel("Clerestory",x,-.279,.739,.048,.026,.008,LIGHT,.003)


def fuselage(variant=0):
    skid(2.66,.78)
    sections=[(-1.36,.30,.29),(-1.14,.405,.36),(-.67,.455,.39),(.53,.40,.355),(1.09,.315,.31),(1.38,.270,.27)]
    if variant%3==1:sections[-1]=(1.74,.25,.25)
    if variant%3==2:sections=sections[:-1]+[(1.16,.31,.30)]
    def section(x,b,h):
        return [(x,y*b,.46+z*h) for y,z in [(-.82,-1),(.62,-1),(1,-.54),(1,.48),(.61,.91),(-.45,1),(-1,.52),(-1,-.48)]]
    loft("Cut freighter crew section",[section(*s) for s in sections],HULL)
    door(-1.364,0,.15)
    for x in [-.93,.72]:
        lower=[(x,-.35,.095),(x+.075,-.35,.095),(x+.075,.35,.095),(x,.35,.095)]
        solid("Recovered frame saddle",lower,[(a,b,c+.23) for a,b,c in lower],IRON,False)
    panel("Former cockpit blanking plate",.61,.008,.79,.65,.37,.04,PATCH,.035,.004)
    ports(-.73,-.275,.773,-1)
    vent(.14,.12,.810,.27,.16,4)
    line("Cabin air supply",[(1.07,.22,.64),(.94,.33,.65),(-.57,.43,.65),(-.72,.37,.71)],.025)
    hatch(-.26,.01,.846)
    fishplate("Shoulder scarf plate",-.68,-.29,.754,.67,.18,.035,PATCH,.74)
    fishplate("Splice gusset",-.92,-.29,.785,.21,.14,.023,IRON,.74)
    if variant%2:service_bay(.70,.01,.811,.48,.24)


def pump(variant=0):
    l=2.36
    skid(l,.80)
    if variant%2:
        for y,r in [(-.17,.177),(.20,.145)]:
            pressure_shell("Paired surplus accumulator",-.32,y,.31,1.46,r,PATCH if y>0 else HULL,18)
            for x in [-.80,.17]:band("Accumulator saddle band",x,y,.31,r)
            line("Twin accumulator suction",[(.39,y,.31),(.45,y,.31),(.46,.03,.35)],.032,IRON)
        for x in [-.80,.17]:panel("Twin accumulator shoe",x,.01,.16,.14,.65,.18,IRON)
    else:
        pressure_shell("Water buffer tank",-.32,.025,.375,1.61,.255,n=24)
        shell_patch("Reclaimed tank jacket",-.50, .025,.375,.61,.255,-78,8,PATCH,.024)
        for x in [-.82,.20]:
            band("Tank retaining strap",x,.025,.375,.256)
            panel("Tank mounting saddle",x,.025,.185,.14,.47,.20,IRON)
    panel("Pump plinth",.84,-.03,.144,.66,.67,.16,HULL)
    cylinder("Pump motor",(.64,-.10,.33),(1.14,-.10,.33),.135,HULL,20)
    cylinder("Volute housing",(.51,-.10,.33),(.70,-.10,.33),.176,PATCH,20)
    for j in range(5):
        x=.76+j*.064
        cylinder("Motor cooling fin",(x,-.10,.33),(x+.023,-.10,.33),.145,IRON,16)
    line("Tank suction to impeller",[(.40,.03,.35),(.49,.03,.35),(.52,-.10,.33)],.052)
    line("Discharge header",[(.59,-.10,.44),(.59,-.10,.59),(.60,.30,.59),(1.17,.30,.59)],.039,PATCH)
    cylinder("Isolation valve bonnet",(.77,.30,.57),(.77,.30,.70),.048,IRON,12)
    beam("Isolation lever",(.74,.30,.70),(.91,.30,.70),.021,.021,HULL)
    panel("Motor starter",1.00,.19,.285,.26,.20,.25,PATCH)
    line("Starter conduit",[(1.03,.14,.30),(1.09,.06,.30),(1.07,.00,.35)],.014)


def radiator_pair(x,y,z,length,width,opened=False):
    for side in [-1,1]:
        offset=side*width*.26
        panel("Heat rejection cassette",x,y+offset,z,length,width*.47,.040,IRON,.015,.003)
        for j in range(4):
            xx=x-length*.375+j*length*.25
            if opened and side>0 and j in [0,1]:
                for dy in [-.13,0,.13]:
                    beam("Exposed heat pipe",(xx-length*.12,y+offset+dy,z+.036),(xx+length*.12,y+offset+dy,z+.036),.035,.040,PATCH)
                continue
            panel("Graphite radiator face",xx,y+offset,z+.027,length*.242,width*.425,.018,DARK,.007,.003)
        beam("Radiator return manifold",(x-length*.49,y+side*width*.47,z),(x+length*.49,y+side*width*.47,z),.045,.061,HULL)
    for j in [-.37,.33]:
        beam("Cooler mounting crosshead",(x+j*length,y-width*.49,z-.05),(x+j*length,y+width*.49,z-.05),.085,.094,HULL)


def reactor(variant=0):
    skid(2.70,1.06)
    panel("Shielded power unit",-.79,0,.43,1.09,.88,.65,IRON,.08,.012)
    for x in [-1.21,-.91,-.57]:
        panel("Removable shield slab",x,0,.76,.29,.80,.065,HULL,.018)
    panel("Power converter",-.05,.0,.32,.56,.87,.40,HULL)
    vent(-.03,-.04,.536,.35,.57,7)
    radiator_pair(.86,0,.41,.99,1.24,opened=bool(variant%2))
    if variant%2:
        panel("Swapped power conditioner",-.05,-.15,.59,.64,.48,.23,IRON,.035)
        vent(-.06,-.16,.72,.43,.32,5)
    for s in [-1,1]:
        line("Coolant circuit",[(-.63,s*.405,.48),(-.58,s*.505,.45),(.36,s*.505,.44),(.42,s*.585,.41)],.028,PATCH)
    hatch(-.88,.03,.805)
    fishplate("Shield seam doubler",-1.13,-.16,.798,.44,.24,.039,PATCH)
    line("External coolant bypass",[(-1.20,-.38,.71),(-1.18,-.45,.69),(-.46,-.45,.69),(-.39,-.50,.45)],.023,HULL)


def airlock(variant=0):
    skid(1.47,.76)
    panel("Lock chamber",-.16,0,.40,1.13,.68,.66,HULL,.06,.008)
    door(-.735,0,.12)
    cylinder("Docking tunnel",(.35,0,.40),(.78,0,.40),.294,IRON,24)
    band("Capture flange",.74,0,.40,.30,.063,PATCH)
    cylinder("Pressure door at docking face",(.779,0,.40),(.789,0,.40),.233,DARK,24)
    cylinder("Dock seal",(.79,0,.40),(.80,0,.40),.184,HULL,20)
    for y in [-.225,.225]:
        panel("Capture latch",.72,y,.57,.17,.074,.083,PATCH)
    for s in [-1,1]:
        line("Capture latch actuator",[(.20,s*.30,.63),(.32,s*.34,.59),(.67,s*.25,.57)],.024,IRON)
    fishplate("Replacement latch-side armour",-.32,-.16,.731,.68,.27,.029,PATCH)
    hatch(-.38,0,.755)
    panel("Equalisation pack",.10,.13,.77,.34,.26,.15,IRON)
    line("Equalisation bypass",[(.13,.22,.76),(.23,.31,.73),(.36,.31,.58),(.48,.24,.53)],.022,PATCH)


MODULES={
    'long-hab':('Long pressurised hab',bunk_can,3.23,.82,6),
    'crew-container':('Crew container',crew_box,1.94,.62,2),
    'cut-fuselage':('Cut fuselage section',fuselage,2.72,.91,4),
    'tank-pump':('Tank and pump',pump,2.36,.80,0),
    'reactor-radiator':('Reactor and radiator',reactor,2.70,1.24,0),
    'docking-node':('Airlock and docking node',airlock,1.47,.76,0),
}
