from sector_work import *
from sector_industry import remove_parts
from mathutils.bvhtree import BVHTree


def conduit_end(p,q,r,mat=HULL):
    """A severed pipe has a wall, an open bore and a surviving collar at its sound end."""
    a,b=Vector(p),Vector(q);axis=(b-a).normalized()
    u=axis.cross(Z if abs(axis.z)<.95 else Y).normalized();v=axis.cross(u)
    l=(b-a).length
    turned("Sheared pipe and exposed bore",a,axis,u,v,[(0,r*.93),(.07*l,r),(l*.85,r),(l,r*.96),(l,r*.70),(l*.61,r*.70)],mat,18)
    cylinder("Pipe socket",a-axis*.04,a+axis*min(.14,l*.2),r*1.23,IRON,16)


def cut_wires(p,direction,count,span):
    p,d=Vector(p),Vector(direction).normalized()
    side=Z.cross(d).normalized()
    for j in range(count):
        a=p+side*(j-(count-1)*.5)*.067
        line("Broken cable tail",[a,a+d*span*.36,a+d*span*.66+side*(j-1)*.055-Z*.073,
             a+d*(span*(.71+.12*j))+side*(j-1)*.106-Z*(.18+.06*(j%2))],.014 if j%2 else .022,IRON if j%2 else PATCH)


def skin(name,points,rows,cols,thick,mat):
    from geometry import shell_grid
    shell_grid(name,points,rows,cols,thick,mat)


def ferry():
    remove_parts(('Freight case','Raised case band','Broken pendant'))
    bed=bpy.data.objects['Torn winch bed']
    high=max(v.co.z for v in bed.data.vertices);low=min(v.co.z for v in bed.data.vertices)
    for v in bed.data.vertices:
        if v.co.z<low+.17:v.co.z=high-.24+(v.co.z-low)*.4
    bed.data.update()
    for x,y in [(-6.8,3.32),(-7.52,5.44),(-5.94,5.91)]:
        beam("Winch bed stand-off",(x,y,-.61),(x,y,.38),.17,.22,IRON)
    for y in [2.56,4.95]:
        girder("Torn second deck stringer",(-9.62,y,-.52),(-5.67,y+.48,-.44),.28,.43)
    p=[(-8.96,2.42,-.47),(-6.42,2.73,-.40),(-5.76,4.91,-.37),(-7.36,5.52,-.48),(-8.87,4.88,-.51)]
    solid("Winch deck remnant",p,[(a,b,c+.14) for a,b,c in p],HULL,False)
    with at(10.09,-.87,.235,80):freight_case(0,0,.275)
    for x in [9.63,10.59]:beam("Carriage case skid",(x,-1.72,.225),(x,.12,.225),.10,.10,IRON)
    hatch(-7.65,1.90,.387)
    stairs_or_door(-6.68,3.02,-.48,.38)
    line("Gear oil return",[(-7.86,3.93,1.29),(-7.35,3.52,.75),(-6.53,3.07,.54),(-6.00,3.47,.55)],.072,PATCH)
    conduit_end((-8.41,4.10,-.40),(-10.18,3.66,-.63),.17)
    cut_wires((-8.80,5.0,-.42),(-1,.31,.08),3,1.39)
    for x in [-8.85,-6.16]:
        fishplate("Deck edge repair",x,5.84,.41,.79,.37,.056,PATCH)


def berth():
    remove_parts(('Wheelhouse sill','Angled glazed bridge','Bridge mullion','Bridge roof','Bridge ventilator','Reclaimed drive bell','Jacket collar','Bell cooling loop'))
    # The old pressure bottle is a sealed emergency launch. Its umbilical and split shell stay.
    with at(2.31,.13,-1.23,-3):
        hull("Escape launch dorsal spine",[(-1.74,.43,.16),(-1.36,.65,.21),(.76,.62,.21),(1.64,.32,.16)],.80)
        for x in [-.86,.37]:
            hatch(x,-.03,1.015)
        for x in [.85,1.03]:panel("Emergency sight slit",x,.10,.996,.073,.13,.023,DARK,.005)
        for y in [-.51,.51]:
            nozzle(-1.72,y,.02,.23,.64)
            beam("Launch skid",(-1.91,y,-.75),(1.46,y,-.75),.16,.18,IRON)
        line("Cabin exterior oxygen feed",[(-1.82,-.42,.36),(-1.58,-.64,.62),(.65,-.68,.59),(1.20,-.45,.58)],.042,PATCH)
    for s in [-1,1]:
        ribs=sorted([o for o in bpy.context.scene.objects if o.name.startswith('Berth cradle rib') and s*o.location.y>0],key=lambda o:o.location.x)
        pts=[]
        for o in ribs:
            vs=[o.matrix_world@v.co for v in o.data.vertices]
            p=min(vs,key=lambda v:v.z)
            pts.append(p+Z*.11)
        for a,b in zip(pts,pts[1:]):
            girder("Cradle inner deck edge",a,b,.24,.28)
        p=pts[2]
        panel("Release manifold cover",p.x,p.y,p.z+.03,.82,.42,.21,HULL)
        hatch(p.x+.12,p.y,p.z+.143)
        p=pts[-1]
        conduit_end(p,p+Vector((.96,s*.21,-.23)),.13)
        cut_wires(p+Vector((-.28,0,0)),(1,s*.2,-.23),3,.82)
    with at(-6.12,-1.01,-1.73):service_bay(0,0,0,1.40,.46)
    stairs_or_door(-5.64,-.93,-2.31,-1.48)


def hulk():
    # The keel, deck stringers and half frames survive at different lengths.
    for y in [-.48,.48]:girder("Box keel",(-12.34,y,-1.26),(12.46,y,-1.05),.28,.43)
    for x in [-11.6,-8.7,-5.9,-3.1,-.16,2.7,5.55,8.42,10.81]:
        beam("Keel diaphragm",(x,-.59,-1.22),(x,.59,-1.22),.21,.38,IRON)
    frames=[]
    for j,x in enumerate([-10.96,-8.31,-5.68,-3.0,-.34,2.36,5.06,7.74,10.43]):
        w=2.38+1.59*sin(pi*(j+.6)/9.3)
        pair=[]
        for s in [-1,1]:
            stop=.61 if (j,s) in [(3,1),(5,-1)] else (.83 if j in [1,8] else 1)
            path=[]
            for k in range(12):
                t=k/11*stop;a=t*1.91
                path.append(Vector((x+.24*t,s*w*sin(a),-1.18+w*.71*(1-cos(a)))))
            for dx in [-.146,.146]:
                line("Rolled rib flange",[p+X*dx for p in path],.087,HULL)
            pts=[]
            for p in path:pts.extend([p-X*.146,p+X*.146])
            skin("Transverse frame web",pts,len(path),2,.062,IRON)
            pair.append(path)
        frames.append(pair)
    for side in range(2):
        s=(-1,1)[side]
        for j in range(8):
            p,q=frames[j][side],frames[j+1][side]
            girder("Buckled deck shelf",p[5],q[5],.14,.2)
            if (j,side) in [(0,0),(1,0),(1,1),(6,1),(7,1),(7,0)]:
                points=[]
                for k in range(3,10):
                    for u in [0,.48,1]:
                        v=p[k].lerp(q[k],u)+Vector((0,s*.11,-.04))
                        if k==9:v.z+=.23*sin(j+u*9);v.x+=.31*cos(j+u*12)
                        points.append(v)
                skin("Ruptured hull strake",points,7,3,.14,PATCH if j==1 else HULL)
    for x in [-8.30,7.70]:
        girder("Deck transverse",(x,-2.56,-.36),(x,2.57,-.36),.16,.27)
        for y in [-1.90,1.86]:
            panel("Deck plate remnant",x+.79,y,-.20,1.85,1.19,.14,HULL,.10)
            beam("Underdeck hanger",(x+.61,y,-.26),(x+.61,y*.24,-1.13),.098,.13,IRON)
    for y in [-1.79,1.79]:
        panel("Pressure bulkhead wing",-9.1,y,.12,.18,2.19,1.49,HULL)
        for yy in [-.75,0,.75]:beam("Bulkhead hat section",(-9.0,y+yy,-.57),(-9.0,y+yy,.84),.077,.083,IRON)
    panel("Header over torn door",-9.1,0,.80,.21,2.03,.24,IRON)
    stairs_or_door(-8.91,1.28,-.55,.83)
    hatch(8.25,1.82,-.111)
    for s in [-1,1]:
        line("Engine-room supply trunk",[(-10.5,s*.72,-1.0),(-8.21,s*.72,-.73),(-6.02,s*.72,-.73),(-4.81,s*.92,-.40)],.11,IRON)
        conduit_end((-5.30,s*.80,-.56),(-4.24,s*1.10,-.24),.139,PATCH)
        cut_wires((8.88,s*1.88,-.19),(1,s*.23,-.16),3,.84)


def door_fragment():
    # An L-shaped jamb still carries the two hinge blocks and part of the sill.
    outline=[(-1.18,-.64),(.98,-.64),(1.23,-.48),(.97,-.39),(1.09,-.23),(-.62,-.21),(-.60,.54),(-.76,.72),(-.82,.54),(-1.16,.68)]
    p=[(x,y,.09*y+.05*x) for x,y in outline]
    solid("Fractured pressure jamb",p,[(x,y,z+.107) for x,y,z in p],HULL,False)
    for y in [-.13,.29]:
        panel("Surviving hinge leaf",-.85,y,.111,.26,.22,.09,PATCH)
        cylinder("Sheared hinge barrel",(-.70,y-.14,.16),(-.70,y+.14,.16),.071,IRON,12)
    beam("Sill stiffener",(-1.13,-.51,-.09),(1.12,-.48,-.02),.079,.15,IRON)
    cut_wires((.83,-.51,-.02),(1,.19,-.22),2,.44)


def chase():
    def face(x,t):
        a=-.26+t*1.3
        return Vector((x,1.42*sin(a)-.36,1.42*cos(a)-.99))
    for j,(x0,x1,end) in enumerate([(-2.05,-.84,1.0),(-.88,.41,.91),(.37,1.56,.57)]):
        pts=[]
        for k in range(9):
            t=end*k/8
            for u in [0,.51,1]:
                p=face(x0+(x1-x0)*u,t)
                p.z+=j*.042
                if j==2:p.x+=u*.20*sin(21*t)
                pts.append(p)
        skin("Curved cable-chase cover",pts,9,3,.12,HULL if j!=1 else PATCH)
    for x in [-1.75,-.50,.73]:line("Hat rib",[face(x,j/13)-Z*.065 for j in range(14)],.093,IRON)
    for y in [-.55,-.12]:
        line("Chase pipe",[(-1.91,y,.24),(-1.47,y,.30),(.21,y,.27),(1.43,y,.32)],.082,IRON)
        conduit_end((1.22,y,.30),(2.17,y+.08,.22),.094)
    cut_wires((1.22,.01,.31),(1,.14,-.13),4,.84)
    hatch(-1.35,-.24,.43)


def flange():
    count=32;verts=[]
    for mode in range(4):
        for j in range(count):
            a=TAU*j/count
            scale=min(2.90/max(.001,abs(cos(a))),2.02/max(.001,abs(sin(a))))
            outer=scale*(1+.052*sin(7*a)-.09*cos(11*a))
            r=outer if mode in [0,1] else .76
            x=r*cos(a)+.24;y=r*sin(a)
            z=.17*x-.08*y+(.13 if mode in [1,2] else -.09)
            verts.append((x,y,z))
    faces=[(k*count+j,k*count+(j+1)%count,((k+1)%4)*count+(j+1)%count,((k+1)%4)*count+j) for k in range(4) for j in range(count)]
    mesh("Sheared bulkhead with pipe penetration",verts,faces,HULL)
    for y in [-1.26,1.26]:
        girder("Bulkhead stiffener",(-2.42,y,-.46-y*.08),(2.91,y,.49-y*.08),.15,.26,IRON)
    for x in [-1.55,1.75]:
        p=(x,-.58,.17*x+.22)
        panel("Mounting foot",*p,.54,.39,.15,PATCH)
    conduit_end((2.12,-1.26,.36),(3.29,-1.19,.24),.16)
    cut_wires((-2.12,1.26,-.35),(-1,.32,-.38),3,.66)
    hatch(-.94,-.53,.059)


def deck_corner():
    p=[(-4.09,-1.64,-.34),(2.73,-1.51,-.12),(3.55,-.92,-.02),(2.94,-.64,-.02),(3.65,-.34,.03),(2.54,-.10,.01),(2.68,.95,.20),(.31,1.13,.18),(.23,2.16,.25),(-4.03,2.08,-.16)]
    solid("Torn accommodation deck",p,[(x,y,z+.15) for x,y,z in p],HULL,False)
    for y in [-1.18,.62]:
        girder("Deck bearer",(-4.16,y,-.36),(4.38 if y<0 else 3.55,y+.08,-.09),.18,.36,IRON)
    for x in [-3.34,-1.17,1.06,2.04]:
        beam("Deck floor beam",(x,-1.52,-.23),(x,1.02,.04),.16,.21,HULL)
    p=[(-3.92,1.64,-.17),(.18,1.70,.20),(.16,1.70,1.10),(-.38,1.69,1.04),(-.63,1.70,1.46),(-2.01,1.67,1.33),(-2.37,1.66,1.74),(-3.91,1.64,1.56)]
    solid("Ragged cabin bulkhead",p,[(x,y+.12,z) for x,y,z in p],PATCH,False)
    for x in [-3.57,-2.49,-1.41,-.39]:
        beam("Wall stiffener",(x,1.61,.01),(x,1.60,1.23),.09,.10,IRON)
    stairs_or_door(-3.64,1.45,-.09,1.30)
    hatch(-1.09,.06,.14)
    line("Wash water return",[(-3.72,1.48,.49),(-1.69,1.49,.51),(.18,1.49,.55),(.52,1.07,.46),(1.51,1.03,.41)],.076,IRON)
    conduit_end((1.27,1.03,.42),(2.17,1.05,.33),.082,PATCH)
    cut_wires((2.29,-1.12,-.12),(1,-.19,-.28),4,1.58)


def tank_cluster():
    vessels=[(-.42,-.81,.09,6.68,.66),(.20,.62,.12,6.11,.56),(.30,-.10,1.00,4.75,.44)]
    for j,(x,y,z,l,r) in enumerate(vessels):
        pressure_shell("Scavenged pressure tank",x,y,z,l,r,HULL if j!=1 else PATCH,28)
        for xx in [-1.72,1.40]:
            band("Tank keeper",xx,y,z,r,.094)
            panel("Saddle block",xx,y,z-r*.81,.24,r*1.52,.23,IRON)
        conduit_end((x+l*.49,y,z),(x+l*.55,y,z),r*.27)
    for x in [-1.72,1.4]:
        girder("Manifold cradle",(x,-1.59,-.55),(x,1.29,-.55),.16,.28,IRON)
        for s in [-1,1]:beam("Upper saddle stay",(x,s*1.08,-.52),(x,s*.25,.58),.11,.13,HULL)
    for x,y,z,l,r in vessels:
        line("Supply branch",[(x+l*.53,y,z),(3.87,y,z),(3.95,y,.47),(3.95,.13,.47)],.071,IRON)
    conduit_end((3.78,.13,.47),(4.71,.14,.44),.12,PATCH)
    for xx in [-.54,.64]:
        hatch(xx,-.10,1.44)
    with at(-3.54,-.82,.09):cylinder("Closed valve bonnet",(-.42,0,0),(.1,0,0),.14,IRON,16)
    line("Retained instrument tubing",[(-3.65,-.82,.11),(-3.26,-1.19,.23),(-1.66,-1.30,.40)],.030,PATCH)


WRECKS={18:ferry,19:berth,20:hulk,21:door_fragment,22:chase,23:flange,24:deck_corner,25:tank_cluster}
