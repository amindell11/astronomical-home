from geometry import *


def lanterns():
    t=[Vector((x,.46*sin(x*.55),-.28+.7*(x/6.6)**2)) for x in [-6.6,-5.4,-4.1,-2.7,-1.3,.2,1.6,3,4.4,5.6,6.6]]
    pipe("Suspension cable",t,.064,PATCH)
    for i in [1,2,3,4,6,7,8,9]:
        p=t[i]
        side=1 if i%2 else -1
        q=p+Vector((.13,side*(.38+.11*(i%3)),-.27))
        rod("Lamp drop",p,q,.045,IRON)
        with at(*q):
            disk("Lamp foot",0,0,-.37,.22,.14,IRON,8)
            disk("Lantern glass",0,0,-.25,.26,.43,LIGHT,8)
            arc("Cage crown",0,0,.15,.31,.21,.13,mat=IRON,n=8)
            disk("Upper lens",0,0,.15,.205,.072,LIGHT,8)
            for j in range(4):
                a=j*pi/2
                rod("Lamp cage",(.26*cos(a),.26*sin(a),-.28),(.26*cos(a),.26*sin(a),.22),.033,IRON,5)
    for p in [t[0],t[-1]]:
        arc("Cable shackle",p.x+(.19 if p.x>0 else -.19),p.y,p.z-.045,.26,.16,.1,mat=HULL,n=12)


def buoy_a():
    disk("Beacon drum",0,0,-.48,.56,.88,HULL,12)
    arc("Impact ring",0,0,-.08,.88,.71,.19,mat=IRON,n=12)
    for i in range(3):
        with at(angle=120*i+15):
            plate("Radial marker fin",[(.42,-.17),(1.37,-.38),(1.66,-.18),(1.16,.09),(.45,.24)],-.08,.23,PATCH)
            box("Fin strap",.75,0,.16,.39,.18,.10,IRON)
    for j in range(3):
        with at(angle=j*120+15):
            pipe("Beacon lamp guard",[(.51,0,.20),(.44,0,.76),(.24,0,.92),(.02,0,.94)],.068,IRON,8)
    arc("Lens retaining ring",0,0,.36,.42,.26,.14,mat=PATCH,n=24)
    disk("Beacon lens",0,0,.38,.30,.36,LIGHT,10)
    disk("Lens cap",0,0,.73,.17,.09,HULL,8)


def buoy_b():
    with at(0,0,0,-12):
        tank("Spar float",-.15,0,0,2.23,.47)
        rod("Axial aerial",(.74,0,0),(1.65,0,.31),.078,PATCH)
        rod("Strobe", (1.41,0,.23),(1.64,0,.31),.12,LIGHT)
        for s in [-1,1]:
            rod("Daymark strut",(-.88,s*.20,.02),(-1.2,s*.75,.24),.072,IRON)
            plate("Swallowtail daymark",[(-1.25,s*.73),(-.48,s*1.04),(.29,s*1.14),(-.27,s*.75),(-1.0,s*.50)],.15,.15,PATCH)
        with at(-.70,0,.33,-13):
            turned("Reflector bowl",Vector((0,0,0)),Vector((0,0,1)),Vector((1,0,0)),Vector((0,1,0)),
                   [(0,.19),(.15,.20),(.22,.31),(.35,.49),(.43,.57),(.47,.55),(.39,.44),(.30,.28),(.24,.10)],PATCH,32)
            rod("Reflector feed",(0,0,.22),(0,0,.55),.074,IRON)
            disk("Feed head",0,0,.52,.13,.13,HULL)
        disk("Access lid",-.35,0,.43,.22,.08,IRON)


def banner():
    rod("Salvaged signal staff",(-2.43,-1.78,-.14),(-2.43,1.66,.07),.16,HULL,12)
    for y in [-.92,.92]:
        rod("Clamped hinge sleeve",(-2.43,y-.24,.01),(-2.43,y+.24,.01),.24,IRON,12)
        box("Hinge leaf",-2.06,y,.03,.84,.39,.23,PATCH)
    # Broad overlapped sheets and rolled returns take the load; fine rivets belong in the bake.
    plates=[
        ([(-1.93,-1.13),(.38,-1.13),(.22,-.39),(-.05,.04),(-1.93,.12)],.05,HULL),
        ([(-1.94,.02),(-.08,-.11),(.32,-.42),(.82,1.12),(-1.74,1.25),(-1.94,.99)],.16,PATCH),
        ([(-.05,-.12),(.25,-1.14),(1.63,-1.10),(2.23,-.80),(2.14,.12),(.42,.32)],.21,HULL),
        ([(.19,-.04),(2.13,-.03),(2.65,.32),(2.42,.89),(1.79,1.17),(.62,1.15)],.31,HULL)]
    for outline,z,mat in plates:
        plate("Riveted flag plate",outline,z,.15,mat)
    a=[(1.63,-1.1,.21),(2.23,-.8,.21),(2.55,-1.16,-.22),(2.00,-1.40,-.14)]
    solid("Bent lower corner",a,[(x,y,z+.15) for x,y,z in a],PATCH)
    b=[(2.42,.89,.31),(2.65,.32,.31),(2.92,.37,.65),(2.76,.89,.73)]
    solid("Folded upper return",b,[(x,y,z+.15) for x,y,z in b],PATCH)
    for y in [-.77,.70]:
        rod("Rear stiffening channel",(-1.91,y,-.04),(2.17,y,.19),.13,IRON,5)
    for x,y,z in [(-1.62,-.63,.20),(-1.6,.53,.31),(.40,-.73,.37),(.76,.77,.47)]:
        box("Sheet splice cleat",x,y,z,.52,.27,.16,PATCH)
    arc("Staff mooring eye",-2.43,-1.80,-.19,.36,.21,.19,mat=IRON,n=24)


def cargo():
    for x,y,z,l,w,h in [(-.68,-.53,0,1.62,1.25,1.10),(.87,-.41,-.04,1.19,1.43,1.07),(-.56,.62,.01,1.72,.96,1.04),(.80,.67,-.04,1.24,.82,.85),(.12,.05,.74,1.78,1.13,.71)]:
        crate(x,y,z,l,w,h)
    # Each rope crosses the crown, then turns under the load into the same sling.
    for s in [-1,1]:
        for k in range(-3,4):
            path=[]
            for i in range(17):
                y=-1.25+i*2.5/16
                x=k*.58+s*.67*y
                if abs(x)>1.62:continue
                z=.60+.62*(1-max(abs(x)/1.65,abs(y)/1.26)**2)
                path.append((x,y,z))
            if len(path)<2:continue
            a,b=path[0],path[-1]
            pipe("Cargo net rope",[(a[0]*.93,a[1]*.93,-.49)]+path+[(b[0]*.93,b[1]*.93,-.49)],.044,IRON,6)
    pipe("Sling hem",[(-1.55,-1.05,-.45),(1.49,-1.07,-.45),(1.52,1.03,-.45),(-1.58,1.05,-.45)],.068,HULL,6,True)
    for s in [-1,1]:
        rod("Lifting bridle",(s*1.53,.82,.57),(s*.3,1.2,1.26),.052,HULL)
    arc("Sling eye",0,1.23,1.21,.35,.20,.12,mat=PATCH,n=12)


def bales():
    for x,y,z,s,ang in [(-.78,-.37,-.05,1.0,-8),(.72,-.22,-.13,.98,11),(-.12,.69,.30,.86,-17)]:
        with at(x,y,z,ang,s):
            box("Compressed scrap core",0,0,0,1.37,1.05,.91,IRON,.24)
            for j in range(6):
                level=-.42+j*.16
                outline=[(-.78+rng.uniform(-.11,.08),-.6),(-.3,-.63-rng.random()*.09),(.1,-.55),(.65,-.65),(.83,-.31),(.77,.51),(.26,.65),(-.11,.56),(-.72,.64),(-.81,.16)]
                p=[(xx,yy,level+.055*sin(xx*5+.7*j)+.025*yy) for xx,yy in outline]
                solid("Crushed plate layer",p,[(xx,yy,zz+.11) for xx,yy,zz in p],PATCH if j in [1,4] else HULL)
            for j in range(3):
                with at(-.18+j*.12,-.31+j*.29,.51,j*9-11):
                    plate("Bent face scrap",[(-.62,-.13),(.35,-.14),(.64,-.04),(.49,.06),(-.1,.14),(-.61,.10)],0,.045,PATCH if j==1 else HULL)
            for xx in [-.45,.45]:
                pipe("Baling band",[(xx,-.63,-.44),(xx,-.66,.47),(xx,-.48,.53),(xx,.55,.53),(xx,.66,.42),(xx,.63,-.49),(xx,-.61,-.49)],.062,IRON,5,True)
