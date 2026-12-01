"""Sheared flight-deck section with an uninterrupted axial approach."""
import math
from random import Random

from mathutils import Matrix, Vector


VIEW = (-.83, -.86, .61)


def build(h):
    h["kit"]["INK"] = .029
    with h["b"].push(Matrix.Scale(.376, 4)):
        build_shell(h)


def build_shell(h):
    b, kit = h["b"], h["kit"]
    box, beam, axle = h["box"], h["beam"], h["tube_axis"]
    deck = h["deck_plate"]
    inner = [(-7.56,-3.08),(-7.80,-2.48),(-7.80,.90),(-7.46,1.70),
             (-6.48,2.72),(-5.62,3.04),(-2.08,3.04),(2.08,3.04),
             (5.62,3.04),(6.48,2.72),(7.46,1.70),(7.80,.90),
             (7.80,-2.48),(7.56,-3.08)]
    outer = [(-7.75,-3.60),(-9.22,-2.70),(-9.72,.96),(-9.55,2.30),
             (-8.05,4.04),(-6.40,5.22),(-2.40,5.95),(2.31,6.13),
             (5.97,5.71),(7.90,4.75),(9.22,2.96),(9.70,1.55),
             (9.12,-2.38),(8.17,-3.56)]
    rear = [5.80,3.43,.42,-2.95,-4.94,-4.05,-1.36,4.03,
            10.68,12.28,12.48,12.26,11.05,10.12]
    lead = [-10.98,-10.96,-10.82,-10.96,-11.42,-11.59,-11.31,
            -9.78,-9.58,-10.54,-11.03,-10.94,-11.0,-10.9]

    def part(name):
        b.begin("Flight deck | " + name)

    def interp(values, s):
        i = min(len(values)-2, int(s))
        return values[i]*(i+1-s) + values[i+1]*(s-i)

    inside = [Vector(q) for q in inner]
    skin = [Vector(q) for q in outer]

    def pos(x, s, layer):
        v = interp(inside,s).lerp(interp(skin,s),layer)
        return Vector((x,v.x,v.y))

    def sheet(mat, coords, layer, under):
        upper = [pos(x,s,layer) for x,s in coords]
        lower = [pos(x,s,under) for x,s in coords]
        kit["thicken"](b,mat,upper,lower,[tuple(range(len(upper)))])

    def band(mat, x, width, lo, hi, depth, crown=None):
        stations = [lo]+[i for i in range(1,13) if lo<i<hi]+[hi]
        rings = []
        for s in stations:
            rise=depth[1]
            if crown is not None:
                rise+=(crown-rise)*min(1,max(0,s-3),max(0,10-s))
            rings.append([pos(x-width/2,s,depth[0]),pos(x+width/2,s,depth[0]),
                          pos(x+width/2,s,rise),pos(x-width/2,s,rise)])
        b.emit(mat,*kit["loft"](rings))

    part("Deck beams and threshold")
    for y, end in [(-7.71,5.77),(-5.17,6.99),(-2.63,8.48),(0,10.48),
                   (2.62,10.62),(5.15,11.1),(7.73,10.36)]:
        beam("girder",(-11.38,y,-3.57),(end,y,-3.57),.30,.36)
        beam("rust",(-11.42,y,-3.78),(end+.11,y,-3.78),.52,.14)
    for x in (-11.20,-7.09,-2.02,3.06):
        box("steel",(x,0,-3.48),(.42,16.30,.48),.075)
    box("steel",(7.97,2.0,-3.48),(.42,12.30,.48),.075)
    for i in range(7):
        yl=-7.91+i*2.26
        shift=.48*((i+1)%3)
        ends=[-11.80-.11*(i%2),-8.39+shift,-3.93+shift,1.42+shift,
              4.96+.32*shift,(5.49,6.83,8.31,9.87,10.51,10.33,10.83)[i]]
        for j,(a,c) in enumerate(zip(ends,ends[1:])):
            shape=[(a+.031,yl+.031),(c-.17,yl+.031),(c-.025,yl+.24),
                   (c-.025,yl+2.23),(a+.17,yl+2.23),(a+.031,yl+2.05)]
            if j==4 and i in (1,3):
                shape[2:4]=[(c+.22,yl+.53),(c-.68,yl+.76),(c-.50,yl+1.29),
                            (c-.81,yl+1.53),(c-.30,yl+2.23)]
            deck(("gun","steel","steeldk","gun")[(i*3+j)%4],shape,-3.18,.19)
        box("faded" if i%3 else "rust",(ends[0]-.02,yl+1.13,-3.28),
            (.29,2.12,.30),.06)
    for y in (-4.50,4.50):
        for x in (-9.83,-4.61,.49,5.27):
            box("tan",(x,y,-3.069),(1.92,.105,.035),.013)
    for y in (-6.68,-5.94,5.94,6.68):
        deck("orange",[(-11.53,y-.15),(-10.55,y+.13),(-10.55,y+.42),
                       (-11.53,y+.14)],-3.064,.039)
    for y in (-3.45,-2.65):
        deck("orange",[(3.30,y),(5.37,y),(5.72,y+.30),(3.64,y+.30)],-3.059,.044)

    part("Pressure liners and deep portal ribs")
    frames = [-10.58,-7.39,-3.55,.60,4.59,8.52]
    for j,(a,c) in enumerate(zip(frames,frames[1:])):
        for s in range(13):
            far0=min(c+.08,rear[s]-.65)
            far1=min(c+.08,rear[s+1]-.65)
            if min(far0,far1)<a+.08:
                continue
            sheet(("steeldk","gun","steel")[(j+2*s)%3],
                  [(a-.08,s),(far0,s),(far1,s+1),(a-.08,s+1)],.255,.21)
    for k,x in enumerate(frames):
        crown=.12 if k==0 else None
        sections=[(0,13)] if k<2 else {
            2:[(0,3.86),(5.11,13)], 3:[(0,2.15),(6.38,13)],
            4:[(0,.79),(7.28,13)], 5:[(7.83,12.9)]}[k]
        for lo,hi in sections:
            band("girder",x,.51,lo,hi,(.025,.72),crown)
            band("gun" if k else "faded",x-.24,.14,lo,hi,(.012,.325),crown)
            band("oxide",x+.23,.11,lo,hi,(.04,.41),crown)
    for s in (1.31,1.90,3.57,5.91,7.93,10.27,11.14,11.75):
        end=interp(rear,s)-.72
        beam("steel",pos(-10.57,s,.15),pos(end,s,.15),.16,.105)
    for x in (-10.91,-3.87,4.27):
        for y in (-7.46,7.46):
            if y<0 and x>0: continue
            for z in (-2.30,.63):
                box("rustdk",(x,y,z),(.25,.45,.67),.095)
                box("win",(x-.153,y,z),(.06,.19,.39),.026)
        for y in (-3.28,3.28):
            if y<0 and x>0: continue
            box("steeldk",(x+.21,y,3.073),(.92,1.02,.25),.10)
            box("win",(x+.16,y,2.926),(.49,.69,.067),.032)

    part("Armor skeleton at the break")
    for n,s in enumerate((.46,1.53,2.55,3.40,4.52,5.48,6.72,7.50,8.51,
                          9.37,10.60,11.40,12.49)):
        end=interp(rear,s)+(1.96,.76,1.38,.39)[n%4]
        v=pos(end,s,.80)
        bent=v+Vector((.48*(-1)**n,.45*math.sin(n*2),.58*math.cos(n*1.27)))
        p=pos(end-1.35,s,.80)
        beam("girder",pos(-10.38,s,.80),p,.26,.25)
        beam("oxide",p,bent,.26,.25)
        beam("steel",p+Vector((0,0,.12)),bent+Vector((0,0,.12)),.40,.095)
    for x,lo,hi in [(1.8,.15,1.97),(1.8,6.63,12.85),
                    (5.54,7.41,13),(9.90,8.08,11.69)]:
        band("rustdk",x,.39,lo,hi,(.64,.99))
        band("oxide",x-.18,.12,lo,hi,(.75,.96))
    for x in (-7.43,-3.56,.60,4.59):
        for s in (2.79,9.76):
            if s<3 and x>-4: continue
            beam("girder",pos(x,s,.82),pos(x+2.39,s+.56,.85),.24,.22)
    beam("gun",pos(-1.75,1.13,.91),pos(-.67,1.89,.87),.27,.23)
    beam("faded",pos(-2.43,1.24,.99),pos(2.86,1.24,.99),.32,.18)
    part("Buckled roof battens")
    for x,s,reach,bend in [(1.22,6.62,2.63,-.38),(6.27,7.50,1.69,.45)]:
        origin=pos(x,s+.30,.81)
        elbow=pos(x,s,.78)
        end=elbow+Vector((bend,-reach,-.49))
        for p,q in [(origin,elbow),(elbow,end)]:
            beam("girder",p,q,.19,.39)
            beam("oxide",p+Vector((0,0,.19)),q+Vector((0,0,.19)),.42,.105)
    edge=pos(1.72,6.71,1.01)
    flap=[edge+Vector(v) for v in [(0,.48,.08),(1.38,.65,.10),(1.23,-.28,.19),
                                   (.74,-1.13,.58),(.59,-.69,.33),(-.12,-1.24,.69)]]
    kit["thicken"](b,"faded",flap,[p-Vector((0,0,.11)) for p in flap],[(0,1,2,5),(2,3,4,5)])
    part("Curved plated eyebrow and torn shoulders")
    rng=Random(105)
    for s in range(13):
        lane=["faded","chalk","verd","chalk","pale","chalk","pale","chalk",
              "verd","pale","chalk","faded","rust"][s]
        front0,front1=lead[s],lead[s+1]
        if s in (6,7,8):
            front0+=3.72 if s==6 else 4.56
            front1+=4.36 if s==6 else 4.04
        divisions=[[],[.52],[.40],[.73],[.28],[.61],[.65],
                   [.28,.73],[.39,.66],[.27,.78],[.53],[.36,.84],[.60]][s]
        loops=[(front0,front1)]+[(front0+t*(rear[s]-front0),
                front1+t*(rear[s+1]-front1)+.19) for t in divisions]+[(rear[s],rear[s+1])]
        for j,((a0,a1),(c0,c1)) in enumerate(zip(loops,loops[1:])):
            mat=lane
            if s in (4,5) and j==1: mat="faded"
            if s in (7,8,9,10) and j==1: mat="verd"
            if s in (9,10,11) and j==0: mat="chalk"
            lo,hi=s+.009,s+.991
            if j==len(loops)-2 and s<8:
                cuts=[(0,0),(.31,.21),(.39,-.92),(.72,-.64),(1,0)] if s%2 else [
                    (0,0),(.45,-.18),(.55,-1.11),(.68,-.20),(1,0)]
                edge=[(c0+(c1-c0)*t+offset,lo+(hi-lo)*t) for t,offset in cuts]
            else:
                edge=[(c0-.058,lo),(c1-.21,hi-.09),(c1-.081,hi)]
            aa,ab=a0+.055,a1+.061
            coords=[(aa+.12,lo),*edge,(ab+.16,hi),(ab,hi-.083)]
            if j==0:
                coords.extend([(aa+(ab-aa)*.65+.13,lo+.65),
                               (aa+(ab-aa)*.60+.44,lo+.57),
                               (aa+(ab-aa)*.56+.08,lo+.56)])
            sheet(mat,coords,1.01,.91)
            if rng.random()<.42:
                n=rng.uniform(.16,.75)
                x=aa+(ab-aa)*n+.009
                chip=[(x,lo+n-.089),(x+.31,lo+n-.037),(x+.27,lo+n+.014),
                      (x+.72,lo+n+.055),(x+.54,lo+n+.100),(x+.16,lo+n+.035),
                      (x+.06,lo+n+.081)]
                sheet("oxide",chip,1.02,1.008)
    for s in (4.18,4.41,4.64):
        sheet("ochre",[(-10.28,s),(-8.01,s+.028),(-7.91,s+.165),(-10.18,s+.147)],1.026,1.009)

    part("Watch gallery and heavy lintel")
    def front_plate(mat,x,profile,depth):
        front=[Vector((x,y,z)) for y,z in reversed(profile)]
        back=[p+Vector((depth,0,0)) for p in front]
        kit["thicken"](b,mat,front,back,[tuple(range(len(front)))])

    front_plate("girder",-10.97,[(-6.46,2.83),(6.49,2.83),(6.21,3.68),
                                (5.64,3.90),(-5.84,3.84)],.96)
    for i,(yl,yr) in enumerate([(-6.32,-3.02),(-2.96,.04),(.10,3.56),(3.62,6.30)]):
        front_plate("verd" if i!=1 else "faded",-11.04,
                    [(yl+.12,2.93),(yr-.07,2.93),(yr,3.61),
                     (yr-.16,3.72),(yl,3.72)],.12)
    box("steel",(-9.53,.77,3.79),(1.98,11.32,.18),.11)
    for y in (-3.82,-1.54,.76,3.06,5.35):
        box("girder",(-8.64,y,4.39),(.48,.32,1.36),.08)
        beam("oxide",(-9.8,y,3.91),(-8.50,y,4.96),.14,.15)
    for y in (-2.42,2.10):
        box("rustdk",(-10.22,y,4.15),(.51,1.71,.54),.102)
        box("win",(-10.497,y,4.18),(.055,1.27,.138),.022)
    for y in (-3.45,-.70,1.05,3.53,5.04):
        beam("rust",(-10.17,y,3.87),(-10.17,y,4.27),.065,.065)
    beam("oxide",(-10.17,-3.45,4.27),(-10.17,5.04,4.27),.074,.074)

    part("Door hinge and armored cheek")
    for y,side in [(-9.43,-1),(9.29,1)]:
        x,z=-8.28,-.57
        axle("rustdk",(x,y,z),(0,side,0),[(1.54,0),(1.54,.38),(1.33,.58)],12)
        axle("gun",(x,y+side*.51,z),(0,side,0),[(1.25,0),(1.25,.27),(1.09,.39)],12)
        axle("oxide",(x,y+side*.86,z),(0,side,0),[(.87,0),(.87,.19),(.72,.27)],12)
        axle("faded",(x,y+side*1.1,z),(0,side,0),[(.57,0),(.57,.07)],10)
        for i in range(6):
            a=i*math.tau/6
            axle("faded",(x+1.12*math.cos(a),y+side*.82,z+1.12*math.sin(a)),
                 (0,side,0),[(.091,0),(.091,.085)],6)
        for x0,x1 in [(-10.71,-9.14),(-7.35,-5.28)]:
            beam("verd",(x0,y+side*.19,-1.71),(x1,y+side*.23,-1.64),.49,.53)

    part("Coolant riser and dorsal machinery")
    route=[(-11.17,8.08,-1.28),(-11.19,8.03,.41),(-11.29,7.77,1.70),
           (-11.34,6.87,2.12),(-11.21,6.46,2.70),(-10.71,5.99,4.07),
           (-9.87,5.84,4.46),(-7.31,5.65,4.72),(-6.57,4.89,5.76),
           (-5.66,4.54,6.03),(-2.93,4.54,6.03),(-2.43,4.53,5.85)]
    kit["tube"](b,"verd",route,.31,sides=10,smooth=3)
    for i in (0,2,4,6,8,9,10):
        p,q=Vector(route[i]),Vector(route[i+1]);d=(q-p).normalized()
        axle("oxide",p.lerp(q,.49)-d*.06,d,[(.365,0),(.365,.13)],10)
    for x,y,z in [(-4.39,.92,6.04),(5.82,4.16,5.96)]:
        for yy in (y-.55,y+.55):
            side=[Vector((x+dx,yy,z+dz)) for dx,dz in
                  [(-.87,-.09),(-.53,.58),(.64,.58),(.89,.23),(.87,-.08)]]
            kit["thicken"](b,"oxide",side,[v+Vector((0,.16,0)) for v in side],[(0,1,2,3,4)])
        box("faded",(x+.08,y+.07,z+.59),(1.41,1.53,.20),.12)
        box("rustdk",(x-.18,y+.06,z+.17),(.37,1.18,.30),.055)
    for x in (.46,1.10):
        axle("rustdk",(x,3.38,5.65),(0,0,1),[(.33,0),(.33,.51),(.20,.61)],8)
        axle("oxide",(x,3.38,6.20),(0,0,1),[(.118,0),(.118,.80),(.15,.84),(.14,.95)],8)
