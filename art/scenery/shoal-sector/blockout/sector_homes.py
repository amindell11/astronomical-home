from sector_work import *


def hall():
    # One continuous cargo sole with surviving wings of the weather deck.
    stations=[(-14.35,2.9),(-12,4.7),(-8,5.2),(7.8,5.15),(12.8,4.42),(15.6,3.36)]
    for s in [-1,1]:
        rings=[]
        for x,w in stations:
            rings.append([(x,s*w*f,h) for f,h in [(.56,-1.19),(.89,-.91),(1,.39),(.97,1.18),(.85,1.23),(.81,.44),(.73,-.64),(.56,-.94)]])
        loft("Double-skinned hold side",rings,IRON)
        for j in range(11):
            x=-12.8+j*2.48
            w=4.69+.40*cos((x+1)*.095)
            for dx in [-.11,.11]:
                line("Transverse frame flange",[(x+dx,s*2.72,-1.02),(x+dx,s*(w-.64),-.63),(x+dx,s*(w-.17),.48),(x+dx,s*w,1.19)],.081,HULL)
            if (j,s) not in [(3,1),(7,-1),(8,-1)]:
                p=[(x-.15,s*(w-.60),.46),(x+2.13,s*(w-.56),.49),(x+2.04,s*(w-.05),1.21),(x+.07,s*w,1.22)]
                solid("Surviving upper strake",p,[(a,b,c+.095) for a,b,c in p],PATCH if j in [1,6] else HULL,False)
        girder("Hatch coaming",(-12,s*3.78,.39),(12.2,s*3.78,.39),.20,.34)
        for x in [-14,-3,9.6]:
            panel("Deck edge insert",x,s*3.78,.59,1.46,.46,.105,PATCH,.07)
    panel("Single cargo hold sole",0,0,-1.045,29.4,7.70,.38,IRON,.76)
    for j in range(12):
        panel("Reclaimed deck bay",-12.3+j*2.22,0,-.82,2.196,7.14,.12,HULL if j%5 else PATCH,.040)
    for sign in [-1,1]:
        for j,x in enumerate([-11.8,-8.1,-4.9,-1.8,1.4,4.6,8.1]):
            if (j,sign) in [(2,-1),(4,1)]:continue
            with at(x,sign*4.57,1.19):
                fishplate("Hatch shoulder doubler",0,0,0,2.13,.45,.075,PATCH if j in [1,4] else HULL)
    for x in [-13.65,13.75]:
        panel("Hold end bulkhead",x,0,-.25,.38,7.62,1.52,IRON,.055)
        for y in [-3.1,-1.58,0,1.57,3.10]:beam("Bulkhead upright",(x+.18,y,-.85),(x+.18,y,.54),.11,.13,HULL)
    for s in [-1,1]:
        panel("Machinery raft",-14.48,s*2.00,-.38,2.45,2.70,1.08,IRON,.18)
        nozzle(-15.6,s*2,-.32,.90 if s>0 else .73,1.90)
        panel("Engine access cover",-14.48,s*2,.18,1.94,2.12,.12,HULL)
        with at(-14.5,s*2,.26):service_bay(0,0,0,1.3,1.12)
    panel("Forward pressure cell",15.4,.26,-.18,3.2,5.85,1.58,HULL,.37)
    with at(15.5,.60,.62):crew_box(1)
    panel("Stage deck",-9.86,0,-.56,3.9,4.20,.40,PATCH,.085)
    for j in range(3):panel("Stage step",-7.72+j*.108,0,-.62-j*.057,.13,1.53,.30-j*.086,HULL)
    for y in [-1.82,1.82]:
        beam("Lighting post",(-10.98,y,-.38),(-10.98,y,.75),.047,.055)
        beam("Lamp arm",(-10.98,y,.72),(-10.60,y,.72),.037,.042)
        worklight(-10.62,y,.70)
        stock_bin(-11.3,y,-.36,.4,.26,.28)
    for j in range(6):
        for y in [-1.04,1.04]:
            x=-6.58+j*.61
            panel("Bench seat",x,y,-.626,.105,1.53,.052,PATCH,.011,.003)
            for dy in [-.55,.55]:beam("Bench leg",(x,y+dy,-.765),(x,y+dy,-.647),.055,.064,IRON)
    for x in [.24,6.62]:
        for y in [-2.17,2.17]:
            dx=.65 if x<1 else -.65; dy=.49 if y<0 else -.49
            beam("Game area corner",(x,y,-.757),(x+dx,y,-.757),.075,.014,IRON)
            beam("Game area corner",(x,y,-.755),(x,y+dy,-.755),.075,.014,IRON)
    for x in [-5.38,-2.84,7.91]:
        with at(x,2.91,-.765):crew_box(2 if x<0 else 3)
    with at(7.92,-2.76,-.47):freight_case(0,0,0)
    for x in [-1.82,7.4]:
        line("Galley supply",[(x,2.59,-.48),(x,2.46,-.56),(x+.49,2.46,-.56)],.023)
    for y in [-3.32,3.34]:stairs_or_door(12.96,y,-.75,.60)


def prospect():
    site=cut_pad("Assay bench",-.43,-.04,7,6.9,2.54,.19)
    with site.space():
        placed('cut-fuselage',-2.88,.31,.19,0,2)
        placed('crew-container',.20,.28,.19,0,1)
        apron(-3.18,2.86,-.60,.31)
        for x in [-3.15,-.09]:footway((x,-.61,.31),(x,.31,.31))
        stock_bin(1.33,-.99,.195,.78,.36,.28)
        panel("Sample rack",2.62,.16,.35,.60,1.18,.28,IRON)
        for j in range(6):
            cylinder("Capped core tube",(2.40,-.28+j*.16,.54),(2.88,-.28+j*.16,.54),.073,PATCH if j==4 else HULL,14)
        line("Assay air feed",[(2.08,.4,.38),(2.28,.4,.38),(2.39,.21,.38)],.022)


def relay():
    a=cut_pad("Radio equipment cut",-1.83,-2.37,54,5.0,3.18,.28)
    with a.space():
        placed('crew-container',-1.90,-.61,.28,0,3)
        placed('tank-pump',-1.88,.38,.28,0,1)
        gallery_x=-2.12
        footway((gallery_x,-1.0,.40),(gallery_x,1.27,.40))
        footway((gallery_x,-.61,.40),(-1.93,-.61,.40))
        panel("Relay mast bed",1.47,.21,.39,.82,1.00,.23,IRON)
        for y in [-.31,.31]:
            beam("Aerial mast leg",(1.12,y+.21,.48),(1.54,.21,2.65),.054,.061,HULL)
            beam("Aerial mast stay",(1.85,y+.21,.48),(1.54,.21,2.65),.032,.039,IRON)
        cylinder("Directional horn",(1.54,.21,2.31),(1.92,.32,2.68),.093,HULL,16,.29)
        cylinder("Insulated aerial spine",(1.54,.21,.48),(1.54,.21,2.71),.036,HULL,12)
        for z in [1.36,1.74,2.12]:beam("Antenna dipole",(1.48,-.11,z),(1.55,.54,z),.032,.045,PATCH)
        line("Transmitter power feeder",[(.20,.46,.63),(.77,.46,.44),(1.39,.39,.44),(1.54,.21,2.42)],.024)
    b=cut_pad("Water receiver cut",2.54,2.81,-30,3.83,2.1,.12)
    with b.space():
        placed('tank-pump',-1.12,.12,.12,0,0)
        pipe_end=b.world(.97,.43,.71)
    line("Transfer line across seam",[a.world(.46,.68,.86),a.world(.82,1.15,.52),Vector((.6,1.12,.36)),b.world(-1.43,.65,.41),pipe_end],.064,PATCH)


def family_pair():
    for x,z,key,v in [(-4.05,.29,'long-hab',2),(3.85,.01,'cut-fuselage',1)]:
        site=cut_pad("Family berth cut",x,.34,0,3.60,2.86,z)
        gate=1 if x<0 else -1
        notch=[(gate*1.0,-.30),(gate*4.08,-.38),(gate*4.08,.62),(gate*1.0,.61)]
        site.cut("Corridor adit",notch if gate>0 else list(reversed(notch)),z-.04,z+1.02)
        with site.space():
            direction=180 if x<0 else 0
            front=1.28 if x<0 else -1.23
            placed(key,front,.10,z,direction,v)
            stock_bin(0,-.91,z-.012,.76,.43,.36)
    a=Vector((-2.69,.44,.65));b=Vector((2.52,.44,.38))
    cylinder("Enclosed transfer passage",a,b,.294,HULL,24)
    for j in range(5):
        p=a.lerp(b,(j+.5)/5);d=(b-a).normalized()
        cylinder("Expansion joint",p-d*.045,p+d*.045,.306,IRON,20)
    for p in [a,b]:panel("Sealed corridor vestibule",p.x,p.y,p.z,.44,.76,.76,HULL,.052)
    line("Inter-hab water and air",[a+Vector((-.1,-.30,-.05)),a+Vector((.65,-.36,-.08)),b+Vector((-.42,-.36,-.08)),b+Vector((.10,-.30,-.05))],.037,IRON)


def grow_tunnel(x,y,z,l):
    w=1.14
    panel("Insulated cultivation bed",x,y,z+.17,l,w,.34,HULL,.055)
    steps=14
    def p(xx,j,r):
        a=pi*j/steps
        return Vector((xx,y+r*cos(a),z+.33+r*sin(a)))
    verts=[p(xx,j,.55) for xx in [x-l/2,x+l/2] for j in range(steps+1)]
    faces=[(j,j+steps+1,j+steps+2,j+1) for j in range(steps)]
    faces+=[tuple(reversed(range(steps+1))),tuple(range(steps+1,len(verts)))]
    mesh("Long pressure glazing",verts,faces,PATCH)
    for i in range(7):
        xx=x-l*.49+i*l*.98/6
        line("Glazing frame",[p(xx,j,.563) for j in range(steps+1)],.022,IRON)
    for yy in [-.48,.48]:
        beam("Grow lamp bus",(x-l*.5,y+yy,z+.595),(x+l*.5,y+yy,z+.595),.027,.032,HULL)
    door(x-l/2-.013,y,z+.095)


def grow():
    a=cut_pad("Lower growing cut",-.36,-1.60,4,9.10,3.66,.02)
    with a.space():
        grow_tunnel(0,-.72,.02,7.3)
        grow_tunnel(.45,.75,.02,6.40)
        footway((-3.90,-.72,.115),(-3.61,-.72,.115))
        footway((-3.90,-.72,.115),(-3.90,.75,.115))
        footway((-3.90,.75,.115),(-2.74,.75,.115))
    b=cut_pad("Nursery racks",.07,1.54,4,8.56,2.42,.69)
    with b.space():
        for i in range(2):
            yy=-.52+i*.96
            for j in range(4):
                xx=-2.80+j*1.33
                tray("Propagation tray",xx,yy,.87,1.25,.66)
                for k in range(4):
                    beam("Growing channel",(xx-.53,yy-.22+k*.14,.93),(xx+.53,yy-.22+k*.14,.93),.069,.068,PATCH)
                for dx in [-.42,.42]:panel("Nursery rack shoe",xx+dx,yy,.753,.11,.63,.19,IRON)
                panel("Grow lamp housing",xx,yy,1.378,.70,.14,.12,IRON)
                panel("Grow lamp diffuser",xx,yy,1.308,.64,.09,.025,LIGHT)
            beam("Lamp gantry",(-3.40,yy,1.42),(1.87,yy,1.42),.076,.075,HULL)
            for xx in [-3.32,.38,1.87]:beam("Lamp upright",(xx,yy+.27,.71),(xx,yy,1.43),.036,.042)
        with at(2.69,-.60,.69,90):pump(0)
    line("Nutrient return header",[b.world(2.40,.56,1.28),b.world(2.13,-.88,1.03),a.world(3.57,1.24,.45),a.world(3.57,-.19,.35),a.world(3.21,-.27,.38)],.034,PATCH)


def play():
    # A cargo collar with its original tensioners and a square sling inside.
    arc("Freight collar",0,0,-.27,3.86,3.53,.46,mat=IRON,n=64)
    for j in range(8):
        arc("Replaceable wear segment",0,0,.13,3.97,3.57,.15,j*45+1,j*45+43,PATCH if j==4 else HULL,n=9)
        a=j*pi/4
        with at(3.69*cos(a),3.69*sin(a),.26,j*45):
            panel("Net tension jack",0,0,0,.54,.28,.20,HULL)
            cylinder("Jack screw",(-.36,0,0),(.21,0,0),.06,IRON,10)
    r=3.46
    for j in range(-9,10):
        y=j*.34;xx=(r*r-y*y)**.5
        for swap in [False,True]:
            pts=[]
            for k in range(9):
                x=-xx+2*xx*k/8;z=-.31*(1-(x*x+y*y)/(r*r))
                pts.append((y,x,z) if swap else (x,y,z))
            line("Cargo sling mesh",pts,.019,HULL)
    for i in range(32):
        a=i*TAU/32;b=(i+2)*TAU/32
        line("Perimeter net lacing",[(r*cos(a),r*sin(a),0),(3.60*cos(b),3.60*sin(b),.19)],.022,IRON)
    arc("Sling perimeter binding",0,0,-.045,r+.038,r-.034,.086,mat=HULL,n=64)
    for x in [-2.20,2.20]:
        for y in [-.36,.36]:beam("Goal made from pallet tube",(x,y,-.205),(x,y,.20),.031,.032,PATCH)
        beam("Goal crossbar",(x,-.36,.20),(x,.36,.20),.031,.033,PATCH)
    line("Play tether",[(-3.55,0,.15),(-2.3,-.11,-.12),(-.6,-.39,-.27),(.51,-.45,-.28)],.016,PATCH)
    for x in [-.68,0,.68]:
        z=-.31*(1-x*x/(r*r))+.009
        beam("Game mark on net",(x,-.09,z),(x,.09,z),.055,.017,PATCH)
    for j in [0,3,6]:
        with at(angle=45*j):
            panel("Cargo lifting tab",3.86,0,.04,.65,.36,.12,HULL)
            eye("Sling lifting eye",4.11,0,.08,.15,PATCH)
