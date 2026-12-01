"""A fractured thrust saddle and the smaller core torn free from its two feed forks."""
import math
from mathutils import Vector

VIEW=(.46,-1,.68)


def build(h):
    b,kit=h["b"],h["kit"]
    beam,box=h["beam"],h["box"]
    R,T=kit["R"],kit["T"]
    kit["PALETTE"].update(shroud="#839787", ceramic="#BDB29B", vane="#555058", throat="#24232A",
                          burnt="#806145", index="#D38A37", brass="#AE8760")
    def thick(mat,pts,v):
        pts=list(map(Vector,pts))
        kit["thicken"](b,mat,pts,[p-Vector(v) for p in pts],[tuple(range(len(pts)))])
    def skin(mat,pts,depth=.10):
        thick(mat,pts,(0,0,depth))
    def cyl(mat,a,c,r,sides=12):
        kit["can"](b,mat,a,c,[(r,0),(r,(Vector(c)-Vector(a)).length)],sides)
    def lathe(mat,a,c,profile,sides=12):
        kit["can"](b,mat,a,c,profile,sides)
    def line(mat,pts,r):
        kit["tube"](b,mat,pts,r,sides=7,smooth=3)
    def ring(x,w,z,corner):
        return [Vector((x,y,hgt)) for y,hgt in kit["chamfered"](w,z,corner)]
    def section_skin(mat,r0,r1,faces):
        for j in faces:
            k=(j+1)%8
            face=[r0[j],r0[k],r1[k],r1[j]]
            mid=sum(face,Vector())/4
            normal=Vector((0,mid.y,mid.z)).normalized()
            thick(mat,face,normal*.14)
    def station(a,x):
        if x<=a[0][0]:
            return a[0][1:]
        for low,high in zip(a,a[1:]):
            if x<=high[0]:
                t=(x-low[0])/(high[0]-low[0])
                return [p+(q-p)*t for p,q in zip(low[1:],high[1:])]
        return a[-1][1:]
    shell=T(4.07,.02,0)@R("Z",-22)@R("Y",-34)
    with b.push(shell):
        b.begin("Exhaust bell | flared thrust tunnel")
        back,middle,front=ring(-1.40,4.87,2.89,.42),ring(.42,6.61,4.08,.52),ring(3.0,7.86,4.88,.62)
        inside=ring(2.96,7.18,4.20,.45)
        inside_mid=ring(.18,5.70,3.33,.38)
        inside_back=ring(-1.24,4.19,2.35,.29)
        section_skin("rustdk",back,middle,range(8))
        section_skin("girder",middle,front,range(8))
        section_skin("throat",inside,inside_mid,range(8))
        section_skin("slate",inside_mid,inside_back,range(8))
        kit["thicken"](b,"throat",inside_back,[v-Vector((.22,0,0)) for v in inside_back],[tuple(range(8))])
        for j in range(8):
            k=(j+1)%8
            pts=[front[j],front[k],inside[k],inside[j]]
            thick(("rust","faded","shroud","shroud","oxide","rust","gun","burnt")[j],pts,(.20,0,0))
        b.begin("Exhaust bell | replaceable louver blades")
        for i,z in enumerate((-1.53,-.74,.05,.84,1.52)):
            x=2.19-.16*(abs(z)/1.53)
            w=3.16-.10*(abs(z)/1.53)
            # Each vane has a rolled lip, a tilted airfoil and a dark pocket behind.
            yz=[(x-.76,z+.22),(x+.21,z+.02),(x+.25,z-.09),(x-.29,z-.12),(x-.83,z+.10)]
            rings=[[(xx,y,zz) for xx,zz in yz] for y in (-w,w)]
            b.emit("vane",*kit["loft"](rings))
            beam("burnt",(x+.235,-w,z-.022),(x+.235,w,z-.022),.055,.060)
            for y in (-1.20,.95):
                beam("steeldk",(x-.79,y,z+.20),(x+.16,y,z-.017),.032,.024)
        b.begin("Exhaust bell | armored cowl")
        def mantle(mat,seg,xa,xb,wa,wb,ha,hb):
            r0,r1=ring(xa,wa,ha,.50),ring(xb,wb,hb,.61)
            top=seg
            j,k=top,(top+1)%8
            pts=[r0[j],r0[k],r1[k],r1[j]]
            mid=sum(pts,Vector())/4
            normal=Vector((0,mid.y,mid.z)).normalized()
            thick(mat,[p+normal*.06 for p in pts],normal*.145)
        for v,(a,c,aw,cw,ah,ch) in enumerate([(-1.38,-.18,5.02,6.18,3.08,3.82),
          (-.12,1.38,6.19,7.22,3.84,4.51),(1.45,2.92,7.24,7.94,4.53,4.96)]):
            for j in range(8):
                color=(("ceramic","faded","shroud","shroud","shroud","rust","faded","rust"),
                       ("shroud","ceramic","shroud","shroud","ceramic","shroud","rust","faded"),
                       ("burnt","shroud","shroud","shroud","shroud","shroud","oxide","rust"))[v][j]
                mantle(color,j,a,c,aw,cw,ah,ch)
        b.begin("Exhaust bell | fleet markings")
        def roof(x,y):
            return Vector((x,y,2.27+.146*(x-1.43)+.105))
        for y in (.30,.75,1.20):
            pts=[roof(x,y+off) for x,off in ((1.68,0),(2.68,.14),(2.69,.38),(1.68,.24))]
            skin("index",pts,.04)
        b.begin("Exhaust bell | throat lights")
        for side in (-1,1):
            for offset in (1.14,2.43):
                box("rustdk",(2.78,side*offset,1.99),(.18,.95,.17),.055)
                box("win",(2.90,side*offset,1.99),(.055,.76,.084),.018)
            box("win",(2.94,side*3.62,.08),(.056,.13,.65),.03)
        for y in (-1.8,-.96):
            box("win",(2.94,y,-2.16),(.056,.67,.092),.023)
        b.begin("Exhaust bell | rear plenum and crest")
        box("gun",(-1.53,0,-.03),(.64,4.92,2.81),.32)
        box("shroud",(-.85,1.04,1.93),(1.82,1.32,.44),.18)
        box("rustdk",(-.94,1.02,2.20),(1.35,.98,.19),.15)
        for y in (.88,1.24):
            box("steel",(-.96,y,2.31),(.94,.11,.075),.035)

    # The outer and inner chords of each fork follow their own fractured hull station.
    far=[(-6.99,4.30,1.05,.12,.16),(-5.76,4.20,1.12,.61,.38),(-4.39,4.09,1.19,.86,.52),
         (-2.00,3.95,1.12,.83,.57),(.03,3.68,1.13,.79,.56),(1.83,3.14,1.16,.97,.64),
         (3.68,2.83,1.35,1.03,.71),(5.08,2.60,1.41,.76,.61)]
    near=[(-8.03,-4.02,-.84,.11,.12),(-6.80,-3.91,-.81,.44,.27),(-5.39,-3.78,-.62,.70,.42),
          (-3.44,-3.41,-.47,.70,.48),(-1.20,-3.11,-.33,.80,.58),(.94,-2.92,-.26,.79,.61),
          (2.82,-2.50,-.26,.90,.71),(4.11,-2.25,-.21,.96,.76)]
    def point(chain,x,across,up):
        y,z,w,d=station(chain,x)
        return Vector((x,y+w*across,z+d*up))
    for s,chain,label in [(1,far,"Long spar"),(-1,near,"Sheared spar")]:
        b.begin(label+" | broken frame")
        for u,z in ((-.83,1),(.83,1),(-.81,-1),(.81,-1)):
            for a,c in zip(chain,chain[1:]):
                p=point(chain,a[0],u,z);q=point(chain,c[0],u,z)
                if a is chain[0]:
                    p+=Vector((-.19 if u*s>0 else .52, u*.20, z*.22))
                beam("rust" if z==1 else "girder",p,q,.17,.20)
                beam("oxide",p+Vector((0,0,.09)),q+Vector((0,0,.09)),.24,.055)
        for j,(asect,csect) in enumerate(zip(chain[1:],chain[2:])):
            start,end=asect[0],csect[0]
            for u in (-.82,.82):
                beam("girder",point(chain,start,u,-1),point(chain,start,u,1),.24,.25)
                beam("rust",point(chain,start,u,-.82 if j%2 else .89),
                     point(chain,end,u,.89 if j%2 else -.82),.18,.22)
            beam("gun",point(chain,start,-1,.30),point(chain,start,1,.30),.18,.27)
        b.begin(label+" | shattered cladding")
        panes=([(-6.71,-4.96,"shroud",-.69,1.16),(-5.86,-3.52,"ceramic",-1.07,-.04),
                (-4.84,-3.10,"shroud",.06,1.17),(-3.40,-1.72,"ceramic",-1.09,.06),(-2.93,-.96,"ceramic",.16,1.13),
                (1.17,3.16,"ceramic",-.97,1.12),(3.24,4.84,"shroud",-.90,1.02)] if s>0 else
               [(-7.33,-5.90,"ceramic",-.95,.50),(-6.44,-4.31,"shroud",-.49,1.03),(-5.70,-4.42,"faded",-1.13,-.40),
                (-4.27,-2.12,"shroud",-1.05,1.09),(-2.04,-.28,"shroud",-.94,1.11),(-.24,1.88,"ceramic",-1.07,.73),
                (1.02,2.97,"ceramic",.78,1.21),(1.95,3.97,"shroud",-1.04,.72)])
        for j,(l,r,color,u,v) in enumerate(panes):
            z=1.28+(j%3)*.12
            poly=[(l+.08,u),(r-.08,u+.015),(r+.14,u+.22),(r-.04,u+.34),(r+.05,v-.08),(r-.18,v+.02),
                  (l+.18,v),(l-.30,v+.20),(l-.09,v-.12),(l-.49,v-.20),(l-.19,v-.39),(l-.35,v-.45)]
            skin(color,[point(chain,x,y,z) for x,y in poly],.087)
        b.begin(label+" | surviving side belt")
        spans=((-5.48,-4.03,"shroud"),(-3.42,-2.66,"oxide"),(-.31,.98,"ceramic"),(2.22,3.84,"shroud"))
        for j,(l,r,color) in enumerate(spans):
            out=s*(1.04+(j%2)*.04)
            outline=[(l+.10,.94),(r-.02,.96),(r+.16,.73),(r-.05,.50),(r+.13,.28),
                     (r-.14,-.23),(r-.40,-.10),(r-.48,-.48),(l+.41,-.37),(l+.17,-.65),
                     (l+.20,-.24),(l-.12,-.34),(l+.02,.20)]
            pts=[point(chain,x,out,z) for x,z in outline]
            thick(color,pts,(0,s*.115,.015))
        b.begin(label+" | sheared stringer")
        tip=point(chain,chain[0][0]+.30,s*.94,-.52)
        beam("rust",tip,tip+Vector((-.24,s*.27,.43)),.15,.18)
        t0=point(chain,-5.28,s*.87,-.8)
        t1=point(chain,-3.89,s*1.03,-.91)
        line("slate",[t0,t0+Vector((.15,s*.14,-.32)),t0+Vector((.57,s*.29,-.53)),
                      t1+Vector((-.22,s*.17,-.37)),t1],.05)
        b.begin(label+" | maintenance spine")
        for l,r in ((-.98,.67),(.76,1.55)):
            beam("gun",point(chain,l,s*.65,.99),point(chain,r,s*.65,.99),.47,.14)
            beam("oxide",point(chain,l,s*.81,1.13),point(chain,r,s*.81,1.13),.11,.10)
        for l,r in ((-2.74,-2.01),(-1.88,-1.52)):
            lo=point(chain,l,-s*.88,.14);hi=point(chain,r,-s*.88,.14)
            beam("gun",lo,hi,.17,.25)
            beam("win",lo+Vector((0,-s*.10,0)),hi+Vector((0,-s*.10,0)),.055,.079)

    b.begin("Feed horns | pressure clamps")
    for z,y,xoff in ((-.31,-.54,.04),(.60,.44,-.08)):
        a=Vector((1.79+xoff,y,z));q=Vector((-.49+xoff,y+.084,z+.11))
        d=(q-a).normalized()
        lathe("gun",a,q,[(.30,0),(.38,.17),(.38,.41),(.27,.60),(.23,1.91),(.31,2.03),(.31,2.21),(.16,2.21)],12)
        cyl("brass",a+d*.68,a+d*1.66,.244)
        cyl("rust",a+d*1.71,a+d*1.93,.30)
        cyl("slate",q-d*.13,q-d*.11,.16,10)
    b.begin("Feed horns | torn bundle")
    cpts=[point(far,-4.45,-.89,-.5),(-4.44,2.83,.59),(-4.22,2.42,.13),(-3.53,2.23,-.15),(-2.79,2.13,-.20)]
    line("gun",cpts,.13)
    for d in (-.08,.09):
        pts=[Vector(p)+Vector((0,d,.1)) for p in cpts]
        pts.extend([Vector((-2.48,2.12+d*2,-.22)),Vector((-2.22+d,2.0+d*2,-.33))])
        line("brass",pts,.046)
    b.begin("Saddle root | feed sockets")
    for y,z in ((1.72,.82),(-1.60,-.75)):
        p=(1.78,y,z);q=(.57,y*(1.10),z)
        lathe("girder",p,q,[(.34,.0),(.42,.17),(.42,.52),(.30,.64),(.25,.91)],10)
        beam("rust",(1.79,y,z-.45),(1.68,y*.63,z+.66),.28,.29)

    b.begin("Far spar | stripped deckhouse")
    box("gun",(1.43,3.80,1.83),(2.06,1.39,.58),.20)
    box("ceramic",(1.52,3.83,2.17),(1.83,1.29,.19),.19)
    for x in (.86,1.24,1.63):
        box("steeldk",(x,3.08,1.92),(.29,.095,.24),.033)
    for x in (2.85,3.17):
        cyl("oxide",(x,3.32,2.03),(x,3.32,3.34+(x-2.85)*.9),.074,8)
    b.begin("Far spar | faceted instrument blister")
    # Small observation blister, with the segmented seals of the surviving station.
    c=Vector((2.22,3.42,2.12))
    rings=[]
    n=10
    for j,(r,z) in enumerate(((.63,0),(.61,.17),(.49,.42),(.29,.60),(.07,.66))):
        rings.append([c+Vector((r*math.cos(k*math.tau/n+j*.07),r*math.sin(k*math.tau/n+j*.07),z)) for k in range(n)])
    b.emit("gun",*kit["loft"](rings))
    for j in range(1,4):
        for k in range(n):
            v=(k+1)%n
            pts=[rings[j][k],rings[j][v],rings[j+1][v],rings[j+1][k]]
            mid=sum(pts,Vector())/4
            outward=(mid-c).normalized()
            thick("verd" if (j+k)%4 else "dustglass",[p.lerp(mid,.11)+outward*.018 for p in pts],outward*.028)
    kit["PALETTE"]["dustglass"]="#728D7B"

    b.begin("Ejected core | broken thruster cartridge")
    with b.push(T(-13.05,-.31,-.30) @ R("Z",-14) @ R("Y",-8)):
        # The matching three-slat throat is smaller than the outer saddle and faces the camera.
        core_pose=R("Z",-39)
        with b.push(core_pose):
            main=[ring(x,w,d,cl) for x,w,d,cl in [(-1.52,1.48,1.05,.19),(-1.24,1.93,1.60,.25),
                  (.80,2.06,1.66,.25),(1.44,1.90,1.45,.21)]]
            b.emit("gun",*kit["loft"](main))
            outer,inner=ring(1.54,1.94,1.50,.21),ring(1.54,1.61,1.21,.16)
            for j in range(8):
                k=(j+1)%8
                thick("rust" if j%3==0 else "steel",[outer[j],outer[k],inner[k],inner[j]],(.15,0,0))
            for z in (-.37,0,.36):
                box("burnt",(1.52,0,z),(.23,1.50,.10),.038)
                box("win",(1.65,0,z+.018),(.028,.73,.036),.012)
            for x in (-1.16,-.48):
                with b.push(T(x,0,0)):
                    ring_a,ring_b=ring(-.09,2.04,1.76,.25),ring(.10,2.04,1.76,.25)
                    section_skin("oxide",ring_a,ring_b,range(8))
            box("ceramic",(-.42,.04,.90),(1.12,1.58,.16),.12)
            box("rustdk",(-.10,-1.0,.09),(1.35,.15,.37),.06)
            for x in (-.44,-.10,.24):
                box("win",(x,-1.09,.12),(.22,.035,.10),.012)
            for side in (-1,1):
                beam("rust",(-1.78,side*.51,-.44),(-1.19,side*.70,-.32),.16,.16)
            b.begin("Ejected core | torn coolant and carrier plates")
            for y in (-.68,.62):
                beam("girder",(-1.08,y,.72),(-1.76,y-.16,.91),.15,.14)
                beam("rust",(-1.24,y-.03,.91),(-1.88,y-.19,1.04),.15,.095)
            skin("ceramic",[(-1.92,-.73,1.14),(-1.72,-.69,1.13),(-1.79,-.49,1.18),
                 (-1.43,-.51,1.16),(-1.21,-.40,1.12),(-.86,-.43,1.11),(-.72,-.14,1.05),
                 (-.89,.27,1.08),(-1.54,.36,1.15),(-1.47,.13,1.16),(-1.91,.04,1.20),
                 (-1.81,-.09,1.17),(-2.04,-.18,1.20)],.085)
            box("gun",(-.30,.15,1.0),(.96,.83,.35),.12)
            box("shroud",(-.28,.15,1.22),(.89,.74,.12),.12)
            for x in (-.59,-.38,-.17):
                box("steeldk",(x,.14,1.293),(.075,.49,.040),.02)
            for y,z in ((.67,.39),(-.48,-.32)):
                a=Vector((-1.30,y,z));d=Vector((-1,-.11,.13)).normalized()
                lathe("rust",a,a+d,[(.15,0),(.18,.09),(.17,.34),(.12,.41),(.12,.68),(.17,.73),(.16,.80),(.08,.80)],8)
            for side in (-1,1):
                a=(.39,side*1.04,-.16);c=(-.65,side*1.07,-.22)
                line("oxide",[a,(.11,side*1.10,-.23),c,(-.87,side*1.04,-.49)],.060)
