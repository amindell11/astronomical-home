"""Three-berth emergency launch rack, occupied capsule and dislodged carriage."""
import math
from mathutils import Vector


VIEW=(-.52,-1,.43)


def build(h):
    b,kit=h["b"],h["kit"]
    T,R=h["T"],h["R"]
    box,beam,axle=h["box"],h["beam"],h["tube_axis"]
    kit["PALETTE"].update(rescue_ochre="#E0A542",rescue_shadow="#AD7034",canopy="#373E4C")

    def part(s):
        b.begin("Lifeboat rack | "+s)

    def p(x,phi,r):
        a=math.radians(phi)
        half=math.pi/12
        fac=math.cos(half)/math.cos((a+half)%(2*half)-half)
        return Vector((x,.50+r*math.cos(a)*fac,.28+r*math.sin(a)*fac))

    def arc(mat,x,ri,ro,width,a0,a1):
        count=max(2,math.ceil((a1-a0)/10))
        angles=sorted({a0+(a1-a0)*j/count for j in range(count+1)} |
                      {15+30*j for j in range(-10,11) if a0<15+30*j<a1})
        rings=[]
        for a in angles:
            rings.append([p(x-width/2,a,ri+.07),p(x-width/2+.07,a,ri),p(x+width/2-.07,a,ri),
                          p(x+width/2,a,ri+.07),p(x+width/2,a,ro-.10),
                          p(x+width/2-.10,a,ro),p(x-width/2+.10,a,ro),p(x-width/2,a,ro-.10)])
        b.emit(mat,*kit["loft"](rings))

    def shell(mat,xa,xb,a0,a1,r,edge=None):
        n=max(7,math.ceil((a1-a0)/4));upp=[];low=[];faces=[]
        for j in range(n+1):
            t=j/n
            a=a0+(a1-a0)*t
            end=xa+.16*t
            if edge:
                at=t*(len(edge)-1)
                k=min(int(at),len(edge)-2)
                end+=edge[k]+(at-k)*(edge[k+1]-edge[k])
            for s in (0,.18,.61,1):
                x=end+(xb+.13*t-end)*s
                lift=(1-s)**3*(.19 if edge else .01)
                upp.append(p(x,a,r+lift));low.append(p(x,a,r-.13+lift))
        for j in range(n):
            for k in range(3):
                m=j*4+k;faces.append((m,m+1,m+5,m+4))
        kit["thicken"](b,mat,upp,low,faces)

    def patch(mat,coords,r):
        hi=[p(x,a,r+.035) for x,a in coords];lo=[p(x,a,r-.018) for x,a in coords]
        kit["thicken"](b,mat,hi,lo,[tuple(range(len(hi)))])

    part("Load frames")
    frame_x=(-8.61,-2.95,2.67,8.31)
    for i,x in enumerate(frame_x):
        arc("girder",x,2.99,3.89,.49,-143 if i in (0,3) else -128,118 if i!=0 else 93)
        arc("faded" if i in (1,3) else "oxide",x-.23,2.94,3.33,.15,-131,103 if i else 77)
        arc("gun",x+.23,3.32,3.89,.13,-131,111)
    for a,xa,xb in [(120,-10.11,8.76),(84,-10.8,9.23),(53,-10.36,9.19),
                     (13,-9.84,8.75),(-48,-10.47,9.31),(-98,-11.14,9.12),(-125,-11.60,9.10)]:
        beam("girder",p(xa,a,3.61),p(xb,a,3.61),.25,.32)
        beam("rust",p(xa+.12,a,3.79),p(xb-.12,a,3.79),.38,.095)

    part("Three recessed berths")
    for i,(xl,xr) in enumerate(zip(frame_x,frame_x[1:])):
        cx=(xl+xr)/2
        for lo,hi in [(-92,-58),(-57,-23),(-22,20),(21,54),(55,85)]:
            shell("steeldk" if lo<0 else "gun",xl+.21,xr-.24,lo,hi,3.42)
        for x in (cx-1.74,cx+1.46):
            arc("steel",x,3.27,3.42,.10,-69,61)
        box("gun",(cx,1.12,-2.26),(4.98,2.99,.44),.26)
        box("steel",(cx,-.57,-2.12),(5.13,2.29,.27),.19)
        box("rustdk",(cx,-1.66,-2.33),(5.23,.42,.40),.11)
        for dx in (-1.96,1.96):
            box("oxide",(cx+dx,-1.48,-1.88),(.44,.63,.57),.09)
            box("faded",(cx+dx,-1.66,-1.60),(.53,.54,.17),.06)
            beam("girder",(cx+dx,-1.65,-2.20),(cx+dx,-.64,-3.12),.18,.20)
        for dx in (-1.47,1.46):
            box("gun",(cx+dx,-.06,-1.91),(.27,2.68,.18),.06)
            box("tan",(cx+dx,-.03,-1.81),(.095,2.24,.048),.018)
            for y in (-.84,.37):
                box("oxide",(cx+dx,y,-1.79),(.37,.23,.115),.027)
        for dx in (-.45,-.03,.39):
            h["deck_plate"]("orange",[(cx+dx,-1.53),(cx+dx+.21,-1.53),(cx+dx+.31,-.93),
                                      (cx+dx+.1,-.93)],-1.97,.045)
        part("Latch sockets")
        for dx,z in [(-1.46,-.13),(1.60,.25)]:
            x=cx+dx
            box("rustdk",(x,3.65,z),(.77,.22,1.00),.12)
            axle("steel",(x,3.54,z),(0,-1,0),[(.34,0),(.34,.15),(.27,.19)],10)
            axle("slate",(x,3.335,z),(0,-1,0),[(.22,0),(.22,.054)],8)
            for side in (-1,1):
                box("oxide",(x+side*.24,3.26,z),(.11,.24,.30),.035)
        box("rustdk",(cx,2.15,2.36),(1.49,.68,.52),.11)
        box("win",(cx,1.789,2.37),(.85,.039,.12),.025)
        beam("girder",(cx,-.47,3.75),(cx,-1.08,3.01),.27,.31)
        box("gun",(cx,-1.07,2.98),(1.27,.49,.39),.09)
        box("win",(cx,-1.332,2.97),(.69,.035,.097),.019)
        kit["tube"](b,"rustdk",[(cx-.49,2.01,2.29),(cx-.96,2.31,1.78),(cx-1.07,2.65,1.22),
                                 (cx-.77,2.92,1.15),(cx-.38,3.12,1.54)],.065,smooth=3)
        part("Three recessed berths")
    part("Patched roof and back shell")
    offsets=[0,.14,-.36,.15,-.28,-1.08,-.78,-.99,.04]
    for j,(lo,hi,tiles) in enumerate([
        (92,122,[(-9.3,-5.13,"chalk"),(-5.04,-.83,"verd"),(-.73,3.59,"verd"),(3.72,6.04,"faded"),(6.14,8.91,"verd")]),
        (63,91,[(-9.76,-5.67,"verd"),(-5.58,-1.95,"faded"),(-1.85,2.36,"verd"),(2.45,6.55,"chalk"),(6.68,9.04,"verd")]),
        (32,62,[(-8.88,-4.47,"rust"),(-4.35,-.65,"verd"),(-.55,3.92,"verd"),(4.04,7.24,"faded"),(7.35,9.15,"rust")]),
        (0,31,[(-9.24,-5.73,"verd"),(-5.62,-.64,"gun"),(-.52,3.16,"verd"),(3.27,8.82,"oxide")]),
        (-39,-1,[(-9.15,-4.85,"rust"),(-4.75,.81,"verd"),(.94,5.46,"rust"),(5.6,8.81,"verd")]),
        (-77,-40,[(-9.48,-3.2,"gun"),(-3.08,1.79,"oxide"),(1.91,8.94,"gun")])]):
        for k,(xa,xb,mat) in enumerate(tiles):
            shell(mat,xa,xb,lo,hi,3.96+.035*((j+k)%2),offsets[j:]+offsets[:j] if not k else None)
    for a,x in [(114,-6.2),(82,-3.58),(51,1.38),(92,7.71),(26,5.3),(109,4.03)]:
        patch("rust",[(x,a),(x+.40,a-1.8),(x+.71,a-1.1),(x+.81,a-2.3),
                      (x+.79,a+.56),(x+.48,a+1.74),(x+.39,a+.82),(x+.11,a+2.09)],4.01)
    for x in (3.02,3.60,4.18):
        patch("orange",[(x,85),(x+.35,85),(x+.45,99),(x+.10,99)],4.02)
    part("Shattered forward hood")
    for xa,xb,hi,mat in [(-9.75,-7.05,128,"chalk"),(-6.30,-4.43,129,"verd"),
                          (-3.10,-2.40,140,"oxide"),(-2.29,.57,128,"verd"),
                          (1.98,3.42,132,"faded"),(3.53,6.34,135,"faded"),(6.46,8.95,145,"verd")]:
        shell(mat,xa,xb,121.5,hi,4.02,[.15,-.29,.10,.36,.07,.59,.17] if xa<2 else None)
    for x in (-8.61,-2.95,2.67,8.31):
        arc("rustdk",x,3.52,3.87,.25,101,135 if x>0 else 129)
    part("Roof service hood and coolant return")
    kit["shell"](b,"rustdk",[(.11,1.43,.39,.11,4.28),(.43,1.69,.71,.18,4.36),(2.51,1.45,.64,.16,4.39)])
    box("verd",(1.46,0,4.76),(2.11,1.36,.18),.14)
    box("steeldk",(1.42,-.83,4.39),(1.54,.12,.34),.056)
    for x in (1.06,1.66):
        box("win",(x,-.912,4.47),(.42,.05,.079),.018)
    kit["pipe"](b,"verd",[p(3.05,63,4.07),p(4.01,63,4.41),p(6.34,68,4.46),
                           p(6.99,84,4.48),p(7.01,108,4.48),p(7.12,116,4.03)],.22,bend=.19,collars="oxide")
    for x in (-4.15,-3.45):
        kit["pipe"](b,"gun",[p(x,71,4.01),p(x,72,4.32),p(x,88,4.32),p(x,90,4.04)],.13,bend=.10)

    part("Occupied bay rescue capsule")
    with b.push(T(-5.69,-.27,-1.20) @ R("Z",32)):
        kit["shell"](b,"rescue_shadow",[(-2.44,.48,.53,.15,-.09),(-2.08,1.15,.92,.20,-.03),
            (-1.38,1.58,1.16,.26,.02),(-.68,1.76,1.43,.27,.07),(1.53,1.67,1.39,.26,.09),
            (2.17,1.19,1.02,.24,.07)])
        kit["shell"](b,"rescue_ochre",[(-2.42,.46,.25,.064,.08),(-2.02,1.12,.53,.14,.22),
            (-1.36,1.54,.76,.16,.30),(-.65,1.71,.93,.21,.37),(1.46,1.63,.94,.22,.37),
            (2.10,1.18,.69,.16,.27)])
        h["armor"]("canopy",[(-1.92,-.43,.52),(-1.98,.34,.48),(-1.36,.52,.70),(-1.29,-.51,.71)],.065)
        for y in (-.20,.11):
            h["armor"]("chalk",[(-2.37,y,.285),(-2.36,y+.13,.285),(-2.04,y+.14,.525),(-2.04,y,.525)],.035)
        for side in (-1,1):
            strip=[(-2.36,side*.14,.25),(-2.33,side*.27,.26),(-1.98,side*.29,.49),(-1.97,side*.13,.49)]
            h["armor"]("chalk",strip,.034)
            y=side*.82
            beam("gun",(-.84,y,-.12),(1.45,y,-.12),.13,.14)
            beam("rescue_shadow",(-.60,y,.52),(.87,y,.52),.060,.083)
        box("rescue_shadow",(.54,.01,.85),(.97,.69,.16),.13)
        box("rescue_ochre",(.51,.01,.96),(.70,.48,.095),.09)
        h["armor"]("rescue_shadow",[(-.68,-.65,.813),(-.61,-.68,.815),(-.40,-.21,.859),
                                    (-.42,.52,.840),(-.49,.55,.842),(-.48,-.20,.862)],.028)
        for x in (-.19,.04):
            box("chalk",(x,-.828,.27),(.096,.037,.31),.009)
        # A release clamp captures the stern; two padded shoes hold the nearer flank.
        for y in (-.82,.82):
            side=1 if y>0 else -1
            beam("oxide",(1.58,y+side*.20,-.78),(1.58,y+side*.13,.42),.28,.35)
            beam("faded",(1.58,y+side*.13,.42),(1.58,y-side*.21,.91),.28,.28)
            box("gun",(1.58,y-side*.20,.90),(.37,.20,.16),.045)
        for x in (-1.02,.42):
            beam("gun",(x,-1.18,-.80),(x,-.91,-.10),.22,.24)
            box("faded",(x,-.91,-.10),(.30,.22,.28),.05)

    part("Loose launch cradle")
    with b.push(T(5.87,-7.25,-2.01) @ R("Z",-17) @ R("Y",-13) @ R("X",12)):
        h["deck_plate"]("rustdk",[(-2.62,-1.11),(1.98,-1.08),(2.39,-.78),(2.26,1.07),(-2.30,1.10)],0,.28)
        h["deck_plate"]("steel",[(-2.28,-.93),(2.12,-.88),(2.07,.84),(-2.21,.87)],.20,.14)
        for y in (-.98,.87):
            beam("girder",(-3.54,y,-.36),(2.76,y,-.34),.21,.30)
            beam("oxide",(-3.76,y,-.20),(2.47,y,-.18),.30,.075)
        for x in (-2.12,1.88):
            path=[(x,-1.08,.10),(x,-.79,.36),(x,.58,.45),(x,1.07,.79),(x,1.34,1.46),(x,1.30,2.09)]
            for a,c in zip(path,path[1:]):
                beam("oxide",a,c,.44,.35)
                beam("gun",Vector(a)+Vector((0,-.14,.14)),Vector(c)+Vector((0,-.14,.14)),.33,.20)
            box("faded",(x,1.26,2.01),(.51,.47,.30),.06)
            box("faded",(x,-.98,.31),(.51,.43,.31),.07)
            yz=[(-.83,.14),(.62,.37),(1.18,.70),(1.44,1.47),(1.37,2.04),(1.15,1.98),
                (1.14,1.52),(.89,.96),(.44,.70),(-.75,.51)]
            plate=[Vector((x-.21,y,z)) for y,z in yz]
            kit["thicken"](b,"faded",plate,[v+Vector((.42,0,0)) for v in plate],
                           [tuple(range(len(plate)))])
        for dx in (-.67,-.14,.40):
            h["deck_plate"]("orange",[(dx,-.71),(dx+.30,-.71),(dx+.45,-.03),(dx+.14,-.03)],.294,.036)
    part("Free piece of launch fairing")
    with b.push(T(11.02,-6.49,.30) @ R("X",18) @ R("Y",-22) @ R("Z",19)):
        h["deck_plate"]("verd",[(-1.21,-.66),(-.72,-.62),(-.76,-.92),(-.43,-.79),(.77,-.64),
            (1.28,-.31),(1.03,.48),(.48,.41),(.37,.70),(-.76,.60),(-.63,.22),(-.98,.39)],.0,.16)
        for x in (.28,.57):
            h["deck_plate"]("orange",[(x,-.39),(x+.15,-.39),(x+.24,.12),(x+.09,.12)],.10,.032)
