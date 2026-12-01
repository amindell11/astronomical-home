"""A torn ventral fin, its cast mounting shoe and a loose piece of outer skin."""
from math import radians
from mathutils import Matrix, Vector

VIEW = (.38,-1,1.05)


def build(h):
    b,kit=h["b"],h["kit"]
    box,bar,axle=h["box"],h["beam"],h["tube_axis"]
    kit["INK"]=.031
    def skin(material, corners, thickness):
        outer=[Vector(p) for p in corners]
        inner=[p-Vector(thickness) for p in outer]
        kit["thicken"](b,material,outer,inner,[tuple(range(len(outer)))])

    def flange(a,c,width):
        bar("rustdk",a,c,width,.34)
        edge=Vector((0,-.16,0))
        bar("oxide",Vector(a)+edge,Vector(c)+edge,width+.11,.10)

    def side(x,z):
        return -1.33+.042*x-.12*z

    def plate(material,profile,lift=.0):
        skin(material,[(x,side(x,z)-lift,z) for x,z in profile],(0,-.13,0))

    with b.push(Matrix.Rotation(radians(-26),4,"X")):
        top=[(-7.4,1.33),(-5.55,3.35),(-2.1,3.77),(2.6,3.91),(6.55,3.98),(9.3,3.72)]
        sill=[(-5.9,-3.16),(-2.45,-2.55),(1.7,-1.40),(5.2,.24),(7.35,1.94),(9.82,2.83)]
        b.begin("Keel | longitudinal spars and bulkhead knees")
        for face in (-1,1):
            def at(xz):
                x,z=xz
                return (x,side(x,z) if face==-1 else 1.06-.065*x-.07*z,z)
            for edge in (top,sill):
                for a,c in zip(edge,edge[1:]):
                    flange(at(a),at(c),.32 if edge is top else .45)
            for i in range(5):
                a=at(sill[i])
                tip=at(top[i+1])
                flange(a,tip,.40 if i<3 else .28)
                # Riveted knee plates follow each spar where it meets the bottom chord.
                x,y,z=a
                skin("rust",[(x-.26,y-.12,z-.12),(x+.64,y-.12,z+.14),
                             (x+.41,y-.12,z+.55),(x+.09,y-.12,z+.76),(x-.19,y-.12,z+.32)],(0,-.08,0))
                for dx,dz in ((0,.13),(.19,.4)):
                    axle("steel",(x+dx,y-.20,z+dz),(0,-1,0),[(.07,0),(.08,.06)],8)
            for ix in (1,3):
                flange(at(top[ix]),at(sill[ix+1]),.23)
        for x,z in top[1:]+sill[:-1]:
            bar("girder",(x,side(x,z),z),(x,1.07-.065*x-.07*z,z),.22,.31)
        for a,c in zip(sill[:3],sill[1:4]):
            for dy in (-.65,.47):
                bar("gun",(a[0],dy,a[1]-.20),(c[0],dy,c[1]-.20),.16,.15)

        b.begin("Keel | staggered upper armor and ripped near cheek")
        skins=[
            ("faded",[(-7.8,1.1),(-6.91,2.31),(-5.59,3.64),(-4.37,3.79),(-4.53,2.53),(-5.64,1.8),(-5.57,1.51),(-6.45,1.29),(-6.72,.90),(-6.68,1.2)]),
            ("verd",[(-6.69,1.48),(-5.65,2.04),(-4.57,2.50),(-4.34,3.79),(-2.00,3.98),(-1.66,3.54),(-2.13,2.05),(-2.88,1.46),(-3.14,1.50),(-3.72,.83),(-4.30,.96),(-4.83,.66),(-5.03,.95),(-5.62,.58),(-5.90,.82),(-6.83,.40)]),
            ("chalk",[(-2.01,2.10),(-1.55,3.55),(-.68,3.92),(2.56,4.1),(2.17,3.44),(1.41,3.10),(1.50,2.93),(.97,3.0),(.08,2.65),(-.58,2.73),(-1.20,2.22),(-1.42,2.44)]),
            ("verd",[(2.28,3.46),(2.72,4.11),(6.65,4.14),(7.55,3.94),(6.59,3.51),(5.97,3.55),(5.31,3.21),(4.68,3.36),(4.29,3.14),(3.58,3.33),(2.46,3.10)]),
            ("faded",[(6.79,4.11),(9.46,3.94),(9.91,3.65),(9.10,3.72),(8.68,3.48),(8.31,3.59),(7.80,3.40),(7.15,3.50)])]
        for material,outline in skins:
            plate(material,outline,.28)
        plate("verd",[(-7.65,1.17),(-6.50,1.96),(-5.72,1.98),(-4.87,1.51),(-5.08,.69),(-5.56,.20),(-5.47,-.13),(-5.98,-.39),(-6.15,-.99),(-6.39,-.77),(-6.79,-1.35),(-6.67,-.58),(-7.14,-.04),(-7.10,.46)],.32)
        plate("gun",[(-6.92,-1.23),(-6.52,-.76),(-6.14,-1.17),(-5.66,-.79),(-5.38,-1.71),(-5.62,-2.94),(-6.29,-3.43),(-6.09,-2.65),(-6.59,-2.24)],.17)
        plate("faded",[(-6.42,-3.29),(-5.72,-2.64),(-4.42,-2.37),(-4.73,-2.73),(-4.95,-2.65),(-5.21,-3.15),(-5.95,-3.48)],.27)
        plate("verd",[(-2.57,-2.69),(-2.10,-2.43),(.59,-1.59),(.91,-1.69),(.40,-1.93),(.39,-2.10),(-.37,-2.12),(-.87,-2.49),(-1.72,-2.61),(-2.29,-2.93)],.22)
        for i in range(3):
            x=-5.28+i*.32
            plate("orange",[(x,1.28+i*.12),(x+.17,1.36+i*.12),(x+.42,2.19+i*.12),(x+.23,2.14+i*.12)],.315)
        for i,(a,c) in enumerate(zip(top,top[1:])):
            ax,az=a;cx,cz=c
            skin(("chalk","verd","faded","verd","faded")[i],
                 [(ax,side(ax,az)-.16,az+.14),(cx-.07,side(cx,cz)-.16,cz+.14),
                  (cx+.24,.73-.055*cx,cz+.22),(ax+.24,1.05-.055*ax,az+.22)],(0,0,.14))

        b.begin("Keel | service conduit and vent cowling")
        for a,c in zip(sill[:4],sill[1:5]):
            p=Vector((a[0],-.06,a[1]+.12));q=Vector((c[0],-.06,c[1]+.12))
            d=(q-p).normalized()
            axle("verd",p,d,[(.18,0),(.18,(q-p).length)],12)
            axle("oxide",p.lerp(q,.46),d,[(.235,0),(.235,.13)],10)
        box("gun",(-2.9,.08,4.01),(2.83,.82,.46),.21)
        for x in (-3.9,-3.58,-3.26,-2.94,-2.62):
            bar("steel",(x,-.31,4.51),(x+.10,.32,4.54),.135,.12)
        kit["pipe"](b,"verd",[(-2.97,.55,4.09),(-2.62,.71,4.42),(-.83,.71,4.44),(-.57,.62,3.99)],.115,bend=.15,collars="rust")
        b.begin("Keel | recessed pump bay and thrust rod")
        for a,c in [((-5.90,-.18,-2.68),(-4.87,-.18,.77)),((-4.87,-.18,.77),(-4.02,-.18,1.64))]:
            d=Vector(c)-Vector(a)
            axle("rustdk",a,d.normalized(),[(.41,0),(.44,.13),(.31,.28),(.30,d.length-.22),(.41,d.length-.14),(.41,d.length)],12)
        axle("steel",(-4.90,-.18,.53),(.33,0,1),[(.20,0),(.20,1.04),(.27,1.08)],12)
        for x,z in [(-5.70,-2.38),(-5.49,-1.71),(-5.28,-1.03)]:
            axle("verd",(x,-.18,z),(.29,0,1),[(.37,0),(.37,.29)],12)
        for i in range(2):
            y=.17+i*.24
            kit["pipe"](b,"oxide",[(-6.02,y,-2.82),(-5.52,y,-2.19),(-5.08,y,-.91),(-4.48,y,-.38),(-4.02,y,.93)],.083,bend=.14,collars="steel")
        for a,c in zip(sill[:4],sill[1:5]):
            x,z=a;xx,zz=c
            skin("gun",[(x,-1.40,z-.12),(xx,-1.1,zz-.12),(xx+.05,-1.14,zz-.49),(x+.08,-1.41,z-.60)],(0,-.16,0))
            for t in (.19,.61):
                px=x+(xx-x)*t; pz=z+(zz-z)*t
                box("oxide",(px,-1.40+.16*t,pz-.32),(.47,.16,.31),.055)
        b.begin("Keel | dorsal equipment fairing")
        box("rustdk",(-2.46,.03,3.96),(3.85,1.45,.72),.29)
        box("verd",(-2.32,.02,4.30),(3.27,1.49,.32),.24)
        box("gun",(-2.46,-.75,4.02),(2.54,.17,.36),.08)
        for x in (-3.29,-3.00,-2.71,-2.42,-2.13,-1.84):
            box("steel",(x,-.87,4.03),(.12,.14,.25),.02)
        for x in (-.86,-.43):
            box("oxide",(x,.04,4.39),(.18,.34,.36),.05)
        for x in (-1.2,2.5,5.8):
            bar("oxide",(x,-1.1,3.75),(x+.13,.70,4.13),.19,.14)
        b.begin("Keel | forked trailing stringers")
        for y,z,end in [(-.69,3.43,11.0),(.36,3.02,11.55)]:
            flange((7.55,y,z-.25),(9.35,y,z),.17)
            flange((9.35,y,z),(end,y+.25,z+.46),.12)
        for y in (-1.16,.63):
            flange((-5.86,y,-2.94),(-6.70,y-.19,-3.85),.23)
            bar("gun",(-6.70,y-.19,-3.85),(-7.18,y-.27,-4.11),.14,.14)

    b.begin("Mount | detached four-pin socket")
    with b.push(Matrix.Translation((-12.35,-1.95,-1.0))@Matrix.Rotation(radians(-15),4,"Z")@Matrix.Rotation(radians(19),4,"X")):
        box("rustdk",(0,0,0),(1.84,2.69,3.0),.44)
        box("verd",(-.35,-.02,.12),(1.51,2.78,2.69),.42)
        for z in (-.92,.85):
            for y in (-.82,.85):
                axle("oxide",(.71,y,z),(1,0,0),[(.37,0),(.36,.26),(.23,.32),(.22,.95),(.14,1.06)],12)
                axle("steel",(1.37,y,z),(1,0,0),[(.254,0),(.254,.13)],12)
        for z in (-.78,.67):
            axle("steel",(-1.05,.22,z),(-1,0,0),[(.48,0),(.46,.13),(.35,.16)],12)
            axle("rustdk",(-1.21,.22,z),(-1,0,0),[(.31,0),(.30,.035)],12)
        box("gun",(-.16,-.05,1.50),(.85,.93,.13),.15)
        for y in (-.28,0,.28):
            box("oxide",(-.16,y,1.57),(.62,.11,.08),.035)
        for y in (-.95,.95):
            box("gun",(.95,y,.05),(.21,.37,1.05),.07)
            for z in (-.40,.42):
                axle("steel",(1.05,y,z),(1,0,0),[(.10,0),(.10,.065)],8)
        for z in (-1.08,.99):
            box("oxide",(-.29,-1.25,z),(1.33,.35,.17),.06)
        kit["pipe"](b,"verd",[(-.73,-1.15,-.66),(-.73,-1.55,-.64),(-.41,-1.65,-.90),(.66,-1.64,-.90),(.76,-1.18,-.91)],.14,bend=.15,collars="rust")
        for y in (-.85,.73):
            box("faded",(-.01,y,1.39),(1.67,.31,.21),.075)
        box("gun",(-.14,-1.37,.05),(1.01,.13,.63),.07)
        for z in (-.11,.12):
            box("win",(-.14,-1.46,z),(.67,.04,.05),.016)
    b.begin("Keel | drifting lower armor")
    with b.push(Matrix.Translation((1.65,-4.05,-2.50))@Matrix.Rotation(radians(18),4,"Z")@Matrix.Rotation(radians(14),4,"X")):
        outline=[(-2.54,-.50),(-2.15,.43),(-.94,.87),(.97,.70),(2.37,.34),(1.40,.12),(1.55,-.05),(.85,-.08),(.43,-.31),(-.41,-.37),(-.71,-.58),(-1.46,-.51),(-1.77,-.76)]
        h["deck_plate"]("verd",outline,0,.16)
        h["deck_plate"]("faded",[(-2.18,.23),(-.94,.86),(-.22,.80),(-.63,.11),(-1.24,-.14),(-1.58,-.06),(-1.77,-.24)],.095,.046)
