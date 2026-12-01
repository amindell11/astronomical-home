"""A pressure manifold with two unfolded heat exchangers and a broken third bank."""
import math
from mathutils import Matrix, Vector


def build(h):
    b,kit=h["b"],h["kit"]
    kit["PALETTE"].update(fin="#49424A",fin_shadow="#302F39",edge_copper="#AC7950",dust="#9EA38F")
    beam,box=h["beam"],h["box"]
    def cyl(mat,a,c,r,sides=12):
        kit["can"](b,mat,a,c,[(r,0),(r,(Vector(c)-Vector(a)).length)],sides)
    def lathe(mat,a,c,profile):
        kit["can"](b,mat,a,c,profile,12)
    def pipe(mat,pts,r):
        kit["tube"](b,mat,pts,r,sides=10,smooth=4)
    def bank(label,root,tip,v0,v1,count,wear):
        root,tip,v0,v1=map(Vector,(root,tip,v0,v1))
        along=tip-root
        def point(t,v,proud=0):
            cross=v0.lerp(v1,t)
            normal=cross.cross(along).normalized()
            if normal.z<0: normal.negate()
            sag=math.sin(math.pi*t)
            return root+along*t+v*cross+normal*(proud-.26*sag)+Vector((-.26*v*t*t,.23*sag,.12*sag))
        def cover(title,color,path,level,thickness=.09):
            b.begin(label+" | "+title)
            upper=[point(t,v,level) for t,v in path]
            lower=[point(t,v,level-thickness) for t,v in path]
            kit["thicken"](b,color,upper,lower,[tuple(range(len(path)))])
        for side in (-1,1):
            b.begin(label+" | copper headers")
            for k in range(7):
                t,tt=k/7,(k+1)/7
                beam("girder",point(t,side,-.15),point(tt,side,-.15),.31,.34)
                beam("rust",point(t,side,.04),point(tt,side,.04),.40,.10)
                beam("old_copper",point(t,side*.935,.05),point(tt,side*.935,.05),.14,.10)
        b.begin(label+" | brazed accordion")
        for j in range(count):
            a=j/count; c=(j+1)/count
            for lo,hi,z0,z1,mat in ((a,(a+c)/2,-.27,.39,"fin_shadow"),((a+c)/2,c,.39,-.27,"fin")):
                pts=[point(lo,-.935,z0),point(hi,-.935,z1),point(hi,.935,z1),point(lo,.935,z0)]
                bot=[p-(point((a+c)/2,0,.066)-point((a+c)/2,0,0)) for p in pts]
                kit["thicken"](b,mat,pts,bot,[(0,1,2,3)])
            # Fold edges catch light across the bank and from its narrow end.
            t=(a+c)/2
            beam("edge_copper" if j%4==0 else "steel",point(t,-.935,.407),point(t,.935,.407),.032,.045)
        for j,t in enumerate((.02,.43,.97)):
            b.begin(label+" | retention yokes")
            beam("rust",point(t,-1.12,.09),point(t,1.12,.09),.40,.44)
            if j==1:
                beam("dust",point(t,-.88,.41),point(t,.87,.41),.42,.18)
            for s in (-1,1):
                cyl("oxide",point(t,s*1.11,-.1),point(t,s*1.16,.20),.30)
        for k,(start,end,mat) in enumerate(((.02,.088,"faded"),(.68,.79,"verd"),(.855,.986,"chalk"))):
            cover("hinge caps",mat,[(start,.78),(start+.016,.57),(end,.54),(end+.015,.76),
                                    (end-.003,1.14),(start+.02,1.12)],.53)
        for j,(lo,hi) in enumerate(((.058,.32),(.46,.81))):
            side=-1
            b.begin(label+" | exposed lower frame")
            for sideShift in (.0,.32):
                for k in range(3):
                    t=lo+(hi-lo)*k/3; q=lo+(hi-lo)*(k+1)/3
                    beam("rust",point(t,side*1.10,-.06-sideShift),point(q,side*1.10,-.06-sideShift),.16,.14)
                    beam("girder",point(t,side*1.10,-.04),point(q,side*1.10,-.43),.11,.09)
            for t in (lo+.035,(lo+hi)*.5,hi-.028):
                beam("oxide",point(t,side*1.12,-.47),point(t,side*.95,.08),.17,.15)
            if j==0:
                t=(lo+hi)*.50
                beam("steeldk",point(t-.031,side*1.14,-.30),point(t+.031,side*1.14,-.30),.23,.27)
                beam("win",point(t-.018,side*1.16,-.29),point(t+.018,side*1.16,-.29),.08,.07)
        # Layered lips break at different lengths on the two headers.
        for k,(edge,mat) in enumerate(((-1,"chalk"),(1,"verd"))):
            cover("torn tips",mat,[(.92,edge*.96),(.94,edge*.43),(.99,edge*.41),
                (1.031,edge*.25),(1.016,edge*.49),(1.078,edge*.53),(1.043,edge*.68),
                (1.096,edge*.77),(1.052,edge*.83),(1.07,edge*.99),(1.018,edge*1.09)],.56+k*.07)
        cover("lifted heel skin","verd" if wear else "chalk",[(.045,-1.12),(.067,-.25),(.105,-.19),
              (.115,-.42),(.20,-.36),(.189,-.56),(.236,-.63),(.16,-.79),(.175,-.96),(.142,-1.1)],.54)
        b.begin(label+" | return lines")
        for s in (-1,1):
            pts=[point(t,s*.99,-.44) for t in (.03,.26,.51,.83,.97)]
            pipe("gun",pts,.145)
        for t in (.24,.69):
            p=point(t,-1.0,-.34)
            q=point(t+.10,-1.0,-.34)
            d=q-p
            pipe("rustdk",[p,p+d*.22+Vector((0,-.16,-.53)),p+d*.59+Vector((0,-.22,-.67)),q],.061)

    kit["PALETTE"]["old_copper"]="#9A6147"
    with b.push(Matrix.Scale(2.1,4)):
        bank("Long aft bank",(7.2,.96,.25),(-13.55,3.95,4.03),(.05,1.12,.84),
             (.34,1.64,2.38),21,True)
        bank("Ventral bank",(6.48,-.26,-.42),(-6.54,-4.40,-.60),(-.10,1.0,1.44),
             (.36,2.33,1.08),15,False)
        bank("Detached upper bank",(2.66,4.10,6.36),(-5.70,4.88,8.54),(.16,.81,1.42),
             (.60,1.21,1.26),10,True)
        b.begin("Main distributor | cast pressure chamber")
        h["spine_shell"]("gun",[(5.12,3.08,3.0,.48,-.11),(6.49,4.75,4.62,.81,-.06),
                                (9.70,4.55,4.20,.83,0),(11.24,2.87,2.99,.60,-.08)])
        for x in (6.04,7.08,9.33,10.46):
            with b.push(kit["T"](x,0,-.05)@kit["R"]("Y",90)):
                b.lathe("rust",[(1.69,-.25),(2.27,-.15),(2.28,.12),(1.90,.26)],sides=10,phase=.5)
        def plate(name,color,pts,offset):
            b.begin(name)
            pts=list(map(Vector,pts))
            kit["thicken"](b,color,pts,[p-Vector(offset) for p in pts],[tuple(range(len(pts)))])
        plate("Distributor | stamped main cover","verd",[(7.94,-.94,2.35),(10.46,-.87,2.17),
            (11.07,-1.60,1.50),(11.06,-2.11,.67),(10.39,-2.35,.62),(10.34,-2.43,.41),
            (8.14,-2.50,.48),(7.64,-2.12,.90),(7.56,-1.65,1.74)],(0,-.10,.09))
        for x in (8.44,8.79,9.14):
            plate("Distributor | prior fleet number","orange",[(x,-1.96,1.33),(x+.17,-1.96,1.33),
                (x+.31,-1.54,1.79),(x+.13,-1.54,1.79)],(0,-.025,.025))
        for j,x in enumerate((6.16,7.24,8.41,9.66)):
            plate("Distributor | overlapping roof","chalk" if j in (0,2) else "faded",
                  [(x,-.89,2.35),(x+1.19,-.84,2.30),(x+1.02,.32,2.40),(x+.53,.92,2.32),(x-.18,.77,2.30)],(0,0,.16))
        b.begin("Distributor | coolant manifold")
        path=[(7.13,-1.86,.42),(7.19,-2.88,.46),(6.96,-3.53,.35),(6.40,-4.07,.08),
              (5.18,-4.27,-.14),(2.90,-4.34,-.03),(.30,-4.31,-.06),(-1.35,-4.42,-.08)]
        pipe("verd",path,.63)
        for j in (0,1,4,5,6):
            a,c=map(Vector,(path[j],path[j+1])); direction=(c-a).normalized()
            center=a.lerp(c,.32)
            lathe("rust",center,center+direction,[(.64,0),(.76,.07),(.76,.28),(.65,.36)])
        mouth,end=Vector(path[-1]),Vector(path[-2])
        axis=(mouth-end).normalized()
        lathe("oxide",mouth,mouth+axis,[(.64,-.24),(.76,-.12),(.77,.13),(.47,.13),(.41,-.18)],)
        cyl("slate",mouth-axis*.13,mouth-axis*.12,.41)
        for side in (-1,1):
            pipe("steel",[mouth+Vector((0,side*.18,side*.15)),mouth+axis*.49+Vector((0,side*.14,.07)),
                          mouth+axis*(1.06+side*.12)+Vector((0,side*.22,-.11))],.067)
        for y in (-1.16,.91):
            b.begin("Distributor | lost bank sockets")
            lathe("rustdk",(5.57,y,-.35),(4.34,y,-.35),[(.57,0),(.64,.42),(.78,.53),(.77,.73),(.42,.73),(.39,.38)])
        for x in (8.38,9.14):
            a=(x,-2.03,-1.78);c=(x,-2.04,.04)
            lathe("dust",a,c,[(.16,0),(.27,.15),(.28,1.21),(.22,1.4),(.13,1.46)])
            for z in (-1.47,-.63):
                cyl("rust",(x,-2.03,z),(x,-2.03,z+.10),.31)
        # Wide inspection cover and enamel index cross the outward-facing curved shoulder.
        b.begin("Distributor | pressure control plate")
        slope=lambda x,t,d: (x,-1.26-1.53*t-.12*d,2.61-1.24*t+.14*d)
        for verts,color,d in [([(7.62,.02),(10.26,.05),(10.72,.25),(10.66,.62),(10.16,.94),(8.02,.94),(7.59,.70)],"verd",.14),
                              ([(7.70,.04),(8.75,.048),(8.67,.24),(8.28,.32),(8.22,.22),(7.91,.32)],"chalk",.25),
                              ([(10.57,.28),(10.63,.37),(10.52,.51),(10.38,.49),(10.22,.56),(10.30,.40)],"oxide",.25)]:
            plate("Distributor | pressure control plate",color,[slope(x,t,d) for x,t in verts],(0,-.06,.05))
        for x in (8.49,8.90,9.31):
            verts=[(x,.66),(x+.19,.66),(x+.36,.34),(x+.17,.34)]
            plate("Distributor | paint indices","orange",[slope(x,t,.43) for x,t in verts],(0,-.032,.035))
        for x in (8.02,10.10):
            for t in (.16,.73):
                pt=Vector(slope(x,t,.45))
                cyl("rustdk",pt,pt+Vector((0,-.04,.045)),.077,8)
        b.begin("Missing array | scorched feedthrough and shear pins")
        with b.push(kit["T"](5.31,-1.17,.78) @ kit["R"]("Y",-22)):
            for off in (-.51,.52):
                beam("rustdk",(-.50,off,.30),(.47,off,.76),.22,.27)
                lathe("oxide",(-.64,off,.24),(.0,off,.24),[(.28,0),(.34,.10),(.34,.33),(.16,.33),(.16,.15)],)
        for x in (7.20,8.32):
            pipe("gun",[(x,1.80,1.40),(x,1.72,2.21),(x+.28,1.43,2.54),(x+.52,1.16,2.55)],.17)
        b.begin("Distributor | work lamps")
        for x in (6.02,9.93):
            box("rustdk",(x,-2.40,.14),(.95,.4,.38),.10)
            for dz in (-.07,.07):
                box("win",(x,-2.615,.14+dz),(.67,.04,.054),.01)
        plate("Detached marked skin","verd",[(-10.68,-5.81,.77),(-10.81,-6.15,.48),(-12.57,-6.21,.34),
               (-13.03,-5.97,.47),(-13.27,-5.92,.44),(-13.10,-5.73,.62),(-13.49,-5.57,.64),
               (-12.82,-5.54,.72),(-12.42,-5.68,.73),(-11.59,-5.37,.94),(-10.99,-5.39,.93)],(0,-.04,.12))
