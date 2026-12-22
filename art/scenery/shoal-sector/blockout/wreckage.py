from geometry import *


def curved_skin(name,point,u0,u1,v0,v1,rows,cols,mat,thickness=.09):
    verts=[]
    for du in range(rows+1):
        u=u0+(u1-u0)*du/rows
        for dv in range(cols+1):
            v=v0+(v1-v0)*dv/cols
            verts.append(Vector(point(u,v)))
    count=len(verts)
    verts += [p-Vector((0,0,thickness)) for p in verts]
    faces=[]
    for i in range(rows):
        for j in range(cols):
            a=i*(cols+1)+j;b=a+cols+1
            faces.extend([(a,b,b+1,a+1),(a+count,a+1+count,b+1+count,b+count)])
    border=list(range(cols+1))+[i*(cols+1)+cols for i in range(1,rows+1)]
    border+=list(range(rows*(cols+1)+cols-1,rows*(cols+1)-1,-1))
    border+=[i*(cols+1) for i in reversed(range(1,rows))]
    for a,b in zip(border,border[1:]+border[:1]):faces.append((a,a+count,b+count,b))
    return mesh(name,verts,faces,mat)


def ribbon():
    # The foil bends around a broad empty loop and rolls over near its torn end.
    knots=[(8,5,.7),(4,5,.2),(-1.5,6.1,-.5),(-7.3,5.1,-1),(-10.6,1.1,-.45),(-9.9,-3.1,.3),(-6.1,-5.5,.95),(-1.6,-5.7,.85),(2.5,-5.3,1.15),(6.3,-5.1,2.28),(9.0,-5.4,1.15),(9.4,-5.6,-.9),(6.2,-6.4,-1.73),(2.4,-7.2,-1.35)]
    pts=list(map(Vector,knots))
    def center(t):
        t=max(0,min(len(pts)-1.000001,t))
        i=int(t);f=t-i
        p,a,b,q=[pts[min(max(j,0),len(pts)-1)] for j in [i-1,i,i+1,i+2]]
        return .5*((2*a)+(-p+b)*f+(2*p-5*a+4*b-q)*f*f+(-p+3*a-3*b+q)*f*f*f)
    def foil(t,v):
        p=center(t)
        d=center(t+.012)-center(t-.012)
        side=Vector((-d.y,d.x,0)).normalized()
        if t>9.4:
            # At the curl the two hems continue around the roller without changing sides.
            f=min(1,(t-9.4)/.65)
            side=side.lerp(Vector((0,1,0)),f).normalized()
        twist=.16+.52*sin(t*.64)
        return p+v*(1.83*side+Vector((0,0,twist)))+Vector((0,0,.2*v*v))
    for k in range(13):
        for j in range(3):
            v=-1+j*2/3
            end=k+1 if k<12 else 12.71+[.26,0,.18][j]
            curved_skin("Heat rejection foil",foil,k,end,v,v+2/3,5,2,HULL if (k+j)%8 else PATCH,.11)
    for v in [-1,-.34,.34,1]:
        pipe("Rolled foil seam",[foil(i*.1,v) for i in range(130)],.11 if abs(v)==1 else .047,IRON,6)
    for t in [.83,1.94,3.08,4.35,5.74,7.25,8.78,10.03,11.83]:
        pipe("Folded transverse foil joint",[foil(t,v/6)+Vector((0,0,.03)) for v in range(-6,7)],.034,IRON,5)
    for i in range(7):
        v=-1+i/3
        p=foil(12.71,v)
        rod("Ripped conductor",p,p+Vector((-rng.uniform(.5,2.3),rng.uniform(-.23,.23),rng.uniform(-.35,.2))),.09,PATCH,6,.035)
    with at(8.45,5,.4,90):
        tank("Spool core",0,0,0,5.25,2.05,IRON)
        for x in [-2.68,2.68]:
            rod("Reel cheek",(x-.18,0,0),(x+.18,0,0),2.46,HULL,20)
            rod("Reel bearing",(x-.31,0,0),(x+.31,0,0),1.02,PATCH,14)
        for i in range(4):
            def hood(u,v):
                a=radians(25+v*128)
                return (u,(2.68+.1*sin(u))*cos(a),(2.68+.1*sin(u))*sin(a))
            curved_skin("Curved spool casing",hood,-2.63+i*1.34,-1.35+i*1.34,0,1,2,7,PATCH if i%3==1 else HULL)
        for x in [-2.96,2.96]:
            for i in range(8):
                a=(i+.2)*TAU/8
                rod("Reel bearing web",(x,cos(a)*.57,sin(a)*.57),(x,cos(a)*1.83,sin(a)*1.83),.11,IRON,5)
            rod("Axle cover",(x-.12,0,0),(x+.12,0,0),.49,PATCH,12)
        for i in range(5):
            xx=-2.25+i*1.04
            p=[(xx,1.22,2.54),(xx+.97,1.24,2.49),(xx+.87,1.99,1.91),(xx+.93,2.67,1.33),(xx+.58,2.38,1.45),(xx+.34,2.77,1.14),(xx+.15,2.12,1.68),(xx-.02,2.29,1.49)]
            solid("Torn access shroud",p,[(a,b,c+.12) for a,b,c in p],PATCH if i%3==0 else HULL)
        for x in [-2.35,2.35]:truss("Reel mount",(x,-2.7,-1.08),(x,2,-1.08),.58,.74,4)


def wheel(x,y,z,r):
    arc("Sprocket rim",x,y,z,r,r*.73,.42,mat=HULL,n=28)
    for i in range(12):
        a=i*30
        with at(x,y,z,a):
            box("Drive tooth",r,0,.18,r*.2,r*.21,.43,PATCH)
            if i%2==0:box("Wheel spoke",r*.49,0,.15,r*.74,r*.13,.31,IRON)
    disk("Sprocket hub",x,y,z-.15,r*.29,.91,PATCH,16)


def ferry():
    plate("Torn winch bed",[(-11,4),(-8.6,3.5),(-10.3,2.45),(-8.6,2.2),(-11.3,.4),(-6.6,1.1),(-3.1,2.55),(-2.9,6.8),(-6.8,7.5),(-11.4,8.6),(-9.1,6.25),(-11.2,6.8)],-.9,1.26,HULL)
    for i in range(3):
        truss("Sheared lift girder",(-5.4,3.4+i*1.15,-.34),(-11.5+i*.55,2.0+i*2.3,-.64),.48,.85,4)
    for i,(x,y,a,l) in enumerate([(-8.8,6.4,12,4.6),(-8.05,2.65,-16,4.2),(-6.8,6.8,-5,3.1)]):
        with at(x,y,.34,a):
            p=[(-l*.52,-.48),(-l*.18,-.61),(l*.45,-.55),(l*.48,.41),(-l*.32,.63),(-l*.28,.28),(-l*.62,.22),(-l*.39,-.07)]
            plate("Ripped casing panel",p,0,.13,PATCH if i==1 else HULL)
            for xx in [-.7,.58]:disk("Panel fastener",xx,-.33,.13,.10,.09,IRON,8)
    wheel(-4.75,4.65,.43,2.55)
    arc("Gear guard",-4.75,4.65,.87,2.88,2.66,.38,108,256,PATCH,14)
    for a in [127,192,246]:
        with at(-4.75,4.65,.34,a):box("Guard bracket",2.69,0,.25,.71,.24,.52,IRON)
    with at(-7.7,4.55,.75,90):tank("Reduction motor",0,0,0,3.9,.74)
    points=[(-4.8,6.74,.62),(-2,7.12,.62),(.75,6.84,.52),(3.53,6.12,.46),(6.28,4.67,.23),(8.31,2.65,-.04),(9.02,.08,-.31),(8.68,-2.5,-.43),(7.02,-4.43,-.37),(4.41,-5.56,-.12),(1.43,-5.47,.16),(-.98,-4.46,.48)]
    points=list(map(Vector,points))
    sides=[]
    for i,p in enumerate(points):
        d=points[min(i+1,len(points)-1)]-points[max(0,i-1)]
        offset=Vector((-d.y,d.x,0)).normalized()*.76
        sides.append([p-offset,p+offset])
    for i,(a,b) in enumerate(sides):
        rod("Chain hinge pin",a,b,.21,PATCH)
        for side,p in enumerate([a,b]):
            disk("Chain pin head",p.x,p.y,p.z-.18,.32,.4,HULL,10)
            if i:
                q=sides[i-1][side]
                rod("Articulated chain plate",q,p,.285,IRON if i%2 else HULL,6)
                d=(p-q).normalized(); inner=Vector((-d.y,d.x,0))
                rod("Chain side strap",q+inner*.18,p+inner*.18,.105,PATCH,6)
    with at(8.88,.14,-.04,81):
        box("Ferry carriage",0,0,.03,2.6,3.25,.45,HULL)
        crate(.05,.15,.75,1.82,2.21,.99)
    for dx in [-.72,.72]:
        p=points[-1]+Vector((0,dx,0))
        rod("Broken pendant",p,p+Vector((-.62,.32,.27)),.12,HULL)


def berth():
    with at(-6.7,0,-.1):
        tank("Ram cylinder",0,0,0,5.2,.92,IRON)
        rod("Launch piston",(-4.35,0,0),(4.2,0,0),.48,PATCH,12)
        for x in [-2.25,-1.8,1.45]:rod("Ram collar",(x,0,0),(x+.25,0,0),1.09,HULL,14)
    for s in [-1,1]:
        def shell(u,v):
            bulge=.38+.73*sin(pi*u)**.65
            y=s*(.48+2.2*sin(pi*u*.86)+2.5*u+4.0*v*bulge)
            x=-7.1+15.4*u-1.3*v+1.0*sin(pi*u)
            z=-.70+v*v*(2.7+1.3*bulge)+.7*sin(pi*u)-.3*u
            return Vector((x,y,z))
        for i in range(7):
            u=i/7
            pipe("Berth cradle rib",[shell(u,v/8) for v in range(9)],.18,IRON,6)
        for j in [0,.5,1]:
            pipe("Curved shell stringer",[shell(u/24,j) for u in range(25)],.16,HULL,6)
        for i in range(5):
            for j in range(3):
                a=i*.2+.006;b=(i+1)*.2-.003
                v=j/3+.006; w=(j+1)/3
                if i==4:b-=.045*(j if s<0 else 2-j)
                def skin(u,v):
                    p=shell(u,v)
                    p.z+=.11
                    if u>.79:
                        p.x+=(.4+.42*sin(51*v+9*i))*((u-.79)/.21)
                    return p
                curved_skin("Peeled pressure skin",skin,a,b,v,w,4,4,HULL if (i+j)%4 else PATCH)
        for i in range(4):
            u=.18+i*.19
            p=shell(u,.22)
            q=shell(u+.10,.23)
            rod("Empty berth clamp",p+Vector((0,0,.17)),q+Vector((0,0,.23)),.25,IRON,6)
        for i in range(6):
            u0=i/6+.003;u1=(i+1)/6-.003
            def outer(u,v):
                p=shell(u,.67+v*.33)
                p.z+=.18+.08*sin(7*pi*u)
                p.y+=s*.09
                if v>.5:p.y+=s*.40*sin(83*u+2*i)*(v-.5)*2
                return p
            curved_skin("Shredded upper armour",outer,u0,u1,0,1,7,3,PATCH if i in [0,3] else HULL,.27)
        for i in range(3):
            a=.21+i*.19
            p=shell(a,.24);q=shell(a+.13,.50)
            rod("Release piston",p+Vector((0,0,.19)),q+Vector((0,0,.17)),.13,PATCH,8)
        rod("Clamshell hinge",(-7.4,0,-.4),shell(.1,.38),.47,HULL)
    with at(1.1,.13,.08,-3):
        tank("Single lifeboat",0,0,.20,4.5,.95,HULL)
        wheelhouse(.4,0,.73,2.25,1.34,.73)
        for y in [-.51,.51]:engine(-1.81,y,.17,1.02,.31)
    pipe("Lifeboat umbilical",[(-4.1,0,.0),(-3.4,-.74,-.18),(-2.5,-1.01,-.21),(-1.7,-.58,-.12),(-.9,-.22,.09)],.13,PATCH)


def hulk():
    truss("Broken dorsal keel",(-11.9,0,-.68),(11.7,0,-.63),1.17,.88,12)
    for i in range(9):
        x=-10.4+i*2.52
        w=2.12+2.37*sin((i+.8)*pi/10)
        for s in [-1,1]:
            tip=w*(.72 if (i,s) in [(2,1),(4,-1),(7,1)] else 1)
            damage=.47*sin(i*2.3+s)
            path=[(x,0,-.56),(x+.1,s*w*.51,-.19),(x+.30+damage,s*tip,.87),(x+.65+damage,s*(tip-.48+damage),1.96+damage)]
            pipe("Bent transverse frame",path,.24 if i%3 else .31,HULL,6)
            if i in [0,1,6,7]:
                p=[(x,s*w*.44,-.26),(x+2.42,s*w*.43,-.27),(x+2.59,s*(tip-.18),.66),(x+.25,s*tip,.83)]
                solid("Remaining hull strake",p,[(a,b,c+.14) for a,b,c in p],PATCH if i==1 else HULL)
    for s in [-1,1]:
        pipe("Buckled longitudinal",[(x,s*(2.0+1.2*sin((x+11)*pi/24)),.4) for x in [-10,-7,-4,-1,2,5,8,10]],.12,IRON)


def fragments(index):
    if index==0:
        outline=[(-1.2,-.55),(-.58,-.67),(.23,-.43),(.76,-.55),(.51,-.13),(1.22,.31),(.28,.30),(.09,.58),(-.83,.54)]
        plate("Ragged hatch corner",outline,-.13,.22,HULL)
        with at(-.43,.0,.085,14):box("Raised hatch rim",0,0,0,.91,.66,.12,PATCH)
        rod("Torn stiffener",(-1.16,-.38,-.11),(1.05,.18,-.2),.09,IRON,5)
    if index==1:
        for s in [-1,1]:
            truss("Splayed spar",(-1.42,0,-.19),(1.82,s*1.35,.19),.4,.37,4)
        plate("Fork root plating",[(-2,-.67),(-.52,-.59),(.31,-.47),(-.38,.0),(.45,.66),(-.83,.53),(-1.8,.75)],-.23,.41,HULL)
        box("Root doubler",-1.3,.0,.22,.64,1.02,.09,PATCH)
    if index==2:
        arc("Blown pressure flange",0,0,-.36,3.05,2.21,.65,14,247,HULL,24)
        for i in range(6):
            arc("Flange reinforcement",0,0,.27,3.11,2.55,.2,16+36*i,45+36*i,PATCH if i%2 else IRON,4)
        for a in [17,58,103,151,199,243]:
            with at(angle=a):rod("Sheared bulkhead rib",(2.74,0,-.1),(1.51,.12,-.45),.17,IRON,6)
    if index==3:
        for i,w in enumerate([2.9,3.4,3.58,3.2]):
            x=-3.83+i*1.95
            p=[(x,-w*.52,-.3+i*.13),(x+1.87,-w*.42,-.22+i*.13),(x+1.87,w*.47,.37+i*.13),(x,w*.5,.26+i*.13)]
            solid("Buckled shell plate",p,[(a,b,c+.15) for a,b,c in p],HULL if i%3 else PATCH)
            rod("Plate frame",p[0],p[-1],.12,IRON,5)
        for y in [-.81,.69]:
            pipe("Backing stringer",[(-3.7,y,-.31),(-1.6,y,-.17),(.25,y,-.02),(2.2,y,.11),(3.9,y,.29)],.22,IRON,6)
        rod("Fractured transverse rib",(2.68,-1.45,-.11),(2.68,1.18,.48),.21,IRON,6)
        for i in range(5):
            y=-1.33+i*.56
            rod("Peeled stringer",(2.6,y,.17+.21*y),(3.85+rng.random(),y+.23,.31+.4*y),.15,HULL,5,.055)
        box("Service hatch",-.91,.45,.45,1.17,.78,.3,IRON)


def tanks():
    for x,y,z,l,r in [(-.6,-1.08,0,7.4,1.15),(.65,1.03,.32,6.6,1.0),(-.38,.18,1.34,5.5,.86)]:
        tank("Recovered pressure vessel",x,y,z,l,r)
        rod("Shutoff valve",(x+l*.49,y,z),(x+l*.56,y,z),r*.32,PATCH)
    for x in [-1.9,1.36]:
        pipe("Bundle strap",[(x,-2.08,.42),(x,-1.39,1.27),(x,-.40,2.04),(x,.58,2.13),(x,1.85,.91),(x,1.91,-.12),(x,.72,-.67),(x,-1.12,-1.08),(x,-2.06,-.45)],.13,IRON,6,True)
