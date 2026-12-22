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
        disk("Access lid",-.35,0,.43,.22,.08,IRON)


def banner():
    rod("Recovered yardarm",(-2.65,-1.42,-.14),(-2.23,1.68,.46),.14,HULL)
    mast_start=Vector((-2.65,-1.42,-.14))
    mast_end=Vector((-2.23,1.68,.46))
    ys=[-1,-.55,-.1,.35,.8,1.22]
    verts=[]
    for i in range(11):
        u=i/10
        for j,y in enumerate(ys):
            end=2.72 if j in [0,5] else [0,1.8,2.03,2.28,2.08][j]
            x=-1.99+u*(end+1.99)
            yy=y*(1-.2*u)+.40*sin(3.9*u)+.22*u
            z=.12+.39*sin(8*u+.65*y)*(.12+.88*u)+.16*y
            verts.append((x,yy,z))
    faces=[(i*6+j,(i+1)*6+j,(i+1)*6+j+1,i*6+j+1) for i in range(10) for j in range(5)]
    mesh("Forked crew pennant",verts,faces,HULL)
    for j in [0,5]:pipe("Sewn hem",[verts[i*6+j] for i in range(11)],.039,PATCH,5)
    pipe("Luff rope",verts[:6],.06,PATCH)
    for j in [0,5]:
        x,y,z=verts[j]
        rod("Banner tie",mast_start.lerp(mast_end,(y+1.42)/3.10),(x,y,z),.064,IRON)
    arc("Mooring eye",-2.6,-1.46,-.19,.27,.15,.14,mat=IRON,n=12)


def cargo():
    for x,y,z,l,w,h in [(-.68,-.53,0,1.62,1.25,1.10),(.87,-.41,-.04,1.19,1.43,1.07),(-.56,.62,.01,1.72,.96,1.04),(.80,.67,-.04,1.24,.82,.85),(.12,.05,.74,1.78,1.13,.71)]:
        crate(x,y,z,l,w,h)
    # Each rope crosses the crown, then turns under the load into the same sling.
    for s in [-1,1]:
        for k in range(-3,4):
            path=[]
            for i in range(25):
                y=-1.25+i*2.5/24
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
