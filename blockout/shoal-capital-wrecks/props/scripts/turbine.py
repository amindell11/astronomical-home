"""Ruptured turbine gearbox and generator still joined by their splined shaft."""
import math
from mathutils import Matrix, Vector

VIEW = (.64,-1,.43)


def build(h):
    with h["b"].push(Matrix.Scale(1.07,4)):
        _assembly(h)


def _assembly(h):
    b,kit=h["b"],h["kit"]
    beam,box=h["beam"],h["box"]
    kit["PALETTE"].update(burnished="#BA8959", race="#7B5B45", bearing="#DAA45B",
                          tooth="#958B7D", winding="#BA744C", winding_light="#D68D5F")
    def polar(x,r,angle):
        a=math.radians(angle)
        return Vector((x,r*math.sin(a),r*math.cos(a)))
    def loft(mat,rings):
        b.emit(mat,*kit["loft"](rings))
    def annular(mat,start,end,profile,n=32):
        steps=max(1,math.ceil((end-start)*n/360))
        loft(mat,[[polar(x,r,start+(end-start)*k/steps) for x,r in profile] for k in range(steps+1)])
    def rim(mat,x0,x1,r0,r1,start=0,end=360,n=32):
        bevel=min(.095,(r1-r0)*.18,(x1-x0)*.16)
        annular(mat,start,end,[(x0,r0+bevel),(x0,r1-bevel),(x0+bevel,r1),(x1-bevel,r1),
                (x1,r1-bevel),(x1,r0+bevel),(x1-bevel,r0),(x0+bevel,r0)],n)
    def cyl(mat,p,q,r,sides=12):
        kit["can"](b,mat,p,q,[(r,0),(r,(Vector(q)-Vector(p)).length)],sides)
    def axial(mat,profile,n=24):
        kit["can"](b,mat,(0,0,0),(1,0,0),[(r,x) for x,r in profile],n)
    def tube(mat,path,r):
        kit["tube"](b,mat,path,r,sides=8,smooth=3)
    def point_on_skin(x,a,r):
        # The backing tapers and twists into the long fracture on its outboard face.
        delta=max(0,(-x-10)/9)
        return polar(x,r-.42*delta,a+delta*5.5) + Vector((0,-.51*delta,.65*delta))
    def backing_tile(mat,outline,r,depth):
        top=[point_on_skin(x,a,r) for x,a in outline]
        below=[point_on_skin(x,a,r-depth) for x,a in outline]
        kit["thicken"](b,mat,top,below,[tuple(range(len(top)))])
    def barrel_tile(mat,outline,r,depth):
        top=[polar(x,r,a) for x,a in outline]
        below=[polar(x,r-depth,a) for x,a in outline]
        kit["thicken"](b,mat,top,below,[tuple(range(len(top)))])

    b.begin("Split casing | hoop frames")
    for x,first,last,rad in [(-14.4,-175,32,11.12),(-10.35,-168,43,11.26),(-5.94,-156,32,11.0)]:
        rim("rust",x-.29,x+.29,rad-.9,rad-.72,first,last,52)
        rim("girder",x-.15,x+.15,rad-.73,rad-.14,first+1,last-.7,52)
        rim("oxide",x-.32,x+.32,rad-.18,rad+.02,first-.5,last+.6,52)
    b.begin("Split casing | torn longitudinal stringers")
    for j,a in enumerate((-169,-148,-120,-94,-69,-45,-24,1,23,36)):
        x0=(-15.9,-16.65,-17.3,-16.67,-16.2,-17.8,-17.55,-17.87,-16.95,-16.43)[j]
        x1=(-3.15,-4.86,-4.53,-5.67,-4.42,-4.03,-2.87,-3.64,-3.91,-4.50)[j]
        for rr,w,d,mat in [(11.06,.25,.31,"girder"),(11.32,.39,.10,"rust")]:
            steps=[x0,-13.66,-10.3,-8.10,-6.12,x1]
            for k,(lo,hi) in enumerate(zip(steps,steps[1:])):
                p=point_on_skin(lo,a+(-1.2 if k==0 else 0),rr)
                q=point_on_skin(hi,a+(1.35 if k==4 else 0),rr+(.16 if k in (0,4) else 0))
                beam(mat,p,q,w,d)

    # The strip is mostly gone alongside the bearing; two broad plates still turn over the crown.
    plating=[(-169,-151,-16.4,-11.3,"faded"),(-167,-148,-11.1,-6.4,"verd"),
             (-150,-130,-16.9,-12.1,"verd"),(-149,-130,-12.0,-8.1,"verd"),(-148,-134,-7.9,-5.3,"faded"),
             (-129,-110,-16.6,-13.3,"chalk"),(-130,-116,-13.1,-10.2,"chalk"),(-126,-119,-10.1,-6.3,"oxide"),
             (-99,-86,-15.7,-13.3,"verd"),(-92,-77,-13.2,-11.6,"faded"),
             (-77,-60,-16.2,-12.8,"chalk"),(-74,-57,-12.65,-9.3,"chalk"),(-66,-55,-9.14,-6.5,"faded"),
             (-55,-33,-17.0,-13.2,"verd"),(-55,-34,-13.03,-9.35,"verd"),(-53,-32,-9.20,-5.12,"verd"),
             (-32,-12,-17.25,-13.6,"faded"),(-32,-13,-13.45,-8.9,"chalk"),(-31,-12,-8.75,-5.3,"chalk"),
             (-12,7,-16.30,-12.3,"chalk"),(-12,8,-12.15,-8.38,"chalk"),(-12,9,-8.2,-4.73,"faded"),
             (9,24,-15.3,-12.6,"oxide"),(9,26,-12.4,-8.18,"chalk"),(11,22,-8.04,-4.2,"chalk")]
    for j,(aa,bb,l,r,mat) in enumerate(plating):
        b.begin("Split casing | shell panel %02d"%(j+1))
        damaged=l<-14 or r>-6.1
        if damaged:
            outline=[(l,aa+.28),(r-.20,aa+.3),(r+.37,aa+2.00),(r+.08,aa+3.52),
                     (r+.78,aa+4.61),(r+.28,aa+6),(r+.38,bb-3),(r-.22,bb-.35),
                     (l+.40,bb-.35),(l-.52,bb-.05),(l-.08,bb-2.36),(l-.74,bb-3.85),
                     (l-.41,bb-5.17),(l-.82,bb-6.03)]
        else:
            outline=[(l,aa+.3),(r-.12,aa+.26),(r+.02,aa+2.44),(r-.10,bb-.31),
                     (l+.18,bb-.26),(l-.04,bb-2.17)]
        backing_tile(mat,outline,11.57+(j%3)*.055,.24)
        if j%4==1:
            x=l+(r-l)*.26
            backing_tile("oxide",[(x,aa+1),(x+.7,aa+1.16),(x+1.21,aa+2.39),(x+.46,aa+2.24),
                                 (x+.38,aa+3.36),(x+.15,aa+2.8)],11.79,.07)
    b.begin("Crescent | inclined radial bracing")
    for a in (-147,-120,-87,-55,-22,10):
        for x in (-11.25,-7.4):
            p=polar(x,10.8,a);q=polar(-6.45,7.66,a+7)
            beam("rust",p,q,.44,.63)
    for x,lo,hi in [(-7.82,-183,-36),(-6.17,-164,61)]:
        rim("girder",x-.43,x+.43,8.05,8.76,lo,hi,42)
    b.begin("Rotor | annular web")
    rim("rustdk",-7.36,-5.47,5.44,7.73,-161,171,48)
    rim("gun",-6.85,-5.00,5.73,7.37,-160,170,48)
    for a in range(-150,180,28):
        p0,p1=polar(-6.34,2.75,a-4),polar(-6.14,6.72,a+5)
        beam("oxide",p0,p1,.66,1.02)
    rim("steeldk",-5.95,-4.61,5.76,7.31,-153,170,50)
    b.begin("Rotor | outside ring teeth")
    for j in range(30):
        angle=-157+j*11.1
        base=angle-3.9;end=angle+3.9
        profile=[(-5.99,6.81),(-5.99,7.69),(-5.76,7.90),(-4.37,7.90),(-4.17,7.68),(-4.17,6.84)]
        annular("tooth" if j%6 else "faded",base,end,profile,64)
    b.begin("Rotor | outer guard slabs")
    for j,(a,c) in enumerate([(-160,-140),(-137,-121),(-118,-96),(-93,-72),(-70,-49),(-46,-24),(-21,-4),(0,22),(27,39)]):
        annular("oxide" if j%3 else "faded",a,c,[(-8.45,8.16),(-8.38,8.80),(-7.97,9.07),
                (-5.81,9.07),(-5.34,8.75),(-5.40,8.15)],52)
    b.begin("Rotor | hub and roller race")
    axial("steeldk",[(-8.90,2.13),(-8.26,3.26),(-7.53,3.70),(-5.84,3.76),(-5.63,3.56),(-4.57,3.52)],32)
    for mat,xa,xb,ri,ro in [("race",-5.05,-3.91,2.22,3.77),("burnished",-4.12,-3.63,3.29,3.71),
                             ("gun",-3.95,-3.03,2.19,2.64),("burnished",-3.23,-2.88,2.20,2.65)]:
        rim(mat,xa,xb,ri,ro,n=40)
    for j in range(22):
        pos=polar(-3.82,2.95,j*360/22)
        q=pos+Vector((1,0,0))
        kit["can"](b,"bearing",pos,q,[(.18,-.24),(.31,-.18),(.36,-.03),(.33,.16),(.21,.28),(.08,.32)],10)
    b.begin("Drive | bare splined transmission")
    axial("steeldk",[(-5.0,1.90),(-3.15,1.96),(-2.64,1.69),(7.41,1.69),(7.71,1.84)],28)
    for j in range(16):
        a=j*22.5
        rim("tooth" if j%4==1 else "steel",-2.92,7.29,1.655,1.86,a-5.14,a+5.14,n=60)
    for x in (5.80,6.20,6.88):
        rim("race" if x>6.0 else "burnished",x,x+.28,1.69,2.13,n=32)
    b.begin("Generator | bearing cheeks and thrust collars")
    for x in (7.20,9.72,16.81,18.22):
        code="oxide" if x in (7.20,18.22) else "girder"
        annular(code,0,360,[(x-.30,2.22),(x-.30,3.17),(x-.13,3.49),(x+.36,3.49),
                             (x+.53,3.22),(x+.53,2.19)],12)
    rim("burnished",7.17,7.59,1.74,2.78,n=24)
    axial("rustdk",[(7.74,2.11),(8.01,2.60),(17.78,2.60),(18.54,2.27)],16)
    for a in (25,90,147,208,267,318):
        beam("gun",polar(7.39,3.16,a),polar(18.55,3.16,a),.40,.43)
    b.begin("Generator | copper coils and bus connections")
    for j,a in enumerate((-127,-100,-73,-45,17,55)):
        r=2.74
        y,z=polar(0,r,a).yz
        p0=Vector((8.13,y,z));p1=Vector((17.90,y,z))
        cyl("race",p0,p1,.40,14)
        path=[]
        for k in range(33*8+1):
            t=k/(33*8)
            ph=math.tau*k/8
            path.append(Vector((8.62+8.54*t,y+.405*math.cos(ph),z+.405*math.sin(ph))))
        kit["tube"](b,"winding" if j%2 else "winding_light",path,.102,sides=6,smooth=0)
        for xs in (8.10,17.20):
            lathe_end=Vector((xs,y,z))
            kit["can"](b,"burnished",lathe_end,p1+Vector((1,0,0)),[(.40,0),(.49,.11),(.49,.30),(.42,.39)],12)
    b.begin("Generator | interrupted shell and rails")
    for j,(a,c) in enumerate([(-170,-132),(-52,-24),(-24,9),(36,77),(77,116),(117,151),(152,188)]):
        if j==1:
            panes=[(8.0,10.10),(15.60,18.10)]
        elif j==0:
            panes=[(7.69,11.60),(11.73,15.39),(15.51,18.27)]
        elif j==2:
            panes=[(7.90,10.92),(11.06,14.76),(14.89,18.00)]
        else:
            panes=[(7.84,12.58),(12.73,18.03)]
        for k,(l,r) in enumerate(panes):
            col=("chalk","verd","faded","verd","chalk")[(j+k)%5]
            edge=[(l,a+.35),(r-.09,a+.40),(r+.27,a+1.8),(r-.05,a+3.7),(r+.05,c-.4),
                  (l+.49,c-.45),(l+.34,c-2.3),(l+.1,c-1.38),(l-.11,c-4.20)]
            if j==0:
                edge=[(l,a+.7),(r-.13,a+.7),(r+.03,c-4.8),(r-.36,c-1.31),(r-.73,c-2.22),
                      (r-.94,c+.7),(l+.52,c-.73),(l+.33,c-3.68),(l+.09,c-2.94)]
            barrel_tile(col,edge,3.54,.17)
    b.begin("Generator | octagonal end cap")
    axial("gun",[(18.52,2.65),(18.91,2.67),(19.27,2.10),(19.41,1.74)],10)
    rim("oxide",18.67,19.07,2.27,2.96,n=10)
    axial("rust",[(19.19,1.45),(19.51,1.28),(19.59,1.25)],10)
    axial("faded",[(19.59,.86),(19.69,.81)],8)
    for a in (-104,-72,-40):
        cyl("steel",polar(18.80,2.60,a),polar(19.02,2.60,a),.13,8)
    for x in (9.33,16.55):
        barrel_tile("rustdk",[(x-.55,-139),(x+.55,-139),(x+.55,-129),(x-.55,-129)],3.67,.16)
        barrel_tile("win",[(x-.37,-136),(x+.37,-136),(x+.37,-132),(x-.37,-132)],3.74,.08)
    b.begin("Crescent | exposed maintenance fittings")
    for a,lo,hi in [(-135,-14.1,-7.45),(-91,-14.0,-8.35),(-53,-14.0,-9.65)]:
        x=(lo+hi)/2
        center=polar(x,10.37,a)
        box("girder",center,(hi-lo,1.46,.45),.15)
        for xx in (lo+.46,hi-.46):
            p=Vector((xx,center.y-.49,center.z+.16))
            beam("rust",p,p+Vector((0,0,.63)),.092,.09)
        yy,zz=center.y-.49,center.z+.78
        beam("orange",(lo+.46,yy,zz),(hi-.46,yy,zz),.070,.070)
        box("gun",(x,yy,center.z-.13),(.91,.20,.36),.06)
        box("win",(x,yy-.12,center.z-.10),(.66,.07,.11),.028)
    b.begin("Crescent | pressure bottle cradle")
    box("gun",(-9.24,-9.58,-4.91),(3.40,.31,2.62),.15)
    for x in (-10.14,-8.41):
        axis=Vector((0,-.12,1)).normalized()
        p=Vector((x,-10.79,-6.88))
        kit["can"](b,"faded",p,p+axis,[(.23,0),(.47,.12),(.64,.33),(.70,.60),
                   (.70,2.36),(.62,2.66),(.39,2.92),(.23,2.98)],16)
        kit["can"](b,"burnished",p+axis*2.90,p+axis*3.36,[(.28,0),(.31,.06),(.29,.22),(.20,.28)],8)
        for d in (.63,2.16):
            cyl("gun",p+d*axis,p+(d+.21)*axis,.735,16)
            cyl("burnished",p+(d+.045)*axis,p+(d+.125)*axis,.752,16)
            mount=p+(d+.10)*axis
            beam("rustdk",mount+Vector((0,.62,0)),mount+Vector((0,1.40,.1)),.27,.29)
    box("girder",(-9.26,-10.32,-6.98),(3.63,1.70,.27),.15)
    b.begin("Crescent | flanged coolant return")
    elbow=[(-15.44,-10.49,.76),(-15.44,-11.71,.66),(-15.41,-12.10,.44),
           (-15.15,-12.34,.21),(-14.59,-12.40,.08),(-12.94,-12.39,.07),
           (-12.27,-12.40,-.14),(-11.91,-12.34,-.65),(-11.80,-12.31,-1.40),
           (-11.68,-12.12,-3.27),(-11.54,-11.70,-5.18),(-11.58,-11.33,-5.77),
           (-11.87,-10.84,-6.11),(-12.11,-10.31,-6.18)]
    tube("verd",elbow,.66)
    for a,c in ((0,1),(4,5),(8,9),(10,11),(12,13)):
        p,q=Vector(elbow[a]),Vector(elbow[c])
        d=(q-p).normalized()
        mid=p.lerp(q,.42)
        cyl("rustdk",mid-d*.13,mid+d*.14,.72,14)
        cyl("burnished",mid-d*.07,mid+d*.055,.745,14)
    for j in (0,-1):
        p=Vector(elbow[j]);d=(Vector(elbow[1 if j==0 else -2])-p).normalized()
        kit["can"](b,"rust",p-d*.26,p+d*.28,[(.82,0),(.84,.12),(.85,.22),(.68,.40)],12)
    b.begin("Crescent | bottle service lamp")
    box("gun",(-9.26,-10.48,-3.49),(1.18,.48,.34),.09)
    box("win",(-9.26,-10.74,-3.46),(.77,.060,.11),.025)
