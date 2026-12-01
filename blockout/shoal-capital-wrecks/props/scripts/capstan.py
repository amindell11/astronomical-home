"""A snapped recovery capstan, including its paid-out braided line and capture jaw."""
import math
from mathutils import Matrix, Vector


def build(h):
    with h["b"].push(Matrix.Scale(1.09,4)):
        _model(h)

def _model(h):
    b,kit=h["b"],h["kit"]
    beam,box=h["beam"],h["box"]
    kit["PALETTE"].update(cable_dark="#754832",cable_mid="#AD6950",cable_light="#C48460")
    def cyl(mat,a,c,r,sides=12):
        kit["can"](b,mat,a,c,[(r,0),(r,(Vector(c)-Vector(a)).length)],sides)
    def lathe(mat,a,c,profile,sides=16):
        kit["can"](b,mat,a,c,profile,sides)
    def sheet(mat,pts,thick):
        pts=list(map(Vector,pts))
        kit["thicken"](b,mat,pts,[p-Vector(thick) for p in pts],[tuple(range(len(pts)))])
    def loft(mat,rings):
        b.emit(mat,*kit["loft"](rings))
    def sector(mat,x,lo,hi,rin,rout,thick,shift=0):
        def ring(ang):
            t=math.radians(ang+shift)
            return [(xx,rr*math.sin(t),.38+rr*math.cos(t)) for xx,rr in
                    ((x-thick/2,rin),(x-thick/2,rout-.07),(x-thick*.30,rout),(x+thick*.30,rout),
                     (x+thick/2,rout-.07),(x+thick/2,rin))]
        n=math.ceil((hi-lo)/7)
        loft(mat,[ring(lo+(hi-lo)*k/n) for k in range(n+1)])

    b.begin("Capstan | cast spool and captive axle")
    cyl("rustdk",(-3.0,0,.38),(1.80,0,.38),1.61,24)
    lathe("gun",(-5.85,0,.38),(2.6,0,.38),[(.22,0),(.30,.23),(.30,1.44),(.48,1.64),(.49,2.17),
            (.81,2.35),(.81,2.70),(.55,2.93),(.55,7.37),(.93,7.56),(.93,8.11)],16)
    for x in (-3.10,1.65):
        part="Capstan | axle guard " + ("port" if x<0 else "gear end")
        b.begin(part)
        sector("gun",x,0,360,1.84,2.32,.44)
        sector("rust",x-.07,0,360,1.88,2.12,.46)
        for start,stop,mat in [(-29,24,"chalk"),(26,64,"faded"),(67,114,"verd"),(119,166,"oxide"),
                               (169,216,"gun"),(218,253,"rust"),(257,286,"faded"),(292,327,"chalk")]:
            sector(mat,x-.025,start,stop,2.25,2.39,.54)
        for k in range(8):
            t=math.tau*k/8
            p=(x,.63*math.sin(t),.38+.63*math.cos(t))
            q=(x,1.99*math.sin(t+.09),.38+1.99*math.cos(t+.09))
            beam("girder",p,q,.26,.38)
        lathe("rust",(x-.45,0,.38),(x+.45,0,.38),[(.48,0),(.72,.17),(.80,.27),(.80,.59),(.49,.79)],14)

    b.begin("Capstan | spun copper hawser")
    nturns=11; samples=990
    line=[]
    for j in range(samples+1):
        t=j/samples
        ph=math.tau*nturns*t
        line.append(Vector((-2.78+4.11*t,-1.815*math.cos(ph),.38-1.815*math.sin(ph))))
    # The tangent at the last wrap drops from the reel into the suspended bight.
    knots=[line[-1],Vector((1.34,-1.88,-.22)),Vector((1.42,-2.20,-.97)),Vector((1.45,-2.80,-1.42)),
           Vector((1.93,-3.45,-1.47)),Vector((2.77,-3.62,-1.17)),Vector((3.91,-3.60,-.91)),
           Vector((4.94,-3.97,-.71)),Vector((5.42,-4.72,-.64)),Vector((5.28,-5.32,-.75))]
    for j,(p,q) in enumerate(zip(knots,knots[1:])):
        a,before=knots[max(0,j-1)],knots[min(len(knots)-1,j+2)]
        for k in range(1,9):
            t=k/8
            line.append(.5*((2*p)+(-a+q)*t+(2*a-5*p+4*q-before)*t*t+(-a+3*p-3*q+before)*t*t*t))
    tube=kit["tube"]
    # Carry the strand frame through the exit bend so the loose end has the same lay as the drum.
    strands=[[] for _ in range(3)]; normal=Vector((0,-1,0)); previous=line[0]; length=0.0
    for j,p in enumerate(line):
        tangent=(line[min(j+1,len(line)-1)]-line[max(j-1,0)]).normalized()
        normal=(normal-tangent*tangent.dot(normal)).normalized()
        across=tangent.cross(normal)
        length+=(p-previous).length
        previous=p
        for k,path in enumerate(strands):
            phi=math.tau*(length/.92+k/3)
            path.append(p+.088*(math.cos(phi)*normal+math.sin(phi)*across))
    for k,path in enumerate(strands):
        tube(b,("cable_mid","cable_light","cable_dark")[k],path,.103,sides=6,smooth=0)
    p0=knots[5];p1=knots[6];d=(p1-p0).normalized()
    lathe("oxide",p0+d*.26,p1,[(.17,0),(.23,.03),(.23,.42),(.19,.48)],10)
    cyl("faded",p0+d*.36,p0+d*.62,.24)

    b.begin("Capstan | gearbox aft bulkhead")
    box("rustdk",(4.49,.97,.12),(4.31,1.24,3.13),.48)
    h["spine_shell"]("gun",[(1.95,2.21,2.27,.44,.02),(2.74,2.94,2.97,.54,.18),(5.81,2.77,2.91,.48,.22),
                            (6.54,2.08,2.01,.33,.08)])
    box("verd",(4.13,.01,1.81),(3.24,2.26,.36),.30)
    box("faded",(4.52,.17,2.12),(1.92,1.14,.33),.19)
    box("steeldk",(4.52,-.41,2.12),(1.20,.16,.18),.045)
    for x in (4.14,4.48,4.83):
        box("win",(x,-.497,2.12),(.22,.018,.047),.008)
    for x in (2.99,3.34):
        lathe("oxide",(x,.42,1.89),(x,.42,2.94),[(.17,0),(.14,.16),(.105,.81),(.15,.85),(.15,.99),(.08,.99)],8)
    kit["pipe"](b,"verd",[(4.25,.95,1.93),(5.87,.95,1.93),(6.40,.93,1.11),(6.40,.93,.16)],.27,bend=.26,collars="rust")

    b.begin("Capstan | reduction gearing")
    def gear(x,y,z,r,teeth):
        ring=[]
        for tooth in range(teeth):
            for f,ratio in ((-.48,.82),(-.27,1),(.18,1),(.40,.83)):
                a=math.tau*(tooth+f)/teeth
                ring.append((x+r*ratio*math.cos(a),z+r*ratio*math.sin(a)))
        loft("steel",[[(xx,yy,zz) for xx,zz in ring] for yy in (y-.20,y+.20)])
        lathe("girder",(x,y-.22,z),(x,y+.12,z),[(r*.76,0),(r*.76,.12),(r*.54,.20)])
        lathe("gun",(x,y-.53,z),(x,y+.09,z),[(r*.26,0),(r*.39,.09),(r*.43,.32),(r*.53,.41)],12)
    gear(4.53,-1.64,.18,1.14,16);gear(2.99,-1.65,-.31,.62,12)
    lathe("oxide",(4.53,-2.54,.18),(4.53,-1.92,.18),[(.20,0),(.26,.08),(.24,.42),(.34,.46)],10)
    b.begin("Capstan | ruptured casing")
    dent=[(2.42,-1.80,-1.16),(2.10,-1.73,-.74),(2.24,-1.75,.71),(2.51,-1.68,1.50),
          (3.05,-1.68,1.73),(5.88,-1.63,1.63),(6.57,-1.47,1.17),(6.43,-1.53,-.61),
          (5.91,-1.64,-1.24),(5.29,-1.75,-1.27),(5.62,-1.81,-.74),(5.97,-1.78,-.42),
          (5.82,-1.84,-.27),(6.03,-1.76,.15),(5.75,-1.79,.53),(5.85,-1.79,.84),(5.39,-1.77,1.16),
          (5.24,-1.79,1.01),(4.95,-1.79,1.33),(4.40,-1.81,1.27),(4.30,-1.83,1.11),
          (4.01,-1.78,1.22),(3.77,-1.78,.94),(3.52,-1.80,1.01),(3.33,-1.81,.80),
          (3.10,-1.84,.89),(2.94,-1.83,.49),(2.63,-1.83,.50),(2.60,-1.83,-.01),(2.49,-1.83,-.43),
          (2.70,-1.83,-.62),(2.48,-1.80,-.78)]
    sheet("verd",dent,(0,-.17,0))
    sheet("faded",[(2.48,-1.85,1.43),(3.92,-1.85,1.46),(3.79,-1.85,1.18),(3.46,-1.85,1.22),
                  (3.33,-1.85,.98),(3.18,-1.85,1.05),(3.07,-1.85,.86),(2.77,-1.85,.92),(2.52,-1.85,.72)],(0,-.055,0))

    b.begin("Capstan | bent ship frame")
    for y in (-1.25,1.13):
        rail=[(-8.08,y+(.12 if y<0 else -.19),-.14),(-7.56,y,-.20),(-6.94,y,-.80),
              (-5.80,y,-1.37),(-3.81,y,-1.77),(-1.74,y,-1.78),(1.30,y,-1.71),(4.77,y,-1.51),(6.27,y,-.84)]
        for k,(p,q) in enumerate(zip(rail,rail[1:])):
            beam("rust",p,q,.28,.43)
            off=Vector((0,0,-.21));beam("girder",Vector(p)+off,Vector(q)+off,.38,.12)
    for x in (-6.14,-4.43,-2.93,-1,1.47,3.73):
        beam("gun",(x,-1.27,-1.65),(x,1.24,-1.65),.28,.38)
    for x in (-6.66,-5.93):
        xe=x+(.29 if x< -6 else -.09)
        for phi in range(-120,45,17):
            ang,aa=map(math.radians,(phi,phi+17))
            def rib(t):
                return Vector((xe-.21*math.cos(t),.52+2.77*math.sin(t),.40+2.50*math.cos(t)))
            beam("rust",rib(ang),rib(aa),.33,.33)
        for phi in (-109,-72,-33,6,37):
            ang=math.radians(phi)
            p=rib(ang)
            beam("girder",p,p+Vector((-1.25,.10,-.04)),.16,.18)
    b.begin("Capstan | torn hull skin")
    def shellpos(x,phi,dist):
        a=math.radians(phi)
        return (x,.50+dist*math.sin(a),.40+(dist-.18)*math.cos(a))
    for j,(lo,hi,color) in enumerate(((-128,-79,"verd"),(-82,-40,"chalk"),(-32,4,"verd"),(3,53,"faded"))):
        coords=[(-8.46,lo+3),(-7.88,lo+13),(-8.04,lo+17),(-7.64,lo+22),(-7.87,hi-.5),
                (-6.24,hi),(-5.92,hi-4),(-4.95,hi+2),(-5.33,hi-10),(-5.09,hi-12),(-5.57,hi-21),
                (-5.42,lo+4),(-6.43,lo-3),(-6.58,lo+1)]
        pts=[Vector(shellpos(x,ang,2.81)) for x,ang in coords]
        low=[Vector(shellpos(x,ang,2.67)) for x,ang in coords]
        kit["thicken"](b,color,pts,low,[tuple(range(len(pts)))])
    for x in (-6.92,-6.57,-6.22):
        pts=[Vector(shellpos(x+dx,ang,2.91)) for dx,ang in ((0,-29),(.17,-29),(.26,-13),(.08,-13))]
        _dir=Vector((0,-.03,.03))
        sheet("orange",pts,_dir)
    for x,y,sc in [(-3.71,-1.25,1),(2.02,-1.18,-1)]:
        b.begin("Capstan | axle pedestals")
        pts=[(x-.41,y-.19,-1.51),(x+.46,y-.19,-1.51),(x+.25,y-.19,-.43),(x+.10,y-.19,-.13),
             (x-.21,y-.19,-.16),(x-.45,y-.19,-.61)]
        sheet("verd",pts,(0,-.36,0))
        beam("gun",(x,y,-.33),(x+.13,.08,.38),.27,.30)

    b.begin("Capstan | projecting service subframe")
    for x in (-3.83,1.79):
        lathe("rust",(x,-.33,-.19),(x,-2.14,-.19),[(.23,0),(.23,.56),(.34,.65),(.34,1.29),(.24,1.48),(.24,1.59)],10)
        box("verd",(x,-1.50,-.70),(.62,.51,1.09),.15)
        cyl("oxide",(x,-1.75,-.30),(x,-1.89,-.30),.29)
        cyl("steel",(x,-1.88,-.30),(x,-1.95,-.30),.16,8)
    beam("gun",(-5.42,-1.48,-1.08),(2.58,-1.52,-1.11),.39,.29)
    beam("faded",(-5.39,-1.59,-.92),(2.53,-1.60,-.96),.24,.10)
    kit["pipe"](b,"verd",[(-5.46,-1.65,-1.34),(-3.19,-1.69,-1.51),(-2.84,-1.67,-1.67),
                     (1.65,-1.63,-1.68),(2.15,-1.58,-1.49)],.14,bend=.18,collars="rust")
    for x in (-4.96,1.04):
        box("rustdk",(x,-1.72,-.91),(.52,.19,.15),.025)
        box("win",(x,-1.826,-.91),(.36,.02,.055),.009)
    b.begin("Gearbox | belt trims and exposed mast")
    for x in (2.91,3.10,3.29):
        sheet("orange",[(x,-1.80,1.22),(x+.10,-1.82,1.22),(x+.19,-1.75,1.48),(x+.09,-1.75,1.48)],(0,-.022,.01))
    for x in (3.41,4.03,5.68):
        cyl("rust",(x,-1.75,1.48),(x,-1.84,1.48),.057,8)
    sheet("chalk",[(3.30,-.84,2.03),(3.72,-.85,2.01),(3.85,-.68,2.025),(3.73,-.56,2.03),(3.40,-.58,2.04)],(0,0,.033))
    sheet("oxide",[(5.05,-1.02,2.015),(5.52,-.97,2.025),(5.58,-.85,2.031),(5.39,-.89,2.030),(5.31,-.81,2.036)],(0,0,.031))
    b.begin("Capture jaw | swivel and split beak")
    with b.push(kit["T"](*knots[-1])@kit["R"]("Z",-55)@kit["R"]("X",19)):
        lathe("oxide",(-.14,0,0),(1.21,0,0),[(.18,0),(.28,.12),(.29,.45),(.22,.54),(.21,.79),(.36,.89),(.37,1.10)],12)
        box("gun",(1.05,0,.03),(.74,.69,.43),.15)
        for s in (-1,1):
            face=[(.80,s*.22),(1.18,s*.58),(1.84,s*.67),(2.35,s*.43),(2.70,s*.08),
                  (2.50,s*.11),(2.21,s*.20),(2.06,s*.17),(1.99,s*.30),(1.73,s*.29),
                  (1.62,s*.37),(1.33,s*.30),(1.18,s*.15)]
            h["deck_plate"]("rust",face,.035,.35)
            h["deck_plate"]("chalk",[(x,y*.91) for x,y in face],.23,.14)
            for dx in (0,.20):
                h["deck_plate"]("orange",[(1.26+dx,s*.33),(1.39+dx,s*.35),(1.34+dx,s*.55),(1.21+dx,s*.52)],.324,.035)
            cyl("steel",(1.08,s*.30,.27),(1.08,s*.30,.39),.13,8)
    b.begin("Blown casing cover")
    with b.push(kit["T"](7.21,-2.18,.12)@kit["R"]("X",62)@kit["R"]("Z",-24)):
        h["deck_plate"]("chalk",kit["chamfered"](1.14,1.38,.29),0,.14)
        for x in (-.21,.03,.26):
            h["deck_plate"]("orange",[(x,-.23),(x+.105,-.23),(x+.19,.19),(x+.08,.19)],.095,.026)
