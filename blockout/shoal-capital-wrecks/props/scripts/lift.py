"""A cargo car has skipped the rails of its torn three-landing shaft."""
VIEW = (.52,-1,.52)


def build(h):
    b,kit,V=h["b"],h["kit"],h["Vector"]
    box,beam,armor,deck=h["box"],h["beam"],h["armor"],h["deck_plate"]
    T,R=h["T"],h["R"]

    def ibar(a,c,w,height,mat="girder"):
        a,c=V(a),V(c)
        if abs((c-a).normalized().z)>.84:
            off=V((0,height*.43,0))
        else:
            off=V((0,0,height*.44))
        beam(mat,a,c,w*.35,height)
        for sign in (-1,1):
            beam("oxide",a+off*sign,c+off*sign,w,height*.20)

    def vertical_plate(mat,x,yz,thick):
        pts=[V((x,y,z)) for y,z in yz]
        kit["thicken"](b,mat,pts,[p-V((thick,0,0)) for p in pts],[tuple(range(len(pts)))])

    def perforated_span(name,x1,x2,y,z):
        b.begin(name)
        beam("gun",(x1,y,z),(x2,y,z),.46,.85)
        for j in range(7):
            x=x1+(x2-x1)*(j+.5)/7
            box("steel",(x,y-.26,z),(.28,.12,.42),.035)

    b.begin("Shaft | rear pressure wall")
    for j,(x,w) in enumerate([(-3.1,3.25),(.45,3.6),(4.11,3.48),(7.16,2.44)]):
        box("steeldk",(x,5.80,1.06),(w,1.01,23.1-j*.14),.23)
        for k in range(4):
            z=-8.3+5.8*k
            box("gun" if j%2 else "rustdk",(x,5.16,z),(w-.14,.29,4.72),.18)
        ibar((x-w*.46,4.9,-10.75),(x-w*.46,4.9,12.29),.38,.39)
    # Stairs and passenger-scale wall fixtures are exposed inside each vacant landing.
    for j,z in enumerate((-10.25,-2.72,4.80)):
        b.begin("Landing %d | loading threshold"%(j+1))
        deck("oxide",[(-3.58,1.43),(-2.91,.77),(-1.0,.77),(-.68,.98),(6.40,.98),
             (6.83,.76),(8.18,1.13),(8.31,5.05),(-3.61,5.06)],z,.44)
        for n in range(5):
            x=-3.28+n*2.24
            box("steel",(x+1.03,2.92,z+.239),(2.14,3.80,.08),.09)
        for k in range(5):
            x=.06+k*.86
            deck("orange",[(x,1.23),(x+.39,1.23),(x+.78,2.0),(x+.38,2.0)],z+.297,.031)
        beam("steel",(-3.26,.92,z+.05),(8.28,.92,z+.05),.18,.32)
        for x in (-2.85,7.58):
            for k in range(3):
                y=1.46+k*1.23
                beam("oxide",(x,y,z+.30),(x,y,z+1.02),.096,.11)
            beam("orange",(x,1.46,z+1.01),(x,3.92,z+1.01),.12,.11)
        for y in (2.16,4.31):
            ibar((-3.46,y,z-.37),(8.23,y,z-.37),.31,.41)
        box("slate",(1.77,4.94,z+2.36),(2.27,.32,.54),.09)
        for k in range(3):
            box("win",(1.05+k*.69,4.756,z+2.37),(.54,.04,.12),.018)
        for x in (-2.74,6.83):
            box("steel",(x,4.81,z+1.30),(.33,.32,1.96),.047)
            box("win",(x,4.626,z+1.61),(.087,.038,.23),.014)
        box("rustdk",(-.26,4.77,z+1.05),(1.04,.47,1.51),.088)
        box("verd",(-.27,4.50,z+1.29),(.80,.12,.60),.042)

    b.begin("Shaft | intact guide and bowed guide")
    for side,x,low in [(1,8.78,-11.36),(-1,-4.55,-11.53)]:
        track=[(x+(.56 if side<0 else 0),-.73,low),(x+.10,-.56,-5.12),
               (x,-.50,3.68),(x,-.50,12.86)]
        for a,c in zip(track,track[1:]):
            ibar(a,c,.79,.63)
            beam("steel",V(a)+V((-.10*side,-.47,0)),V(c)+V((-.10*side,-.47,0)),.36,.23)
        for j,z in enumerate((-7.7,-.30,7.54)):
            box("oxide",(x,-.82,z),(1.06,.93,.99),.13)
            for k in (-.32,.32):
                box("steel",(x+k,-1.31,z),(.13,.049,.44),.024)
        for z in (-9.03,-1.50,6.02):
            beam("gun",(x,.03,z),(x,5.13,z+.61),.37,.44)
    # The right side retains its pressure skin. The sheared left side is mostly framing.
    b.begin("Shaft | strip frames and rupture")
    for z in (-10.25,-2.73,4.79,12.54):
        for x,reach in [(-4.26,(-4.7 if z>8 else -2.3)),(8.84,-2.52)]:
            ibar((x,5.31,z),(x,reach,z+.24),.65,.58)
        arm=-8.1 if z>7 else (-6.43 if z>-2 else -5.14)
        ibar((-.21,5.43,z),(arm,5.43,z-.17),.42,.49)
        if z>1:
            ibar((-4.10,1.28,z),(arm-.51,.51,z-.63),.34,.41)
    for y,z0,z1 in ((-.62,-10.92,12.4),(2.08,-11.22,14.07),(4.94,-9.81,12.5)):
        ibar((9.04,y,z0),(9.04,y,z1),.63,.70)
    for j,(z0,z1,y0,y1,mat) in enumerate([(-10.79,-6.20,-2.90,1.43,"verd"),(-10.59,-6.37,1.54,5.47,"rust"),
        (-6.04,-1.19,-2.49,1.91,"chalk"),(-5.99,-1.07,2.05,5.44,"verd"),
        (-.95,3.91,1.44,5.74,"faded"),(.07,3.72,-2.05,1.36,"verd"),
        (4.05,8.26,-1.90,2.02,"verd"),(4.04,8.31,2.16,5.62,"chalk"),
        (8.38,11.72,-2.21,1.79,"verd"),(8.44,12.0,1.91,5.31,"faded")]):
        vertical_plate(mat,9.53,[(y0,z0+.45),(y0+.31,z0+.04),(y1-.34,z0),(y1,z0+.30),
            (y1,z1-.19),(y1-.36,z1-.06),(y0+.33,z1),(y0,z1-.39)],.39)
    vertical_plate("verd",9.55,[(-2.83,-10.04),(-2.65,-8.75),(-1.59,-9.36),(-1.68,-11.56),
        (-2.63,-12.54),(-2.48,-11.73),(-3.41,-12.08),(-3.23,-11.19),(-3.85,-11.21)],.28)
    for n in range(3):
        zz=5.47+n*.20
        vertical_plate("orange",9.572,[(-1.65+n*.74,zz),(-1.22+n*.74,zz),(-.78+n*.74,zz+1.95),
                                      (-1.22+n*.74,zz+1.95)],.028)

    b.begin("Shaft | roof and surviving winch")
    for row,(y0,y1) in enumerate([(-2.36,.42),(.56,3.17),(3.31,6.16)]):
        for col,(x0,x1) in enumerate([(-7.14,-2.61),(-2.48,.53),(.67,4.47),(4.6,9.62)]):
            ys=y0+row*.06
            edge=[(x0+.33,ys),(x1-.34,ys),(x1,ys+.20),(x1,y1-.41),(x1-.27,y1),(x0+.24,y1)]
            if col==0:
                edge += [(x0-.93,y1-.27),(x0-.43,y1-.68),(x0-.99,y1-.75),(x0-.64,ys+.98),
                         (x0-1.37,ys+.83),(x0-.77,ys+.53)]
            else: edge += [(x0,ys+.32)]
            deck(("verd","chalk","verd","faded","rust")[(row+col)%5],edge,12.87+.10*row,.34)
    for x in (-1.68,6.94):
        box("girder",(x,2.31,13.16),(1.09,4.13,.53),.16)
        box("verd",(x,2.02,13.64),(1.48,2.45,.63),.15)
    h["tube_axis"]("steel",(-1.63,2.05,13.91),(1,0,0),[(.76,0),(.76,7.99)],12)
    for x,l in [(-1.11,.50),(.16,3.15),(3.88,1.11),(5.54,.56)]:
        h["tube_axis"]("gun",(x,2.05,13.91),(1,0,0),[(.84,0),(.88,.09),(.88,l),(.81,l+.08)],12)
    box("oxide",(7.75,3.26,13.51),(2.95,1.85,1.22),.22)
    for y in (-.14,.44):
        beam("rust",(8.1,y,13.03),(8.3,y,15.22),.18,.21)
    for x in (1.10,1.69):
        kit["tube"](b,"steel",[(x,1.73,14.71),(x,.93,14.19),(x-.28,.62,13.36),
             (x-.34,.36,12.04),(x-.5,.29,10.68)],.107,smooth=3)
    perforated_span("Shaft | hoist beam", -4.10,8.99,-.21,12.41)
    b.begin("Shaft | coolant jacket")
    path=[(8.49,4.13,13.08),(9.99,4.13,12.78),(10.18,3.81,12.36),(10.18,2.15,11.35),
          (10.18,1.72,10.73),(10.18,1.72,5.12),(10.18,1.18,4.60),(10.18,-.10,4.57),
          (10.18,-.60,4.03),(10.18,-.60,1.18),(9.61,-.60,.65)]
    kit["tube"](b,"verd",path,.46,sides=10,smooth=3)
    for j in (2,4,5,7,9):
        a,c=V(path[j]),V(path[j+1]);d=(c-a).normalized()
        kit["can"](b,"rust",a-d*.04,c,[(.52,0),(.52,.24)],10)

    b.begin("Shaft | broken side decks")
    for j,z in enumerate((-10.34,-2.82,4.77)):
        deck("rustdk",[(-4.04,4.95),(-6.64,4.73),(-7.12,4.12),(-6.76,4.07),(-7.0,3.73),
              (-6.58,3.65),(-6.94,3.12),(-5.65,3.22),(-5.91,2.73),(-4.08,2.74)],z,.31)
        if j!=0:
            ibar((-4.50,4.91,z+.14),(-6.05,4.65,z-1.17),.30,.38)
        for y in (3.32,4.37): box("steel",(-5.16,y,z+.19),(.71,.56,.11),.035)
    for zz,yy in ((6.84,.38),(1.54,3.51),(-5.20,.05),(10.4,4.77)):
        pts=[(yy-.48,zz-.22),(yy+.08,zz-.15),(yy+.32,zz-.23),(yy+.55,zz+.03),
             (yy+.12,zz+.13),(yy+.18,zz+.26),(yy-.21,zz+.19),(yy-.53,zz+.06)]
        vertical_plate("rust",9.566,pts,.028)
    for j,yy in enumerate((2.75,3.96)):
        axis=V((0,0,1))
        h["tube_axis"]("steel",(9.92,yy,-4.04),axis,[(.27,0),(.41,.21),(.43,.51),(.43,2.44),(.35,2.73),(.18,2.85)],10)
        for zz in (-3.46,-1.75):
            h["tube_axis"]("rust",(9.92,yy,zz),axis,[(.457,0),(.457,.16)],10)
    vertical_plate("gun",10.36,[(2.15,-.88),(4.67,-.88),(4.84,-.64),(4.64,-.35),
                  (2.31,-.35),(2.11,-.51)],.76)
    for j in range(3):
        vertical_plate("win",10.385,[(2.49+j*.64,-.73),(2.92+j*.64,-.73),
                   (2.92+j*.64,-.60),(2.49+j*.64,-.60)],.028)

    with b.push(T(-10.60,-7.35,-4.30) @ R("Z",-7) @ R("Y",13) @ R("X",-13)):
        b.begin("Carriage | deck torn from guides")
        outline=[(-4.6,-2.52),(-4.18,-3.02),(3.98,-3.02),(4.60,-2.51),(4.60,2.43),(3.90,2.76),
                 (1.88,2.76),(1.58,2.52),(-3.97,2.76),(-4.60,2.30)]
        deck("gun",outline,0,.66)
        for j in range(4):
            box("steel",(-3.37+j*2.24,0,.36),(2.13,5.38,.15),.13)
        for x in (-4.11,4.11):
            ibar((x,-2.89,-.70),(x,2.75,-.70),.49,.69)
            ibar((x,2.20,-.70),(x,2.38,5.67),.49,.60)
            box("faded",(x,2.38,5.68),(.90,.81,.41),.12)
            for z in (.04,1.56):
                h["tube_axis"]("rust",(x-.43,2.22,z),(1,0,0),[(.44,0),(.49,.15),(.49,.67),(.41,.84)],10)
            for y in (-2.36,1.21):
                beam("oxide",(x,y,.46),(x,y,1.23),.15,.19)
            beam("orange",(x,-2.36,1.22),(x,1.21,1.22),.14,.15)
        box("faded",(.01,-2.78,.25),(7.49,.39,.88),.12)
        for x in (-2.34,-1.72,-1.10):
            box("orange",(x,-2.999,.33),(.32,.025,.48),.007)
        b.begin("Carriage | strapped cases")
        for j,(x,y,z,w,l,hgt,mat) in enumerate([(-2.12,-.63,.48,3.47,2.08,1.77,"verd"),
                (1.44,-.71,.48,3.30,1.94,1.53,"faded"),(-1.82,1.20,.48,3.37,1.32,1.90,"steel"),
                (1.67,1.17,.48,3.24,1.45,2.0,"verd"),(-.65,.43,2.52,3.26,1.56,1.14,"faded")]):
            box(mat,(x,y,z+hgt/2),(w,l,hgt),.20)
            box(mat,(x,y,z+hgt),(w+.05,l+.05,.20),.09)
            for dx in (-.27*w,.28*w):
                pts=[(x+dx,y-l/2-.029,z+.07),(x+dx,y-l/2-.029,z+hgt+.14),
                     (x+dx,y+l/2+.029,z+hgt+.14),(x+dx,y+l/2+.029,z+.06)]
                for a,c in zip(pts,pts[1:]): beam("orange" if j!=1 else "rust",a,c,.15,.058)
                box("steel",(x+dx,y-.09,z+hgt+.17),(.23,.33,.09),.034)
        box("slate",(1.43,-.28,-.64),(2.63,1.18,.41),.14)
        for x in (.76,1.39,2.02): box("win",(x,-.27,-.86),(.39,.33,.047),.018)

    with b.push(T(-5.20,-6.50,-19.42) @ R("Y",-16) @ R("Z",8)):
        b.begin("Counterweight | separated plate stack")
        for z in (-1.25,-.67,-.09,.49):
            box("faded",(.03,-.01,z),(3.19,1.76,.54),.17)
        for x in (-1.45,1.45):
            box("rust",(x,-.02,-.29),(.21,1.91,2.65),.08)
        for x in (-.49,.47):
            h["tube_axis"]("steel",(x-.22,0,1.03),(1,0,0),[(.52,0),(.52,.43)],10)
            kit["tube"](b,"steel",[(x,.27,1.19),(x+.13,.32,1.75),(x+.14,.21,2.20),(x+.06,.26,2.83)],.078,smooth=2)
        box("oxide",(0,-.95,-.26),(2.53,.12,1.92),.08)
        for x in (-.64,-.14,.36):
            beam("orange",(x,-1.03,-.78),(x+.31,-1.03,.29),.19,.06)
