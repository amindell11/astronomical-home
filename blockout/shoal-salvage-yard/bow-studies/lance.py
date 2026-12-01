"""Offset armored lance for the salvage monitor."""
from mathutils import Vector


def build(h):
    b, kit = h["b"], h["kit"]
    armor, beam, box, axle = (h[k] for k in ("armor","beam","box","tube_axis"))

    # Each section carries its own port and starboard extents across the swept blade.
    def section(x,inside,outside,z,height):
        span=outside-inside
        return [Vector((x,inside+.18*span,z+height*.86)),
                Vector((x,outside-.23*span,z+height)),
                Vector((x,outside-.045*span,z+height*.49)),
                Vector((x,outside,z-height*.11)),
                Vector((x,outside-.14*span,z-height*.72)),
                Vector((x,inside+.32*span,z-height)),
                Vector((x,inside+.06*span,z-height*.49)),
                Vector((x,inside,z+height*.24))]

    def module(mat,stations):
        rings=[section(*row) for row in stations]
        b.emit(mat,*kit["loft"](rings))
        return rings

    def tile(mat,a,c,i,j,up=.025):
        lift=Vector((0,0,up))
        armor(mat,[p+lift for p in (a[i],c[i],c[j],a[j])],.064)

    b.begin("Lance | armored bulkhead and transfer beam")
    module("gun",[(-10.33,-1.86,2.09,-.19,.92),(-9.76,-2.85,2.66,-.20,1.23),
                  (-8.38,-2.76,2.85,-.12,1.47),(-7.17,-2.31,3.04,-.04,1.57),
                  (-5.76,-2.12,3.37,.04,1.67)])
    armor("rust",[(-9.96,-1.50,.49),(-9.60,-2.39,.66),(-8.53,-2.46,1.03),
                   (-7.25,-1.93,1.37),(-7.52,-.58,1.30),(-8.58,-.68,1.16)],.12)
    armor("verd",[(-9.90,.49,.81),(-8.71,.18,1.23),(-6.13,.33,1.69),
                   (-6.13,2.41,1.69),(-7.64,2.35,1.42),(-8.93,1.68,1.20)],.14)

    b.begin("Lance | swept armored spar")
    stations=[(-17.77,4.44,4.85,.02,.26),(-17.12,4.10,5.06,.06,.41),
              (-15.20,3.57,5.14,.11,.60),(-14.89,3.14,5.18,.11,.72),
              (-13.03,2.70,5.13,.15,.80),(-12.73,2.43,4.73,.16,.93),
              (-11.17,1.52,4.58,.20,.98),(-10.75,.78,4.42,.22,1.13),
              (-9.36,-.02,4.06,.25,1.22),(-7.78,-.23,3.60,.31,1.38),
              (-6.38,-.20,3.06,.31,1.46)]
    ribs=module("gun",stations)
    for i in range(len(ribs)-1):
        left,right=ribs[i],ribs[i+1]
        a=[u.lerp(v,.025) for u,v in zip(left,right)]
        c=[u.lerp(v,.973) for u,v in zip(left,right)]
        tile(("faded","chalk","oxide","verd","rust","verd","verd","oxide","verd","gun")[i],a,c,0,1,.081)
        tile("faded" if i<4 else "gun",a,c,1,2,.045)
        tile("oxide" if i in (2,6,7) else "steel",a,c,7,0,.042)
    b.begin("Lance | sacrificial chisel")
    armor("chalk",[(-17.83,4.46,.22),(-17.76,4.85,.30),(-17.13,4.87,.50),
                   (-16.24,4.89,.59),(-16.22,4.71,.56),(-17.32,4.50,.40)],.074)
    b.begin("Lance | shoulder collars")
    for first,last in [(6,7),(8,9)]:
        a,c=ribs[first],ribs[last]
        end=[]
        for t in (.13,.39):
            ring=[u.lerp(v,t) for u,v in zip(a,c)]
            center=sum(ring,Vector())/len(ring)
            end.append([center+(p-center)*1.12 for p in ring])
        b.emit("rustdk",*kit["loft"](end))
        tile("faded" if first==6 else "steel",*end,0,1,.023)
    b.begin("Lance | diagonal load flanges")
    for z in (-.06,.51):
        points=[(-11.80,1.79,z),(-10.59,.84,z+.06),(-9.04,-.12,z+.24),(-7.15,-.85,z+.43)]
        for a,c in zip(points,points[1:]):
            beam("oxide" if z<0 else "gun",a,c,.28,.28)
    b.begin("Lance | faded identification stripe")
    for i in (3,4,5):
        a,c=ribs[i],ribs[i+1]
        left=[u.lerp(v,.065) for u,v in zip(a,c)]
        right=[u.lerp(v,.89) for u,v in zip(a,c)]
        top=Vector((0,0,.125))
        armor("orange",[left[0].lerp(left[1],.19)+top,right[0].lerp(right[1],.19)+top,
                        right[0].lerp(right[1],.30)+top,left[0].lerp(left[1],.30)+top],.034)

    b.begin("Port shoulder | sheared mounting carriage")
    socket=[(-9.65,-2.34),(-9.41,-3.74),(-8.85,-4.23),(-8.05,-4.17),
            (-7.34,-3.15),(-7.10,-1.98),(-8.43,-1.76)]
    h["deck_plate"]("gun",socket,-.48,.48)
    armor("oxide",[(-9.50,-2.35,.02),(-9.38,-3.01,.11),(-8.24,-3.17,.44),
                   (-7.34,-2.62,.63),(-7.15,-2.00,.79),(-8.58,-1.91,.40)],.21)
    for s,points in enumerate([
        [(-7.91,-3.81,-.14),(-8.84,-3.88,-.16),(-9.60,-3.79,-.37),(-10.22,-3.94,-.42)],
        [(-8.08,-3.23,-.20),(-8.91,-3.18,-.14),(-9.78,-3.08,-.04),(-10.75,-3.26,.01)]]):
        for p,q in zip(points,points[1:]):
            beam("girder",p,q,.17,.28)
            beam("steel",Vector(p)+(Vector((0,0,.14))),Vector(q)+Vector((0,0,.14)),.25,.05)
    armor("verd",[(-9.24,-3.75,-.09),(-9.73,-3.75,-.18),(-9.79,-3.95,-.26),
                  (-9.94,-3.97,-.31),(-9.89,-4.08,-.32),(-9.50,-4.13,-.22),(-9.39,-4.01,-.15)],.063)
    b.begin("Port shoulder | fire control director")
    axle("rustdk",(-8.38,-2.43,.31),(0,0,1),[(.54,0),(.60,.22),(.51,.36)],10)
    with b.push(h["T"](-8.38,-2.43,.85) @ h["R"]("Z",-19)):
        box("gun",(0,0,0),(.95,1.03,.47),.14)
        box("faded",(.04,.04,.26),(.89,.90,.14),.11)
        for yy in (-.22,.17):
            box("steeldk",(-.477,yy,.085),(.095,.25,.15),.025)
