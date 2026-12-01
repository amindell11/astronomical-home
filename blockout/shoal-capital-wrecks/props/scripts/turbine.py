"""Ruptured turbine gearbox and generator still joined by their splined shaft."""
import math
from mathutils import Matrix, Vector

VIEW = (.64,-1,.43)


def build(h):
    h["kit"]["INK"] = .024
    with h["b"].push(Matrix.Scale(.310,4) @ Matrix.Rotation(math.radians(-24),4,"Y")):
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
    for x,first,last,rad in [(-14.4,-148,-39,11.12),(-10.35,-164,-26,11.26),(-5.94,-154,-58,11.0)]:
        rim("rust",x-.29,x+.29,rad-.9,rad-.72,first,last,52)
        rim("girder",x-.15,x+.15,rad-.73,rad-.14,first+1,last-.7,52)
        rim("oxide",x-.32,x+.32,rad-.18,rad+.02,first-.5,last+.6,52)
    b.begin("Split casing | torn longitudinal stringers")
    for a,x0,x1 in [(-151,-15.46,-6.90),(-132,-15.86,-4.68),(-106,-14.35,-4.86),(-81,-15.40,-7.96),
                    (-61,-13.12,-5.62),(-42,-14.84,-9.64)]:
        for rr,w,d,mat in [(11.06,.31,.38,"girder"),(11.32,.45,.14,"rust")]:
            joins=[x for x in (-13.2,-10.2,-8.1,-6.1) if x0 < x < x1]
            steps=[x0,*joins,x1]
            for k,(lo,hi) in enumerate(zip(steps,steps[1:])):
                p=point_on_skin(lo,a-1.2*(k==0),rr)
                q=point_on_skin(hi,a+1.5*(k+2==len(steps)),rr+.18*(k==0))
                beam(mat,p,q,w,d)

    b.begin("Split casing | surviving armor")
    backing_tile("chalk",[(-16.5,-154),(-12.0,-153),(-8.8,-149),(-6.86,-148),(-7.04,-142),
                           (-7.72,-143),(-7.34,-137),(-7.91,-135),(-8.03,-128),(-12.72,-128),
                           (-13.38,-130),(-15.63,-130),(-15.26,-135),(-16.40,-136)],11.61,.31)
    backing_tile("verd",[(-15.38,-126),(-12.72,-128),(-8.39,-125),(-7.79,-121),(-8.31,-118),
                          (-8.12,-115),(-10.18,-116),(-10.58,-111),(-11.10,-113),
                          (-13.48,-109),(-13.70,-114),(-15.74,-113)],11.66,.31)
    backing_tile("faded",[(-13.01,-94),(-11.59,-93),(-11.83,-87),(-11.39,-85),
                           (-11.78,-82),(-12.24,-80),(-12.33,-83),(-13.18,-81)],11.59,.26)
    backing_tile("verd",[(-15.93,-79),(-12.12,-78),(-8.31,-77),(-8.58,-68),(-9.10,-69),
                          (-9.02,-61),(-11.75,-57),(-13.04,-60),(-14.97,-57),(-14.57,-63),
                          (-15.84,-64)],11.64,.33)
    backing_tile("chalk",[(-12.95,-58),(-10.22,-56),(-10.02,-50),(-9.22,-49),
                           (-9.59,-46),(-10.25,-47),(-10.34,-42),(-11.88,-45),(-12.97,-40)],11.72,.27)

    b.begin("Split casing | swept fractured end")
    # A bent stringer pulls one tapering strip out and back across the break.
    stations=[(-11.9,-10.0,4.6,3.55),(-15.0,-10.45,3.9,3.84),
              (-17.8,-9.72,3.6,3.02),(-20.15,-8.20,3.52,2.22),(-23.15,-5.48,4.01,.37)]
    for ratio in (-.44,.35):
        path=[Vector((x,y+ratio*w,z-.26-abs(ratio)*.62)) for x,y,z,w in stations]
        for left,right in zip(path,path[1:]):
            beam("girder",left,right,.33,.45)
            beam("oxide",left+Vector((0,0,.22)),right+Vector((0,0,.22)),.46,.13)
    for j,mat in [(0,"chalk"),(1,"chalk"),(2,"verd"),(3,"faded")]:
        x,y,z,w=stations[j];xx,yy,zz,ww=stations[j+1]
        pts=[(x-.09,y-.44*w,z-.09),(xx+.12,yy-.44*ww,zz-.08),
             (xx+.05,yy+.06*ww,zz+.21),(xx-.24,yy+.15*ww,zz+.17),
             (xx+.16,yy+.40*ww,zz-.02),(x-.13,y+.45*w,z-.03),(x+.19,y+.09*w,z+.25)]
        h["armor"](mat,pts,.22)
    for j,(delta,rot,mat,outline) in enumerate([
        ((-.7,2.38,2.21),14,"chalk",[(-14.23,-35),(-11.31,-34),(-11.61,-30),(-10.57,-29),
          (-11.22,-24),(-12.33,-22),(-12.77,-18),(-15.14,-21),(-14.64,-25),(-15.36,-27)]),
        ((.4,.94,1.4),-11,"verd",[(-8.51,-31),(-7.02,-29),(-7.29,-24),(-7.94,-25),(-8.84,-23)])]):
        b.begin("Split casing | loose cheek %d"%(j+1))
        center=point_on_skin(outline[0][0],outline[0][1],11.59)
        with b.push(Matrix.Translation(Vector(delta)+center) @ Matrix.Rotation(math.radians(rot),4,"Y") @ Matrix.Translation(-center)):
            backing_tile(mat,outline,11.59,.23)
    b.begin("Crescent | inclined radial bracing")
    for a in (-147,-120,-86,-58):
        for x in (-11.25,-7.4):
            p=polar(x,10.8,a);q=polar(-6.45,7.66,a+7)
            beam("rust",p,q,.44,.63)
    for x,lo,hi in [(-7.82,-174,-54),(-6.17,-161,-31)]:
        rim("girder",x-.43,x+.43,8.05,8.76,lo,hi,42)
    b.begin("Rotor | annular web")
    rim("rustdk",-7.36,-5.47,5.44,7.73,-161,171,48)
    rim("gun",-6.85,-5.00,5.73,7.37,-160,170,48)
    for a in range(-150,180,28):
        p0,p1=polar(-6.34,2.75,a-4),polar(-6.14,6.72,a+5)
        beam("oxide",p0,p1,.66,1.02)
    rim("steeldk",-5.95,-4.61,5.76,7.31,-153,170,50)
    b.begin("Rotor | outside ring teeth")
    for j in range(22):
        angle=-157+j*15.15
        base=angle-5.55;end=angle+5.55
        profile=[(-5.99,6.81),(-5.99,7.69),(-5.76,7.90),(-4.37,7.90),(-4.17,7.68),(-4.17,6.84)]
        annular("tooth" if j%6 else "faded",base,end,profile,64)
    b.begin("Rotor | outer guard slabs")
    for j,(a,c) in enumerate([(-160,-140),(-137,-121),(-118,-96),(-93,-72),(-70,-49),(-46,-30)]):
        annular("oxide" if j%3 else "faded",a,c,[(-8.45,8.16),(-8.38,8.80),(-7.97,9.07),
                (-5.81,9.07),(-5.34,8.75),(-5.40,8.15)],52)
    b.begin("Rotor | hub and roller race")
    axial("steeldk",[(-8.90,2.13),(-8.26,3.26),(-7.53,3.70),(-5.84,3.76),(-5.63,3.56),(-4.57,3.52)],32)
    for mat,xa,xb,ri,ro in [("race",-5.05,-3.91,2.22,3.77),("burnished",-4.12,-3.63,3.29,3.71),
                             ("gun",-3.95,-3.03,2.19,2.64),("burnished",-3.23,-2.88,2.20,2.65)]:
        rim(mat,xa,xb,ri,ro,n=40)
    for j in range(16):
        pos=polar(-3.82,2.95,j*360/16)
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
    for a in (67,123,174,215,272):
        beam("gun",polar(7.39,3.16,a),polar(18.55,3.16,a),.40,.43)
    b.begin("Generator | copper coils and bus connections")
    for j,a in enumerate((-108,-75,-38,-4,27)):
        r=2.74
        y,z=polar(0,r,a).yz
        p0=Vector((8.13,y,z));p1=Vector((17.90,y,z))
        cyl("race",p0,p1,.47,14)
        path=[]
        for k in range(13*9+1):
            t=k/(13*9)
            ph=math.tau*k/9
            path.append(Vector((8.62+8.54*t,y+.505*math.cos(ph),z+.505*math.sin(ph))))
        kit["tube"](b,"winding" if j%2 else "winding_light",path,.235,sides=8,smooth=0)
        for xs in (8.10,17.20):
            lathe_end=Vector((xs,y,z))
            kit["can"](b,"burnished",lathe_end,p1+Vector((1,0,0)),[(.40,0),(.49,.11),(.49,.30),(.42,.39)],12)
    b.begin("Generator | interrupted shell and rails")
    for j,(a,c,panes) in enumerate([
        (-174,-118,[(7.69,13.86),(14.02,18.27)]),
        (-116,-64,[(7.79,8.78),(16.96,18.05)]),
        (-52,31,[(7.88,8.73)]),
        (45,86,[(8.01,12.53),(12.73,17.92)]),
        (87,131,[(7.84,16.81)]),(132,185,[(7.83,12.13),(12.48,17.99)])]):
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
