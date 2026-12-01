"""A ruptured receiver with an open saddle and a torn-away auxiliary bottle."""
import math

VIEW=(-.48,-1,.53)


def build(h):
    b,kit,V=h["b"],h["kit"],h["Vector"]
    box,beam,armor=h["box"],h["beam"],h["armor"]
    T,R=h["T"],h["R"]
    kit["PALETTE"].update(vessel="#78794D",dent="#6B6951",soft="#898360")
    def polar(x,a,r):
        t=math.radians(a)
        return V((x,r*math.cos(t),r*math.sin(t)))
    def channel(mat,x,a,c,ra,rb,width,steps=8):
        rings=[]
        for j in range(steps+1):
            ang=a+(c-a)*j/steps
            rings.append([polar(x+dx,ang,rr) for dx,rr in
                          [(-width/2,ra),(-width/2,rb),(width/2,rb),(width/2,ra)]])
        b.emit(mat,*kit["loft"](rings))
    def pipe(mat,xyz,r):
        kit["tube"](b,mat,xyz,r,sides=9,smooth=3)
    def axis(mat,center,d,profile,sides=12):
        h["tube_axis"](mat,center,d,profile,sides)

    b.begin("Cradle | longerons and torn webs")
    for sign in (-1,1):
        y=sign*1.47
        points=[(-5.86,y*.87,-1.09),(-4.36,y,-1.10),(-.67,y,-1.12),
                (2.77,y,-1.11),(5.06,sign*1.31,-1.06),(5.65,sign*1.40,-1.02)]
        for a,c in zip(points,points[1:]):
            a,c=V(a),V(c)
            beam("girder",a,c,.19,.41)
            beam("oxide",a+V((0,0,.19)),c+V((0,0,.19)),.34,.11)
            beam("steel",a-V((0,0,.19)),c-V((0,0,.19)),.28,.09)
    for x in (-4.4,-2.90,-1.05,.6,2.51,4.38):
        beam("gun",(x,-1.49,-1.22),(x,1.49,-1.22),.24,.39)
        box("rust",(x,-1.42,-1.17),(.45,.41,.48),.07)
    for a,c in [(-5.43,-3.88),(-3.70,-1.19),(-1.05,1.70),(1.86,3.34),(3.53,5.09)]:
        for d in (-1,1):
            beam("rust",(a,d*1.38,-1.35),(c,d*.69,-1.83),.19,.15)
        beam("steel",(a,-.71,-1.72),(c,.85,-1.75),.13,.10)
    b.begin("Empty saddle | fractured split jaws")
    for x,r,arcs,width in [(-4.64,1.65,[(18,100),(151,350)],.32),(-.82,1.70,[(137,350)],.38),
                            (.90,1.85,[(30,159),(174,369)],.38),(4.65,1.86,[(5,273),(304,358)],.46)]:
        for a,c in arcs:
            channel("rustdk",x,a,c,r-.31,r-.24,width+.14,max(3,round((c-a)/14)))
            channel("oxide",x,a,c,r-.24,r+.02,width,max(3,round((c-a)/14)))
            channel("steel",x-.05,a,c,r+.025,r+.092,width*.79,max(3,round((c-a)/14)))
        for s in (-1,1):
            box("rust",(x,s*1.47,-.81),(.57,.47,.62),.11)
            axis("steel",(x-.35,s*1.48,-.80),(1,0,0),[(.155,0),(.155,.12)],10)
    for x,angles in [(-4.68,(112,145)),(-.85,(109,132))]:
        for a,c in [(angles[1]-5,155)]:
            channel("faded",x,a,c,1.48,1.70,.39,3)
        # A peeled steel lip stays attached to the interrupted arc.
        armor("faded",[polar(x-.26,152,1.71),polar(x+.18,151,1.68),polar(x+.25,142,1.74),
            polar(x+.07,139,1.71),polar(x+.11,133,1.84),polar(x-.08,138,1.73),
            polar(x-.28,136,1.83)],.085)
    for x in (-4.60,-.78):
        pos=polar(x,169,1.61)
        box("gun",pos,(.58,.32,.47),.08)

    b.begin("Exposed belly | slotted cradle bed")
    for x in (-3.87,-2.93,-2.0,-1.31):
        for side in (-1,1):
            y=side*.58
            box("steel",(x,y,-1.279),(.71,.88,.17),.089)
            box("slate",(x-.055,y,-1.189),(.25,.39,.028),.048)
    for y,z in ((.96,-.66),(1.34,-.02),(1.48,.54)):
        beam("gun",(-4.61,y,z),(-.76,y,z),.26,.23)
        for x in (-4.05,-3.51,-2.97,-2.47,-1.93,-1.36):
            box("slate",(x,y-.132,z+.023),(.29,.035,.087),.017)
    for side in (-1,1):
        beam("oxide",(-5.78,side*1.16,-.95),(-4.56,side*1.53,-.64),.25,.28)
        beam("rust",(-5.99,side*.86,-1.35),(-4.62,side*1.12,-1.05),.15,.20)

    b.begin("Receiver | collapsed pressure shell")
    # The crown caves inward between two sound rings on the side facing the viewer.
    profiles=[(.48,.32),(.74,.66),(1.06,1.14),(1.48,1.42),(1.98,1.51),(2.46,1.53),
              (3.00,1.52),(3.52,1.54),(4.18,1.49),(4.63,1.33),(4.98,.91),(5.19,.33)]
    count=18
    rings=[]
    for row,(x,r) in enumerate(profiles):
        ring=[]
        for j in range(count):
            a=j*360/count
            da=(a-144+180)%360-180
            inward=max(0,1-abs(da)/61)*max(0,1-abs(x-2.57)/1.22)
            rr=r-.52*inward
            if j in (6,8) and 4<=row<=7: rr-=.095
            xx=x+.14*math.sin(math.radians(a*1.8))*inward
            ring.append(polar(xx,a,rr)+V((0,0,-.016)))
        rings.append(ring)
    for row in range(len(rings)-1):
        for j in range(count):
            k=(j+1)%count
            v=[rings[row][j],rings[row+1][j],rings[row+1][k],rings[row][k]]
            # Bent plates meeting at a tilted crease expose a sliver of primer.
            mat="vessel"
            if row in (4,5,6) and j in (5,6,7,8):
                mat=("dent","soft","vessel","dent")[(row+j)%4]
            b.emit(mat,v,[(0,1,2),(0,2,3)])
    for x,r in ((1.29,1.315),(4.38,1.452)):
        axis("dent",(x,0,-.016),(1,0,0),[(r,0),(r+.037,.04),(r+.006,.12)],18)
    def dentpoint(row,j): return rings[row][j]+V((0,-.013,.013))
    top=[dentpoint(4,6),dentpoint(5,7),dentpoint(6,7),dentpoint(6,8),dentpoint(7,9)]
    for j,(a,c) in enumerate(zip(top,top[1:])):
        beam("rustdk",a,c,.040 if j!=1 else .072,.030)
    for a,dx,rr in [(1.10,.0,.41),(.66,0,.50),(.37,0,.32)]:
        axis("oxide",(a,0,0),(-1,0,0),[(rr,0),(rr+.03,.07),(rr,.14)],12)
    axis("steel",(.53,0,0),(-1,0,0),[(.24,0),(.22,.62),(.30,.66),(.29,.81),(.16,.81)],10)

    b.begin("Drive end | salvaged jacket")
    def brokenplate(mat,x0,x1,lo,hi,r,seed):
        n=5
        outer=[];inner=[];fs=[]
        for j in range(n+1):
            theta=lo+(hi-lo)*j/n
            for side in (0,1):
                x=x0 if side==0 else x1
                if (side==0 and x0<-3.0) or (side==1 and x1>4.7):
                    x+=.32*math.sin((j+seed)*3.1)+.19*math.cos((j-seed)*1.9)
                outer.append(polar(x,theta,r+.035*j/n))
                inner.append(polar(x,theta,r-.10))
            if j: fs.append((2*j-2,2*j-1,2*j+1,2*j))
        kit["thicken"](b,mat,outer,inner,fs)
    for x0,x1,lo,hi,r,mat in [(-5.34,-3.70,41,77,1.81,"verd"),(-5.56,-3.45,79,104,1.80,"faded"),
              (-5.48,-3.94,106,132,1.77,"chalk"),(.96,2.70,17,61,1.93,"verd"),(2.77,5.31,19,62,1.96,"faded"),
              (1.18,3.12,62.7,92,1.96,"verd"),(3.19,5.45,64,94,1.94,"verd"),
              (2.08,4.18,94.7,123,1.94,"chalk"),(4.25,5.30,96,129,1.96,"verd"),
              (-3.22,-1.33,205,226,1.70,"verd"),(-1.22,.60,209,239,1.77,"chalk"),(.74,3.03,206,229,1.92,"verd")]:
        brokenplate(mat,x0,x1,lo,hi,r,int((x0+7)*3))
    for j in range(3):
        x=2.59+j*.23
        brokenplate("orange",x,x+.125,99,114,2.024,j)
    # Main feed line snakes fore-and-aft beneath the torn lid before turning into the receiver.
    for x,z,rr in ((2.62,1.25,.17),(3.47,1.06,.14)):
        vals=[(x+.73,.09,1.92),(x+.17,-.07,1.96),(x-.81,-.25,1.87),
              (x-1.10,-.48,1.75),(x-1.24,-.81,1.58),(x-1.24,-1.04,z),
              (x-1.38,-1.14,z-.13),(x-1.81,-1.14,z-.16),(x-1.92,-.98,z-.29)]
        pipe("verd",vals,rr)
        for a,c in [(vals[1],vals[2]),(vals[4],vals[5]),(vals[6],vals[7])]:
            kit["can"](b,"rust",a,c,[(rr+.027,0),(rr+.027,.10)],8)
    for x0,x1,lo,hi,r in [(1.43,1.67,43,47,1.995),(4.42,4.76,81,86,2.013),(-5.03,-4.77,110,113,1.845)]:
        brokenplate("oxide",x0,x1,lo,hi,r,2)
    b.begin("Port | ruptured auxiliary supply")
    axis("gun",(-4.69,0,.33),(1,0,0),[(.33,0),(.43,.14),(.43,.29),(.23,.43),(.20,.61)],10)
    pipe("verd",[(-4.59,.99,.91),(-4.53,.55,.89),(-4.43,.29,.75),(-4.38,.27,.37),(-4.12,.10,.29)],.12)
    for s in (-1,1):
        beam("rust",(-4.22,.04,.33),(-3.75,.13*s,.34+s*.12),.085,.08)
        beam("steel",(-3.75,.13*s,.34+s*.12),(-3.63,.19*s,.34+s*.18),.065,.065)

    b.begin("Loose auxiliary bottle")
    with b.push(T(-6.42,2.35,3.18) @ R("Z",12) @ R("Y",-17)):
        axis("faded",(-1.35,0,0),(1,0,0),[(.14,0),(.33,.10),(.50,.31),(.58,.54),
              (.58,1.90),(.51,2.15),(.33,2.37),(.13,2.47)],14)
        for x,r in [(-.94,.565),(.46,.59)]:
            axis("rust",(x,0,0),(1,0,0),[(r,0),(r+.027,.045),(r+.027,.10),(r,.13)],14)
        axis("steel",(1.03,0,0),(1,0,0),[(.14,0),(.14,.22),(.19,.25),(.19,.34)],10)
        axis("oxide",(-1.34,0,0),(-1,0,0),[(.12,0),(.10,.15)],9)
        for j in range(3):
            xa=-.59+.20*j
            lower=[polar(xa,80,.592),polar(xa+.117,80,.592),polar(xa+.117,123,.592),polar(xa,123,.592)]
            armor("orange",lower,.023)
        pipe("verd",[(1.31,0,0),(1.55,-.1,-.19),(1.55,-.42,-.47),(1.38,-.62,-.54),
                     (1.13,-.86,-.53),(.99,-.94,-.70),(1.04,-1.05,-.87)],.059)
        axis("rust",(1.03,-1.04,-.84),(0,-.3,-1),[(.084,0),(.088,.12),(.048,.12)],8)
    b.begin("Torn jacket plate | loose")
    with b.push(T(2.75,-3.04,-1.56) @ R("Z",17) @ R("X",-17)):
        armor("verd",[(-1.0,-.45,.03),(-.79,-.64,.02),(-.12,-.61,.01),(-.09,-.74,0),
              (.41,-.58,-.02),(.79,-.65,-.04),(.64,-.44,-.03),(.94,-.43,-.05),(.85,.44,-.04),
              (.56,.56,-.02),(-.45,.59,.06),(-.42,.46,.04),(-1.06,.43,.12),(-.92,.24,.085),(-1.16,.18,.11)],.095)
        beam("girder",(-1.18,.25,-.07),(.88,.21,-.15),.11,.17)
        for j in range(2):
            h["deck_plate"]("orange",[(.04+.26*j,-.28),(.18+.26*j,-.28),(.16+.26*j,.24),(.02+.26*j,.24)],.083,.016)
