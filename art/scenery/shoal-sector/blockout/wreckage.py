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
        rod("Roller sleeve",a.lerp(b,.18),a.lerp(b,.82),.315,IRON,16)
        for side,p in enumerate([a,b]):
            disk("Chain pin head",p.x,p.y,p.z-.18,.32,.4,HULL,10)
            arc("Chain thrust washer",p.x,p.y,p.z+.20,.325,.190,.105,mat=PATCH,n=20)
            if i:
                q=sides[i-1][side]
                axis=p-q
                dxy=Vector((axis.x,axis.y,0))
                length=dxy.length
                with at(q.x,q.y,q.z,atan2(axis.y,axis.x)*180/pi):
                    outline=[]
                    for k in range(11):
                        a=pi/2+k*pi/10
                        outline.append((.37*cos(a),.37*sin(a)))
                    outline.extend([(length*.35,-.21),(length*.67,-.22)])
                    for k in range(11):
                        a=-pi/2+k*pi/10
                        outline.append((length+.37*cos(a),.37*sin(a)))
                    outline.extend([(length*.67,.22),(length*.35,.21)])
                    z=.02 if i%2 else -.19
                    low=[(x,y,z+axis.z*x/length) for x,y in outline]
                    solid("Forged chain cheek",low,[(x,y,h+.22) for x,y,h in low],HULL if i%2 else IRON)
                d=(p-q).normalized(); inner=Vector((-d.y,d.x,0))
                rod("Chain side strap",q+inner*.18,p+inner*.18,.105,PATCH,6)
    with at(8.88,.14,-.04,81):
        box("Ferry carriage",0,0,.03,2.6,3.25,.45,HULL)
        crate(.05,.15,.75,1.82,2.21,.99)
    tail=points[-1]
    with at(tail.x-.87,tail.y+.65,tail.z-.27,16):
        arc("Broken return sprocket",0,0,0,1.37,.88,.42,31,313,HULL,42)
        for j in range(7):
            with at(angle=44+j*39):
                box("Idler tooth",1.34,0,.21,.32,.27,.48,PATCH)
                if j%2==0:box("Idler spoke",.56,0,.2,1.08,.19,.32,IRON)
        disk("Return axle",0,0,-.19,.37,.86,PATCH)
        box("Axle bracket",.46,-.42,-.09,1.68,.42,.38,HULL)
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
    truss("Broken dorsal keel",(-11.9,0,-1.12),(11.7,0,-.92),1.45,1.18,13)
    def frame(j,s,f):
        x=-10.4+j*2.52
        width=2.6+2.2*sin((j+.8)*pi/10)
        a=f*(1.8+.23*sin(j*1.49+s))
        return Vector((x+.48*f+f*f*.57*sin(j*1.23+s),s*width*sin(a),-1.2+width*.83*(1-cos(a))))
    for i in range(9):
        for s in [-1,1]:
            end=.68 if (i,s) in [(2,1),(5,-1),(7,1)] else 1.02
            top=[frame(i,s,end*j/15) for j in range(16)]
            bottom=[p+Vector((-.38,-s*.12,-.24)) for p in top]
            pipe("Rolled frame flange",top,.21,HULL,8)
            pipe("Inner frame flange",bottom,.14,IRON,8)
            for k in range(1,15,2):
                rod("Frame knee",top[k-1],bottom[k+1],.14,PATCH,5)
            if i in [0,1,6,7] or (i,s)==(3,1):
                def skin(u,v):
                    p=frame(i,s,v).lerp(frame(i+1,s,v),u)
                    p.y+=s*.20
                    p.z-=.12
                    return p
                for j in range(2):
                    u=.03 if j==0 else .50
                    def torn(t,h):
                        stop=.73+.18*sin(17*t+i) if i in [1,7] else .81
                        return skin(t,.28+(stop-.28)*h)
                    curved_skin("Rolled wreck armour",torn,u,u+.485,0,1,5,8,PATCH if i==1 and j else HULL,.15)
    for s in [-1,1]:
        for f in [.27,.66]:
            pipe("Buckled longitudinal",[frame(j,s,f) for j in range(9)],.18,IRON,8)
    with at(-8.1,.15,-.44,-6):
        tank("Split service accumulator",0,0,0,5.38,.89)
    for y in [-.74,.78]:
        pipe("Severed hydraulic main",[(-11.8,y,-.38),(-9.2,y,.12),(-6.4,y,-.19),(-3.7,y*.8,-.37),(-2.6,y*1.53,.36)],.23,PATCH,10)
    for j in range(4):
        x=5.1+j*1.18
        arc("Broken pressure tunnel",x,0,-1.33,1.04,.70,.26,24,282,HULL,n=26)


def cheek_fragment():
    # Camber across a severed hull cheek, with a joggle where the surviving plates overlap.
    def point(u,v):
        x=-1.23+2.35*u+.18*v
        y=-.57+v*(1.15+.21*sin(3.7*u))+.17*sin(3.1*u)
        z=.37*(1-(2*v-1)**2)+.20*sin(3.2*u)-.18*u
        x+=u**5*(.12*sin(v*21)+.07*sin(v*41))
        y+=.10*(1-v)**4*sin(17*u)
        return Vector((x,y,z))
    for a,b in [(0,.59),(.57,1)]:
        def face(u,v):
            p=point(u,v)
            if a:p.z+=.095
            return p
        curved_skin("Torn cheek plating",face,a,b,0,1,8,12,HULL if a==0 else PATCH,.12)
    for u in [.14,.54,.89]:
        p=[point(u,k/16)+Vector((0,0,-.08)) for k in range(17)]
        pipe("Rolled inner rib",p,.12,IRON,8)
        pipe("Broken rib return",[p[-2],p[-1],p[-1]+Vector((.03,.19,-.21))],.1,HULL,8)
    p=point(.27,.48)
    arc("Salvaged inspection lip",p.x,p.y,p.z-.05,.34,.21,.17,15,313,PATCH,n=32)


def sleeve_fragment():
    def shell(u,v):
        a=-.39+2.02*v
        r=1.65+.14*sin(u*pi)
        bend=-1.06+1.70*u
        offset=r*sin(a)-.57
        end=u**5*(.26*sin(v*19)+.19*cos(v*39))+.13*v
        return Vector(((2.35+offset)*sin(bend)+end*cos(bend),
                       (2.35+offset)*cos(bend)-1.65-end*sin(bend),
                       -.92+r*cos(a)+.17*sin(4*u)))
    for j in range(3):
        def torn(u,v):
            p=shell(u,v+.075*v**4*sin(15*u+3))
            p.z+=.09*(j%2)
            return p
        curved_skin("Curved duct skin",torn,j/3-.008 if j else 0,(j+1)/3,0,1,7,14,HULL if j!=1 else PATCH,.16)
    for u in [.04,.47,.80]:
        path=[shell(u,k/16)+Vector((0,0,.11)) for k in range(17)]
        pipe("Hoop stiffener",path,.15,IRON,8)
    for v in [.08,.73]:
        p=shell(.8,v)
        pipe("Torn longeron",[p,shell(1,v),shell(1,v)+Vector((.40,-.09,-.32))],.11,HULL,8)


def fragments(index):
    if index==0:cheek_fragment()
    if index==1:sleeve_fragment()
    if index==2:
        arc("Blown pressure flange",0,0,-.36,3.05,2.21,.65,14,247,HULL,24)
        for i in range(6):
            arc("Flange reinforcement",0,0,.27,3.11,2.55,.2,16+36*i,45+36*i,PATCH if i%2 else IRON,4)
        for a in [17,58,103,151,199,243]:
            with at(angle=a):rod("Sheared bulkhead rib",(2.74,0,-.1),(1.51,.12,-.45),.17,IRON,6)
        arc("Inner seal carrier",0,0,.0,2.27,2.07,.34,19,226,IRON,n=40)
        for a in [42,96,168,217]:
            with at(angle=a):
                disk("Severed hinge ear",2.58,0,.23,.32,.38,HULL,20)
                disk("Broken hinge pin",2.58,0,.59,.18,.15,IRON,16)
    if index==3:
        def skin(u,v):
            angle=-.21+v*1.59
            r=2.58+.19*sin(pi*u)
            tear=u**7*(.39*sin(17*v)+.28*cos(35*v))
            return Vector((-3.74+7.21*u+tear, r*sin(angle)-.85, -.64+r*(cos(angle)-.56)+.29*sin(4*u)))
        for i in range(4):
            for j in range(2):
                def patch(u,v):
                    p=skin(u,v)
                    p.z+=.10*((i+j)%2)
                    return p
                curved_skin("Warped shoulder plate",patch,i*.25-.012,(i+1)*.25,j*.50,(j+1)*.5+.025,7,8,HULL if (i+j)%3 else PATCH,.20)
        for u in [.04,.32,.59,.88]:
            path=[skin(u,j/14)+Vector((0,0,-.10)) for j in range(15)]
            pipe("Sheared box frame",path,.22,IRON,8)
            pipe("Frame flange",[p+Vector((.23,0,-.08)) for p in path],.13,PATCH,8)
        for j in range(4):
            v=.10+j*.24
            p=skin(.87,v);q=skin(1,v)
            pipe("Exposed longitudinal",[p,q,q+Vector((.38+j*.12,.06,-.19)),q+Vector((.65+j*.16,.13,-.41))],.145,HULL,8)
        p=skin(.38,.22)
        with at(*p):
            arc("Damaged access coaming",0,0,.032,.83,.55,.22,12,333,IRON,36)
            arc("Bent hatch rim",0,0,.20,.76,.58,.13,45,266,PATCH,30)
            disk("Access well",0,0,-.042,.60,.12,DARK)


def tanks():
    for x,y,z,l,r in [(-.6,-1.08,0,7.4,1.15),(.65,1.03,.32,6.6,1.0),(-.38,.18,1.34,5.5,.86)]:
        tank("Recovered pressure vessel",x,y,z,l,r)
        rod("Shutoff valve",(x+l*.49,y,z),(x+l*.56,y,z),r*.32,PATCH)
    for y,dx in [(-1.08,2.82),(1.03,3.67)]:
        pipe("Pressure manifold branch",[(dx,y,.11),(dx+.65,y,.19),(dx+.92,y,.44),(dx+.92,.19,.61)],.18,HULL,10)
    for x in [2.64,3.11]:
        rod("Manifold collector",(x,.17,.52),(x+.55,.17,.52),.32,IRON,16)
    with at(2.92,.18,.64):
        disk("Regulator body",0,0,-.12,.45,.50,PATCH)
        arc("Isolation handwheel",0,0,.49,.44,.29,.12,mat=IRON,n=30)
        disk("Valve stem",0,0,.33,.13,.30,HULL)
        rod("Handwheel spoke",(-.36,0,.55),(.36,0,.55),.076,HULL,6)
    for x,y,z,l,r in [(-.6,-1.08,0,7.4,1.15),(.65,1.03,.32,6.6,1.0),(-.38,.18,1.34,5.5,.86)]:
        with at(x+l*.38,y,z):
            for s in [-1,1]:
                pipe("Valve crash guard",[(0,s*r*.88,.12),(.42,s*r*.80,.39),(.92,s*r*.55,.48),(1.03,s*r*.14,.45)],.11,HULL,8)
            rod("Valve guard cross tie",(1.03,-r*.18,.45),(1.03,r*.18,.45),.11,HULL,8)
    for x,y,z in [(-2.75,-1.06,.91),(-1.39,1.04,1.19)]:
        disk("Inspection standpipe",x,y,z,.27,.44,IRON,20)
        arc("Inspection flange",x,y,z+.31,.36,.19,.15,mat=HULL,n=24)
        rod("Blind cover handle",(x-.17,y,z+.48),(x+.17,y,z+.48),.10,PATCH,8)
    for x in [-1.9,1.36]:
        pipe("Bundle strap",[(x,-2.08,.42),(x,-1.39,1.27),(x,-.40,2.04),(x,.58,2.13),(x,1.85,.91),(x,1.91,-.12),(x,.72,-.67),(x,-1.12,-1.08),(x,-2.06,-.45)],.13,IRON,6,True)
