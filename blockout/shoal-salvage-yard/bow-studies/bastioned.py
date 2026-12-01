"""Armored siege bow for the stripped Shoal warship."""
from mathutils import Vector


def build(h):
    b, kit = h["b"], h["kit"]
    armor, beam, box = h["armor"], h["beam"], h["box"]

    def loft(color, rings):
        b.emit(color, *kit["loft"](rings))

    def tile(color, points, inset):
        points = list(map(Vector, points))
        kit["thicken"](b, color, points, [p - Vector(inset) for p in points],
                       [tuple(range(len(points)))])

    # A short wedge joins the original rising shoulders; plate breaks expose its dark shell.
    cross = [(0,.96),(.61,.92),(1,.36),(.98,-.46),(.65,-.88),(0,-1),
             (-.65,-.88),(-.98,-.46),(-1,.36),(-.61,.92)]
    sections = [(-17.54,1.85,1.10,-.13),(-16.68,2.82,1.65,-.09),
                (-14.48,3.57,2.04,-.06),(-11.50,3.90,2.23,-.09),
                (-8.75,3.82,2.28,-.08),(-6.77,3.58,2.30,-.04),(-4.42,4.72,2.75,.02)]
    rings = [[Vector((x,y*w,z*d+dz)) for y,z in cross] for x,w,d,dz in sections]
    b.begin("Siege forecastle | keel casting")
    loft("gun",rings)
    colors = ("oxide","verd","faded","verd","gun","oxide","rust","faded","verd","verd")
    for j,(r0,r1) in enumerate(zip(rings,rings[1:])):
        b.begin("Siege forecastle | skirt course %d"%(j+1))
        for i in range(len(cross)):
            k=(i+1)%len(cross)
            poly=[r0[i],r1[i],r1[k],r0[k]]
            mid=sum(poly,Vector())/4
            normal=Vector((0,mid.y,mid.z+.10)).normalized()
            if j==2 and i==7:
                continue
            color=colors[(i+2*j)%len(colors)]
            pts=[p.lerp(mid,.035)+normal*.074 for p in poly]
            tile(color,pts,normal*.14)
    b.begin("Siege forecastle | exposed port belt laminations")
    for i,z in enumerate((-.41,-.08,.27,.56)):
        beam("rust" if i%2 else "steeldk",(-14.24,-3.60,z),(-11.70,-3.90,z+.04),.15,.13)
    for x,y in ((-13.89,-3.64),(-12.54,-3.79),(-11.82,-3.85)):
        beam("girder",(x,y,-.75),(x+.17,y,.76),.14,.13)

    # A wide eight-faced drum sits across the wedge, sunk low enough to share the bow silhouette.
    cx=-13.32
    octagon=[(-1,-.40),(-.43,-1),(.43,-1),(1,-.41),(1,.41),(.43,1),(-.43,1),(-1,.40)]
    def ring(rx,ry,z,dx=0):
        return [Vector((cx+dx+x*rx,y*ry,z)) for x,y in octagon]
    b.begin("Siege drum | socket and recessed belt")
    loft("rustdk",[ring(4.17,3.63,.44),ring(4.34,3.89,.82),ring(4.30,3.91,1.14),
                   ring(3.99,3.61,1.33),ring(3.99,3.61,1.74),ring(4.32,3.87,2.01)])
    lower=ring(4.34,3.95,.81)
    upper=ring(4.28,3.90,1.11)
    for i in range(8):
        j=(i+1)%8
        mid=(lower[i]+lower[j])*.5
        nrm=Vector((mid.x-cx,mid.y,0)).normalized()
        tile("oxide" if i in (1,4,6) else "gun",
             [lower[i].lerp(lower[j],.014)+nrm*.07, lower[j].lerp(lower[i],.014)+nrm*.07,
              upper[j].lerp(upper[i],.014)+nrm*.07, upper[i].lerp(upper[j],.014)+nrm*.07],nrm*.1)
    # The open horizontal joint follows the three forward faces.
    for i in (0,6,7):
        j=(i+1)%8
        for a in (.13,.77):
            start=ring(4.03,3.67,1.32)[i].lerp(ring(4.03,3.67,1.32)[j],a)
            beam("steel",start,start+Vector((.055,0,.44)),.12,.15)
    b.begin("Siege drum | faceted glacis")
    foot=ring(4.31,3.96,1.79)
    shoulder=ring(4.37,3.98,2.14)
    crown=ring(3.06,2.79,3.26,.31)
    loft("gun",[foot,shoulder,crown])
    face_mats=["verd","faded","verd","oxide","faded","verd","oxide","faded"]
    for i,(color,front) in enumerate(zip(face_mats,shoulder)):
        j=(i+1)%8
        low0,low1=front.lerp(shoulder[j],.019),shoulder[j].lerp(front,.019)
        high0,high1=crown[i].lerp(crown[j],.019),crown[j].lerp(crown[i],.019)
        center=(front+shoulder[j])*.5
        nrm=Vector((center.x-cx,center.y,2.2)).normalized()
        def surface(t,v):
            return low0.lerp(low1,t).lerp(high0.lerp(high1,t),v)+nrm*.095
        if i==0:
            path=[(.0,.02),(.36,.02),(.44,.24),(.51,.18),(.55,.40),(.65,.35),(.70,.18),(.83,.16),(.86,.03),
                  (1,.03),(1,.98),(.0,.98)]
        else:
            path=[(0,.02),(1,.02),(1,.98),(0,.98)]
        tile(color,[surface(t,v) for t,v in path],nrm*.11)
        if i in (0,6,7):
            for lo,hi in ((.09,.37),(.43,.64),(.67,.93)):
                if i==0 and lo>.4:
                    continue
                tile("orange",[surface(t,v)+nrm*.034 for t,v in
                               ((lo,.49),(hi,.49),(hi-.035,.60),(lo+.02,.60))],nrm*.026)
        if i in (1,5,7):
            tile("rust",[surface(t,v)+nrm*.04 for t,v in ((.11,.88),(.27,.89),(.26,.79),
                        (.23,.77),(.23,.65),(.18,.71),(.17,.78),(.11,.82))],nrm*.034)
    b.begin("Siege drum | segmented crown")
    inner=ring(1.66,1.54,3.42,.36)
    for i in range(8):
        j=(i+1)%8
        points=[crown[i].lerp(crown[j],.017),crown[j].lerp(crown[i],.017),
                inner[j].lerp(inner[i],.017),inner[i].lerp(inner[j],.017)]
        armor(("verd","faded","verd","oxide","gun","faded","oxide","verd")[i],
              [p+Vector((0,0,.07)) for p in points],.11)
    loft("rustdk",[inner,[p+Vector((0,0,.16)) for p in inner]])
    cap=ring(1.53,1.42,3.66,.36)
    armor("verd",cap,.11)
    armor("faded",[(-13.49,-.94,3.75),(-13.10,-.94,3.75),(-13.10,-.28,3.75),
                   (-13.23,-.17,3.75),(-13.15,-.12,3.75),(-13.15,.90,3.75),(-13.49,.90,3.75)],.045)
    b.begin("Siege forecastle | sloping aft terraces")
    for s in (-1,1):
        p=[(-10.62,s*.58,2.10),(-10.16,s*2.19,2.09),(-8.54,s*3.37,1.73),
           (-6.78,s*3.26,1.82),(-5.82,s*2.92,2.17),(-6.84,s*1.37,2.50)]
        armor("verd" if s==1 else "faded",p,.21)
        armor("oxide",[(-9.92,s*.54,2.33),(-9.43,s*1.42,2.40),(-7.83,s*2.08,2.48),
                       (-6.19,s*2.04,2.67),(-6.46,s*.62,2.63)],.15)
    box("gun",(-8.24,0,2.28),(3.08,1.10,.44),.23)
    for x in (-9.11,-8.71,-8.31,-7.91,-7.51):
        beam("steel",(x,-.40,2.52),(x+.12,.40,2.54),.15,.08)
