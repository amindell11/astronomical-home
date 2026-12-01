"""Aft pressure barrel torn from the capital drive, axial passage along X."""
import math
from mathutils import Vector


def build(h):
    b,kit=h["b"],h["kit"]
    R,T=h["R"],h["T"]
    box,beam,axle=h["box"],h["beam"],h["tube_axis"]

    def part(name):
        b.begin("Aft barrel | "+name)

    def polar(x,angle,r):
        a=math.radians(angle)
        # The shell follows twelve folded flats; the two shoulders flare toward the bearing seats.
        half=math.pi/12
        flat=math.cos(half)/math.cos((a+half)%(2*half)-half)
        return Vector((x,-math.sin(a)*r*flat,math.cos(a)*r*flat))

    def angles(start,end,step=5):
        n=max(1,math.ceil((end-start)/step))
        return sorted({start+(end-start)*j/n for j in range(n+1)} |
                      {15+30*j for j in range(-20,21) if start+.001<15+30*j<end-.001})

    def track(mat,x,ri,ro,half,start,end):
        clip=min(half*.28,(ro-ri)*.25,.20)
        shape=[(-half,ri+clip),(-half+clip,ri),(half-clip,ri),(half,ri+clip),
               (half,ro-clip),(half-clip,ro),(-half+clip,ro),(-half,ro-clip)]
        rings=[[polar(x+dx,a,r) for dx,r in shape] for a in angles(start,end,7)]
        b.emit(mat,*kit["loft"](rings))

    def surface(mat,pts,back):
        kit["thicken"](b,mat,pts,back,[tuple(range(len(pts)))])

    def stencil(mat,coords,r,depth=.04):
        surface(mat,[polar(x,a,r+depth) for x,a in coords],
                [polar(x,a,r+depth-.036) for x,a in coords])

    def plate(mat,xa,xb,a0,a1,r,tear=None,roll=0,trim=None):
        # Set the cut edge independently at each height, preserving square flame cuts and longer peeled corners.
        samples=angles(a0,a1,4)
        for edge in (tear,trim):
            if edge:
                samples=sorted(set(samples)|{a0+(a1-a0)*t for t,d in edge})
        def delay(t,edge):
            if edge:
                for (u,v),(s,w) in zip(edge,edge[1:]):
                    if t<=s+.00001:
                        return v+(w-v)*max(0,(t-u)/(s-u))
            return 0
        upper,inside,faces=[],[],[]
        for a in samples:
            t=(a-a0)/(a1-a0)
            dx=delay(t,tear)
            x0=xa+dx+.17*(t-.5)
            x1=xb+.21*(t-.5)-delay(t,trim)
            for u in (0,.10,.36,.78,1):
                x=x0+(x1-x0)*u
                lift=roll*(1-u)**3*(1.05-.65*t)
                upper.append(polar(x,a,r+lift))
                inside.append(polar(x+.025,a,r+lift-.22))
        for j in range(len(samples)-1):
            for k in range(4):
                m=j*5+k
                faces.append((m,m+1,m+6,m+5))
        kit["thicken"](b,mat,upper,inside,faces)

    def axial(mat,xa,xb,a,r,w,hh):
        beam(mat,polar(xa,a,r),polar(xb,a,r),w,hh)

    part("Forward bearing and inner liners")
    for x,r,width,starts in [
            (-6.20,10.92,1.54,[(-151,-33),(-32,87),(89,184),(188,208)]),
            (8.78,11.31,1.68,[(-180,-44),(-43,73),(105,180)])]:
        part(("Forward" if x<0 else "Aft")+" bearing and inner liners")
        for a,c in starts:
            track("rustdk",x,7.70,r-.42,width,a,c)
        for a in range(-180,180,22):
            c=min(a+21.4,180)
            if x<0 and -173<a<-153:
                continue
            track("oxide" if a%3 else "gun",x-width+.01,7.68,8.75,.20,a+.24,c)
            if x<0 or a!=84:
                track("steeldk",x+width-.01,7.74,8.24,.19,a+.10,c)
                track("girder",x-width+.13,9.15,r-.17,.26,a+.36,c-.12)
        if x>0:
            track("rustdk",8.40,7.70,9.83,.93,73,81)
            track("oxide",7.86,7.70,8.67,.61,81,98)
            track("girder",8.10,7.70,9.66,.80,98,105)
        for a in [-153,-124,-73,-28,16,62,109,157]:
            with b.push(R("X",a)):
                box("steel",(x-width-.18,0,8.48),(.26,.27,.42),.05)
                axle("tan",(x-width-.34,0,8.48),(-1,0,0),[(.08,0),(.077,.074)],6)

    part("Longitudinal roof framing")
    for a,xa,xb,r in [(-72,-10.18,10.11,10.23),(-48,-11.52,11.19,10.36),
                        (-19,-11.99,11.8,10.42),(12,-12.80,11.69,10.53),
                        (38,-11.43,11.82,10.38),(56,-9.95,10.54,10.28),
                        (120,-11.25,11.22,9.62),(145,-11.59,11.54,9.60),
                        (-132,-10.06,11.44,9.75)]:
        axial("girder",xa,xb,a,r,.40,.55)
        axial("oxide",xa+.16,xb-.10,a,r+.29,.63,.14)
    for x,start,end in [(-9.30,-47,56),(-3.46,-72,56),(.50,-65,60),(4.49,-78,61),(10.47,-74,61)]:
        track("gun",x,9.99,10.55,.22,start,end)
    for x,a,c in [(-4.42,-39,-18),(-1.60,20,37),(2.45,-44,-20),(4.70,28,49),
                      (-2.72,122,145),(3.60,-132,-159)]:
        beam("girder",polar(x,a,10.0),polar(x+2.74,c,9.96),.24,.29)
    part("Flame-cut roof armor")
    tooth_a=[(0,.92),(.18,.42),(.24,.76),(.41,.54),(.49,-.66),(.60,-.87),(.64,.22),(.79,.18),(.87,.58),(1,.43)]
    tooth_b=[(0,1.47),(.16,1.02),(.30,1.27),(.31,.48),(.50,.56),(.55,-.20),(.70,-.74),(.76,-.42),(.89,-.50),(1,-1.18)]
    tooth_c=[(0,-.22),(.19,-.53),(.34,.49),(.43,.28),(.53,1.24),(.72,.88),(.81,1.31),(.90,.73),(1,.92)]
    bands=[
        (-81,-62,[(-5.36,-1.05,"verd"),(-.93,4.96,"oxide"),(5.10,11.30,"verd")],tooth_b,.36),
        (-61,-40,[(-9.28,-3.37,"faded"),(-3.24,2.89,"verd"),(3.04,8.02,"verd"),(8.15,11.63,"oxide")],tooth_c,.53),
        (-39,-16,[(-11.07,-5.14,"verd"),(-5.0,.75,"rust"),(.90,6.91,"verd"),(7.02,11.35,"faded")],tooth_a,.73),
        (-15,9,[(-12.17,-5.70,"verd"),(-5.58,-.81,"verd"),(-.69,4.92,"faded"),(5.04,11.38,"verd")],tooth_b,.55),
        (10,29,[(-11.76,-5.19,"faded"),(-5.07,.25,"oxide"),(.37,6.12,"verd"),(6.25,11.51,"faded")],tooth_c,.72),
        (30,51,[(-9.76,-4.86,"oxide"),(-4.74,1.50,"verd"),(1.63,5.91,"faded"),(6.04,11.48,"verd")],tooth_a,.56)]
    for j,(a,c,tiles,teeth,roll) in enumerate(bands):
        for k,(xa,xb,mat) in enumerate(tiles):
            plate(mat,xa,xb,a,c,11.25+.075*((k+j)%2),teeth if k==0 else None,roll if k==0 else 0)

    part("Sectioned flank and broken belly armor")
    for a,c,tiles in [
            (52,75,[(-7.9,-4.72,"faded"),(6.89,11.43,"chalk")]),
            (76,100,[(-7.69,-5.05,"verd"),(7.0,11.55,"verd")]),
            (101,122,[(-7.85,-5.10,"faded"),(6.92,11.42,"verd")]),
            (123,151,[(-11.63,-5.21,"oxide"),(-5.05,.36,"rust"),(.53,6.56,"verd"),(6.72,11.42,"faded")]),
            (152,172,[(-9.39,-6.01,"rust"),(-5.89,-1.25,"verd"),(4.67,10.91,"verd")]),
            (-151,-126,[(-9.0,-3.42,"verd"),(-3.26,2.21,"oxide"),(2.36,10.95,"verd")]),
            (-125,-103,[(-7.46,-4.60,"rust"),(6.95,11.34,"verd")]),
            (-102,-82,[(-7.16,-5.10,"verd"),(7.08,11.46,"oxide")])]:
        for k,(xa,xb,mat) in enumerate(tiles):
            if xa>6 and a==76:
                plate(mat,xa,xb,76,83.4,11.21,trim=[(0,1.25),(.27,1.10),(.37,2.60),
                      (.53,2.34),(.61,3.50),(.81,3.17),(1,4.15)])
                plate(mat,xa,xb,97.3,100,11.21,trim=[(0,4.03),(.47,3.33),(.68,3.63),(1,2.88)])
            elif xa>6 and a==101:
                plate(mat,xa,xb,a,c,11.21,trim=[(0,2.86),(.13,2.19),(.20,2.37),(.24,1.05),
                      (.32,1.17),(.38,.31),(.46,.52),(.53,0),(1,0)])
            elif xa>6 and a==52:
                plate(mat,xa,xb,a,c,11.21,trim=[(0,0),(.72,0),(.77,.63),(.86,.48),(.93,1.53),(1,1.22)])
            else:
                plate(mat,xa,xb,a,c,11.21,tooth_c if k==0 else None,.55 if k==0 else 0)
    part("Ruptured aft stringers")
    def stringer(stations,w,depth):
        path=[polar(x,a,r) for x,a,r in stations]
        for mat,lift,width,thick,stagger in [("oxide",0,.23*w,depth,.0),
                ("steel",.5*depth,w,.12,.14),("rust",-.5*depth,w*.91,.10,-.20)]:
            rings=[]
            for k,p in enumerate(path):
                tangent=(path[min(k+1,len(path)-1)]-path[max(0,k-1)]).normalized()
                radial=Vector((0,p.y,p.z)).normalized()
                across=radial.cross(tangent).normalized()
                up=tangent.cross(across).normalized()
                center=p+up*lift
                if k==len(path)-1:
                    center+=tangent*stagger
                rings.append([center+across*(s*width/2)+up*(t*thick/2) for s,t in
                              [(-1,-1),(1,-1),(1,1),(-1,1)]])
            b.emit(mat,*kit["loft"](rings))
    stringer([(7.05,76.8,9.85),(9.33,78.4,9.91),(11.24,80.5,10.32),(13.84,76.1,11.03)],.56,.54)
    stringer([(7.15,92.2,8.51),(9.51,93.7,8.83),(10.74,95.1,9.21),(12.90,98.4,10.02)],.49,.51)
    stringer([(7.58,102.7,9.29),(9.01,103.7,9.45),(10.84,101.8,9.91)],.39,.42)
    part("Laminate caught on the upper flange")
    lip=[(9.32,76.4,10.20),(10.50,77.4,10.36),(11.85,78.2,10.65),(12.22,79.7,10.85),
         (11.93,80.1,10.75),(12.01,81.4,10.81),(11.52,81.2,10.64),
         (11.45,82.0,10.63),(10.98,80.9,10.49),(10.47,81.2,10.38),(9.52,79.6,10.18)]
    surface("faded",[polar(*p) for p in lip],[polar(x,a,r-.11) for x,a,r in lip])
    part("Worn paint at armor breaks")
    for x,a,mat in [(-7.2,-44,"rust"),(-5.81,7,"rust"),(-.48,-27,"chalk"),(3.26,38,"rust"),
                    (8.94,70,"rust"),(7.62,120,"rust"),(2.79,138,"faded"),(-8.31,133,"verd")]:
        stencil(mat,[(x,a),(x+.64,a-1.54),(x+1.04,a-.90),(x+1.41,a-1.66),
                     (x+1.34,a+.26),(x+.88,a+1.18),(x+.58,a+.50),(x+.27,a+1.25)],11.32,.046)
    for a in (56,141):
        for j in range(2 if a!=56 else 3):
            x=8.04+j*.53
            stencil("orange",[(x,a),(x+.32,a),(x+.47,a+6.7),(x+.13,a+6.7)],11.24,.060)

    part("Exposed inner service galleries")
    for side,z in [(-1,-5.16),(1,-5.68)]:
        # The interrupted ledges run along the bore wall, leaving its middle open.
        for xa,xb in [(-9.7,-5.95),(-5.80,-1.58),(-1.43,2.84),(2.97,7.32),(7.47,10.08)]:
            y=side*5.50
            outline=[(xa,y+side*.95),(xb,y+side*1.23),(xb,y-side*.73),
                     (xb-.34,y-side*1.02),(xa+.22,y-side*1.02)]
            h["deck_plate"]("gun" if xa<0 else "steel",outline,z,.26)
            beam("girder",(xa,y+side*.98,z-.27),(xb,y+side*.98,z-.27),.23,.27)
            for x in (xa+.25,xb-.28):
                box("oxide",(x,y-side*.94,z+.17),(.16,.16,.30),.035)
                box("win",(x,y-side*.94,z+.35),(.091,.098,.072),.020)
            longitudinal=[(xa+.28,y-side*.94,z+.38),(xb-.31,y-side*.94,z+.38)]
            beam("tan",*longitudinal,.052,.055)
    part("Lower fractured keels")
    for a,x0,x1 in [(124,-13.12,11.66),(138,-11.58,11.45),(-128,-11.39,10.61)]:
        p=polar(x0,a,9.91)
        q=polar(x0+2.51,a-1.4,10.01)
        end=polar(x1,a,9.84)
        beam("girder",p,q,.42,.43)
        beam("oxide",q,end,.49,.51)
    part("Exposed service pipes at the break")
    for off,x in [(0,-6.48),(.50,-5.70)]:
        p=polar(x,118+off,10.99)
        route=[p+Vector((-6.23,.05,-.16-off)),p+Vector((-3.28,-.16,.05)),
               p+Vector((-1.73,-.23,.09)),p,p+Vector((1.01,.11,.54))]
        kit["pipe"](b,"verd" if not off else "steel",route,.23 if not off else .15,bend=.19,collars="oxide")
        axle("rustdk",route[0],(-1,0,0),[(.30,0),(.28,.15),(.16,.16)],8)

    part("Upper compressor housing")
    with b.push(R("X",29)):
        kit["shell"](b,"rustdk",[(-3.76,2.63,1.01,.31,10.86),(-3.11,3.95,1.67,.37,11.07),
                                 (2.36,3.95,1.79,.40,11.16),(3.10,3.08,1.37,.35,11.07)])
        kit["shell"](b,"faded",[(-3.42,2.76,.65,.21,11.48),(-2.63,3.71,1.05,.32,11.58),
                                 (2.32,3.59,1.14,.38,11.60),(2.86,2.88,.87,.31,11.51)])
        box("gun",(-3.31,-.03,11.56),(.32,2.54,1.23),.15)
        for y in (-.83,-.31,.22,.76):
            box("steel",(-3.54,y,11.58),(.22,.19,.92),.054)
        box("steeldk",(-.21,-1.93,10.85),(4.57,.29,.71),.15)
        for x in (-1.59,-.87,.62):
            box("win",(x,-2.13,10.91),(.38,.078,.16),.034)
        box("oxide",(.80,.12,12.15),(1.05,2.36,.19),.10)
    part("Paired external coolant risers")
    track("rustdk",-.17,9.73,10.57,1.36,48,71)
    track("gun",-.12,10.46,10.81,1.17,51,70)
    for a in (53,66):
        with b.push(R("X",a)):
            box("oxide",(-.04,0,10.77),(2.85,.31,.36),.09)
    for x,a in [(.17,64),(-.09,68)]:
        with b.push(R("X",a)):
            axle("rust",(x,0,10.30),(0,0,1),[(.56,0),(.58,.14),(.49,.42)],10)
    for d in (0,1):
        route=[polar(7.95,52+d*4,11.25),polar(6.56,52+d*4,11.65),
               polar(3.66+d*.36,52+d*4,11.79),polar(2.97+d*.30,55+d*6,11.85),
               polar(2.80+d*.31,63+d*7,11.89),polar(2.20+d*.45,68+d*5,11.75),
               polar(.47-d*.26,68+d*5,11.47),polar(.17-d*.26,64+d*4,10.87)]
        kit["pipe"](b,"verd",route,.40 if d==0 else .34,bend=.34,collars="oxide")
    part("Lower hanging accumulator bank")
    with b.push(R("X",111)):
        box("steeldk",(.78,0,10.10),(6.78,3.34,.85),.37)
        box("oxide",(.70,1.49,10.48),(6.95,.45,.62),.16)
        box("gun",(.46,-1.68,10.45),(7.37,.50,.59),.15)
        with b.push(T(0,1.94,0)):
            kit["shell"](b,"gun",[(-3.30,.87,.63,.14,10.85),(-2.77,1.11,.93,.19,10.94),
                                  (3.71,.95,.95,.20,10.94),(4.20,.72,.66,.14,10.82)])
            box("faded",(.51,0,11.46),(6.31,1.01,.17),.12)
            box("slate",(.31,-.50,11.04),(5.10,.15,.39),.072)
            for x in (-1.52,-.56,1.25,1.91):
                box("win",(x,-.612,11.03),(.43,.069,.095),.022)
        for x,length in [(-1.26,2.78),(.48,3.19),(2.23,3.04)]:
            start=-length/2
            axle("faded",(x,start,10.89),(0,1,0),[(.21,0),(.37,.17),(.53,.46),
                 (.55,length-.47),(.43,length-.22),(.23,length)],12)
            for y in (start+.43,start+length-.52):
                axle("rust",(x,y,10.89),(0,1,0),[(.55,0),(.57,.14),(.55,.23)],12)
            axle("oxide",(x,start-.16,10.89),(0,1,0),[(.24,0),(.25,.21)],8)
        for x in (-2.67,3.95):
            beam("gun",(x,-1.77,10.32),(x,-.97,11.37),.33,.34)
            beam("verd",(x,-.97,11.38),(x,.90,11.36),.40,.46)
    part("Dorsal survey blister")
    origin=Vector((1.55,.83,10.94))
    axle("gun",origin,(0,0,1),[(1.75,0),(1.96,.23),(1.93,.46),(1.66,.57)],14)
    rings=[]
    for j,(r,z) in enumerate([(1.62,.53),(1.54,.98),(1.13,1.55),(.56,1.92)]):
        rings.append([origin+Vector((r*math.cos(k*math.tau/12+j*.13),r*math.sin(k*math.tau/12+j*.13),z))
                      for k in range(12)])
    for j in range(3):
        for k in range(12):
            a,c=rings[j][k],rings[j][(k+1)%12]
            p,q=rings[j+1][k],rings[j+1][(k+1)%12]
            b.emit("gun" if (j+k)%5==0 else "verd",[a,c,p,q],[(0,1,2),(2,1,3)])
            beam("tan",a,p,.067,.063)
            beam("oxide",c,p,.047,.044)
            beam("tan",a,c,.068,.055)
    b.emit("verd",rings[-1],[tuple(range(12))])
    part("Dorsal access trunks")
    for x,y in [(-3.79,1.61),(6.09,1.30)]:
        box("rustdk",(x,y,11.04),(3.31,2.21,.45),.17)
        box("gun",(x,y,11.53),(2.59,1.67,.76),.22)
        box("faded",(x+.05,y,11.96),(2.76,1.72,.18),.14)
        for oy in (-.49,-.14,.21,.55):
            box("steeldk",(x-1.31,y+oy,11.56),(.11,.16,.34),.035)
    for x,y,hh in [(5.88,1.75,1.23),(6.52,1.74,1.02),(-6.67,-1.13,1.18),(-6.23,-1.20,1.01)]:
        axle("oxide",(x,y,11.09),(0,0,1),[(.15,0),(.13,hh),(.11,hh+.14)],8)
    part("Loose inner feed lines")
    for y in (2.9,3.6):
        pts=[(-10.61,y,9.66),(-9.71,y+.14,8.51),(-8.76,y+.34,8.06),
             (-7.91,y+.37,8.30),(-7.01,y+.28,9.39)]
        kit["tube"](b,"rustdk",pts,.087,smooth=4)
