"""Torn forward pressure shell, with the exposed longitudinal axis along X."""
import math


def build(h):
    b, kit, V = h["b"],h["kit"],h["Vector"]
    beam, armor, deck, box = h["beam"],h["armor"],h["deck_plate"],h["box"]

    stations=[(-13.,7.04,-.42,-.30),(-9.,8.16,-.13,-.18),(-4.6,9.19,.04,.06),
              (1.9,9.30,.05,.14),(7.9,8.72,.16,.09),(13.,7.96,.19,-.10)]

    def shape(x):
        for a,c in zip(stations,stations[1:]):
            if x<=c[0]:
                f=max(0,(x-a[0])/(c[0]-a[0]))
                return [a[i]+(c[i]-a[i])*f for i in (1,2,3)]
        return stations[-1][1:]

    def p(x,deg,offset=0):
        r,dy,dz=shape(x)
        a=math.radians(deg)
        return V((x,(r+offset)*math.cos(a)+dy,(r+offset)*math.sin(a)*.93+dz))

    def laminate(mat,xa,xb,lo,hi,lift,depth,seed=0,teeth=(),steps=None):
        # The same crown curvature continues across the plate seams and their torn ends.
        n=steps or max(3,math.ceil((hi-lo)/4))
        nx=max(2,math.ceil((xb-xa)/1.9))
        outer=[]; inner=[]; faces=[]
        for j in range(n+1):
            q=j/n
            deg=lo+q*(hi-lo)
            drift=.37*math.sin(math.radians(deg*2))+.20*math.cos(math.radians(deg*4))
            a=xa+drift; c=xb+drift
            if "left" in teeth:
                a+=.69*math.sin(j*3.71+seed)+.39*math.cos(j*1.12-seed)
            if "right" in teeth:
                c+=.85*math.cos(j*3.24-seed)+.43*math.sin(j*1.17)
            for k in range(nx+1):
                t=k/nx
                x=a+(c-a)*t
                angle=deg
                jag=(0,2.6,-1.9,4.2,-.8,2.1,-3.4)[(k+seed)%7]
                if "high" in teeth:
                    angle+=jag*q
                if "low" in teeth:
                    angle+=jag*(1-q)
                z=lift
                if "right" in teeth:
                    z+=.38*t**4*(.45+.55*math.cos(seed+j*.79))
                if "left" in teeth:
                    z+=.22*(1-t)**4*math.cos(j*1.6)
                outer.append(p(x,angle,z))
                inner.append(p(x,angle,z-depth))
            for k in range(nx):
                if j>0:
                    a0=(j-1)*(nx+1)+k
                    faces.append((a0,a0+1,a0+nx+2,a0+nx+1))
        kit["thicken"](b,mat,outer,inner,faces)

    def rib(x,lo,hi,w,tilt,short_end=False):
        def ribpoint(a,xx,rad):
            return p(x+xx+tilt*math.sin(math.radians(a-24)),a,rad)
        def rib_band(mat,x0,x1,r0,r1):
            rings=[]
            for j in range(max(3,round((hi-lo)/6))+1):
                t=j/max(3,round((hi-lo)/6))
                aa=lo+(hi-lo)*t
                rings.append([ribpoint(aa,dx,rr) for dx,rr in ((x0,r0),(x1,r0),(x1,r1),(x0,r1))])
            b.emit(mat,*kit["loft"](rings))
        rib_band("oxide",-w*.50,w*.50,-.40,-.64)
        rib_band("girder",-w*.19,w*.20,-.62,-1.35)
        rib_band("rust",-w*.51,w*.52,-1.34,-1.57)
        for a in range(math.ceil((lo+4)/17)*17,int(hi-3),17):
            beam("steel",ribpoint(a,-w*.42,-.64),ribpoint(a+.3,-w*.42,-1.36),.104,.105)
            if short_end:
                continue
            for s in (-1,1):
                pt=ribpoint(a,s*w*.23,-1.01)
                kit["can"](b,"gun",pt,pt+V((s*.18,0,0)),[(.14,0),(.14,.14)],8)

    b.begin("Bow | five surviving frame sections")
    for x,lo,hi,w,t in [(-8.18,30,148,.70,.41),(-7.88,185,265,.76,.24),
                         (-5.26,-97,67,.94,.56),(-.77,-124,217,1.16,-.30),
                         (5.50,20,231,.86,.49),(8.91,-128,-41,.66,-.40),
                         (9.27,122,159,.65,-.40)]:
        rib(x,lo,hi,w,t,hi-lo<100)

    b.begin("Bow | fractured straps on the exposed frames")
    for x,tilt,intervals in [(-.77,-.30,[(122,140,"chalk"),(141,158,"faded"),(160,175,"verd"),(176,183,"oxide")]),
                              (5.50,.49,[(124,138,"verd"),(139,155,"chalk"),(157,162,"rust")])]:
        for lo,hi,mat in intervals:
            rings=[]
            for n in range(5):
                ang=lo+(hi-lo)*n/4
                cx=x+tilt*math.sin(math.radians(ang-24))
                rings.append([p(cx-.47,ang,-.32),p(cx+.43,ang,-.32),p(cx+.40,ang,-.17),p(cx-.44,ang,-.17)])
            b.emit(mat,*kit["loft"](rings))
    for cx,d in [(-5.48,127),(1.69,118),(6.12,132),(-7.01,207)]:
        for dx,da in [(0,0),(.18,1.9)]:
            pts=[p(cx+dx+xx,d+da+aa,.184) for xx,aa in [(-.27,.0),(-.09,-1.04),(.20,-.96),
                 (.08,-.32),(.14,.26),(-.13,.52)]]
            kit["thicken"](b,"rust",pts,[q-V((0,0,.018)) for q in pts],[tuple(range(len(pts)))])

    b.begin("Bow | longitudinal girders")
    for n,(degree,a,c,twist,width) in enumerate([(48,-10.33,12.13,3.6,.42),(69,-11.24,11.76,-2.1,.66),
                       (94,-10.93,10.6,-1.5,.55),(121,-12.35,11.01,4.0,.60),
                       (138,-9.77,8.43,4.8,.42),(203,-12.22,12.09,5.1,.61),
                       (222,-12.63,11.58,-3.7,.65),(252,-10.41,10.53,3.6,.41),
                       (-42,-10.89,11.93,-2.6,.47),(-10,-10.04,10.32,2.9,.54)]):
        pts=[p(a+(c-a)*j/6,degree+twist*(j/6-.5),-.79) for j in range(7)]
        for j,(u,v) in enumerate(zip(pts,pts[1:])):
            beam("girder",u,v,width*.50,.51)
            d=(p(u.x,degree,-.48)-p(u.x,degree,-.79))
            beam("oxide" if n%3 else "steel",u+d,v+d,width,.105)
        for j in (2,4):
            q=pts[j]
            box("rust",q,(.28,width+.23,.55),.06)

    b.begin("Bow | crown in three battered strakes")
    rows=[
        (42,67,[(-8.6,-4.8,"verd"),(-4.72,-.48,"faded"),(-.40,3.14,"verd"),(3.22,6.24,"verd"),(6.33,9.43,"chalk")]),
        (68,99,[(-10.0,-6.80,"verd"),(-6.71,-2.10,"chalk"),(-2.01,2.15,"faded"),(2.24,5.42,"verd"),(5.52,8.43,"faded")]),
        (100,123,[(-10.61,-6.51,"chalk"),(-6.42,-2.31,"verd"),(-2.21,1.42,"verd"),(1.53,5.1,"verd"),(5.2,8.93,"chalk")]),
        (124,143,[(-11.27,-8.07,"faded"),(-7.99,-4.42,"verd"),(-4.32,-2.1,"faded"),(.43,3.35,"verd"),(3.43,5.75,"oxide")])]
    for row,(lo,hi,panels) in enumerate(rows):
        for n,(xa,xb,mat) in enumerate(panels):
            edge=[]
            if n==0: edge.append("left")
            if n==len(panels)-1: edge.append("right")
            if row==3: edge.append("high")
            if row==0 and n>=2: edge.append("low")
            laminate(mat,xa,xb,lo,hi,.12,.29,3*row+n,edge)

    b.begin("Bow | underside of peeled crown")
    for n,(xa,xb,lo,hi) in enumerate([(7.04,11.46,49,58),(6.83,10.94,84,94),
                                      (6.17,10.39,113,128),(-11.60,-8.03,103,118),
                                      (-12.15,-9.56,133,143)]):
        laminate("oxide" if n%2 else "rustdk",xa,xb,lo,hi,-.21,.15,n,("left","right","high"),4)

    b.begin("Bow | bonded side armor")
    for row,(lo,hi,panels) in enumerate([
        (201,223,[(-11.5,-6.72,"verd"),(-6.63,-2.73,"chalk"),(-2.64,1.19,"verd"),(1.29,5.72,"verd"),(5.80,9.18,"faded")]),
        (224,249,[(-10.98,-7.1,"rust"),(-7.02,-3.3,"verd"),(-3.22,-.17,"verd"),(-.1,3.22,"rust"),(3.32,7.19,"gun")]),
        (-48,-24,[(-9.18,-3.07,"verd"),(-2.98,.69,"oxide"),(.77,5.4,"chalk"),(5.51,9.03,"verd")])]):
        for n,(xa,xb,mat) in enumerate(panels):
            breaks=(["left"] if n==0 else [])+(["right"] if n==len(panels)-1 else [])
            if row==0: breaks+=["low"]
            laminate(mat,xa,xb,lo,hi,.06,.24,row*2+n,breaks)

    b.begin("Bow | former unit stripe")
    for k in range(3):
        x=-5.78+.53*k
        laminate("orange",x,x+.31,105.5,116.9,.160,.027,k,(),4)
    for x,deg in [(-8.68,80),(-4.11,111),(2.5,117),(4.38,59),(.57,210),(-8.7,217),(7.02,88)]:
        hints=[(-.49,.3),(-.16,-1.6),(.07,-.71),(.31,-1.0),(.44,.05),(.10,1.0),(-.19,.47)]
        pts=[p(x+dx,deg+da,.185) for dx,da in hints]
        kit["thicken"](b,"oxide",pts,[v-V((0,0,.019)) for v in pts],[tuple(range(len(pts)))])

    b.begin("Bow | split handling decks")
    for side,levels in [(-1,(-3.22,-4.54)),(1,(-1.85,-3.44))]:
        for j,z in enumerate(levels):
            outline=[(-10.55,6.32),(-9.71,5.93),(-9.40,6.16),(-8.57,5.94),
                     (-8.72,5.61),(-6.12,5.56),(-5.13,5.29),(-2.22,5.30),
                     (-1.86,5.58),(1.33,5.56),(1.64,5.18),(6.96,5.23),
                     (7.59,5.48),(8.01,5.31),(7.89,5.64),(9.42,5.61),(9.23,5.98),
                     (10.48,6.22),(9.87,6.36),(10.31,6.65),(9.46,6.85),
                     (10.72,7.11),(7.73,7.62),(3.7,8.15),(-4.34,8.04),(-8.78,7.38),(-11.18,6.91)]
            coords=[(x+(.53 if side>0 else 0)+j*.23,side*(y-j*.16)) for x,y in outline]
            deck("steel" if j==0 else "oxide",coords,z,.27 if j==0 else .23)
            # A broken fascia exposes the space between the two decks when seen from the side.
            for j0 in range(5):
                a=-8.33+j0*3.59
                beam("girder",(a,side*5.61,z-.16),(a+2.93,side*5.59,z-.16),.14,.29)
            for q in (-6.7,-3.4,.0,3.55,6.98):
                beam("rust",(q,side*5.81,z-.13),(q+.09,side*7.79,z-.31),.19,.20)
        for x in (-7.82,-5.36,-2.18,1.65,4.83,7.22):
            y=side*(6.85 if abs(x)<5 else 6.46)
            beam("gun",(x,y,levels[1]+.11),(x+.1,y,levels[0]-.11),.18,.24)
        for a,c,yy in [(-5.8,-2.5,6.45),(1.50,4.12,6.88)]:
            z=levels[0]+.13
            for x in (a,(a+c)/2,c):
                beam("rust",(x,side*yy,z),(x,side*yy,z+.32),.052,.055)
            beam("oxide",(a,side*yy,z+.32),(c,side*yy,z+.32),.060,.058)
    b.begin("Bow | surviving service recesses")
    for side,x,y,z in [(-1,-6.25,6.29,-3.06),(-1,3.08,6.40,-3.06),(1,5.2,6.32,-1.70)]:
        box("gun",(x,side*y,z+.35),(1.78,.72,.69),.09)
        box("faded" if x<0 else "verd",(x,side*y,z+.70),(1.87,.80,.12),.06)
        for j in (-1,0,1):
            box("slate",(x+j*.48,side*(y-.375),z+.37),(.35,.045,.38),.02)
        box("win",(x-.28,side*(y-.413),z+.56),(.28,.029,.083),.009)
    for x,q in [(-2.4,2.1),(4.1,6.76)]:
        line=[p(x,134,-.76),p(x+.7,138,-1.32),p((x+q)/2,143,-1.61),p(q-.36,139,-1.34),p(q,133,-.88)]
        kit["tube"](b,"girder",line,.095,smooth=4)
