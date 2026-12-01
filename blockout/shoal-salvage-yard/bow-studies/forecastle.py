"""Split forecastle for the Shoal salvage hulk. Forward is negative X."""


def build(h):
    b = h["b"]
    beam, armor, box = h["beam"], h["armor"], h["box"]
    loft, vec = h["kit"]["loft"], h["Vector"]
    far = [
        (-17.68, 2.47, 4.14, .61, -.95), (-16.64, 1.97, 4.97, 1.04, -1.35),
        (-14.83, 1.66, 5.54, 1.54, -1.80), (-12.44, 1.46, 5.71, 1.86, -1.92),
        (-10.21, 1.26, 5.15, 2.12, -1.96), (-8.12, .92, 4.14, 2.02, -1.87),
        (-6.31, .52, 3.71, 1.91, -1.71), (-5.73, .72, 3.34, 1.77, -1.64)]
    near = [
        (-14.28, 1.89, 4.75, 1.12, -1.55), (-12.96, 1.63, 5.20, 1.43, -1.80),
        (-11.65, 1.48, 5.12, 1.69, -1.86), (-10.15, 1.25, 4.87, 1.91, -1.92),
        (-8.15, .86, 4.04, 2.06, -1.85), (-6.33, .52, 3.56, 1.91, -1.68),
        (-5.88, .75, 3.13, 1.74, -1.61)]
    # Ten facets describe a deep side wall, beveled roof, armored chine and keel.
    contour = [(0,.58),(.13,.92),(.31,1.0),(.71,.97),(.91,.82),(1.0,.57),
               (.98,.20),(.81,.025),(.36,0),(.075,.19)]

    def section(stations,x):
        for left,right in zip(stations,stations[1:]):
            if x<=right[0]:
                t=max(0,(x-left[0])/(right[0]-left[0]))
                return [left[k]+t*(right[k]-left[k]) for k in range(1,5)]
        return stations[-1][1:]

    def p(stations,side,x,u,v,lift=0):
        inner,outer,top,bottom=section(stations,x)
        return vec((x,side*(inner+(outer-inner)*u),bottom+(top-bottom)*v+lift))

    def skin(st,s,xa,xb,index,mat):
        a,c=contour[index],contour[(index+1)%len(contour)]
        across_a=.04 if index in (0,4,5) else .018
        across_c=1-across_a
        us=[a[0]+(c[0]-a[0])*k for k in (across_a,across_c)]
        vs=[a[1]+(c[1]-a[1])*k for k in (across_a,across_c)]
        # A near-vertical side plate needs a lateral offset to clear the casting.
        out_y=s*(.071 if index in (4,5,6) else -.070 if index in (0,9) else 0)
        out_z= .066 if index in (0,1,2,3,4) else -.052 if index in (6,7,8) else 0
        t=vec((0,out_y,out_z))
        pts=[p(st,s,xx,us[j],vs[j])+t for xx,j in ((xa,0),(xb,0),(xb,1),(xa,1))]
        back=[v-t*1.3 for v in pts]
        h["kit"]["thicken"](b,mat,pts,back,[(0,1,2,3)])

    def cheek(st,s,name):
        b.begin(name + " | casting")
        core=[[p(st,s,row[0],u,v) for u,v in contour] for row in st]
        b.emit("steeldk",*loft(core))
        b.begin(name + " | segmented armor")
        palette=[("rust","gun","oxide"),("faded","rust","faded","faded"),("verd","verd","faded","oxide"),
                 ("verd","faded","verd","rust"),("gun","oxide","gun","verd"),
                 ("rustdk","gun","rust","gun"),("gun","rustdk","gun"),("girder","gun"),
                 ("gun","girder"),("steel","gun")]
        for i,(left,right) in enumerate(zip(st,st[1:])):
            for edge in range(len(contour)):
                row=palette[edge]
                skin(st,s,left[0]+.018,right[0]-.022,edge,row[(i+(1 if s<0 else 0))%len(row)])
        b.begin(name+" | launch rail")
        path=[p(st,s,r[0]+.02,.002,.49)+vec((0,-s*.060,0)) for r in st[:-1]]
        path.append(p(st,s,st[-1][0],.002,.49)+vec((0,-s*.060,0)))
        for a,c in zip(path,path[1:]):
            beam("steel",a,c,.105,.16)
        for r in st[1:-2]:
            x=r[0]
            q=p(st,s,x,.002,.49)
            beam("rust",q+vec((.02,-s*.07,-.15)),q+vec((.14,-s*.07,.18)),.19,.085)

    cheek(far,1,"Forecastle | intact launch cheek")
    cheek(near,-1,"Forecastle | shorn launch cheek")

    def roof(st,s,coords,mat):
        pts=[]
        for x,u in coords:
            a,c=next((a,c) for a,c in zip(contour,contour[1:]) if a[0]<=u<=c[0])
            v=a[1]+(c[1]-a[1])*(u-a[0])/(c[0]-a[0])
            pts.append(p(st,s,x,u,v,.138))
        armor(mat,pts,.045)

    b.begin("Forecastle | retired hangar markings")
    for st,s,stops in [(far,1,[(-16.49,-14.98),(-14.67,-12.60),(-12.29,-10.37)]),
                       (near,-1,[(-14.10,-13.02),(-12.81,-11.81)])]:
        for xa,xb in stops:
            roof(st,s,[(xa,.18),(xb,.18),(xb,.245),(xa+.07,.245)],"orange")
    for st,s,x,u in [(far,1,-15.96,.48),(far,1,-13.21,.63),(near,-1,-12.54,.47)]:
        roof(st,s,[(x-.37,u),(x+.16,u-.06),(x+.34,u-.01),(x+.06,u+.018),
                   (x+.15,u+.046),(x-.18,u+.04)],"oxide")
    b.begin("Forecastle | port shoulder vent")
    for i in range(4):
        x=-10.76+i*.29
        q=p(far,1,x,.52,1,.06)
        box("gun",q,(.18,.68,.14),.055)
    # The bay terminates at a recessed pressure door; its mouth has no cross-member.
    b.begin("Forecastle | recessed hangar end")
    h["spine_shell"]("gun",[(-9.1,2.94,2.46,.38,.02),(-8.40,3.95,2.96,.55,.05),
                            (-7.05,4.51,3.35,.64,.16),(-5.70,5.09,3.68,.70,.16)])
    armor("verd",[(-9.07,-.98,1.28),(-8.50,-1.34,1.54),(-7.04,-1.48,1.90),
                  (-6.31,-1.21,1.96),(-6.48,1.44,1.96),(-7.04,1.55,1.90),(-8.58,1.30,1.51),
                  (-9.07,.94,1.28)],.13)
    box("slate",(-9.118,0,.01),(.16,2.43,1.96),.16)
    for s in (-1,1):
        box("steel",(-9.216,s*.55,-.01),(.08,1.03,1.58),.064)
        for j in range(3):
            box("gun",(-9.264,s*.55,-.44+.41*j),(.036,.88,.048),.014)
        box("oxide",(-9.277,s*1.16,-.02),(.15,.14,1.61),.043)
    for y in (-.87,.87):
        box("win",(-9.258,y,.85),(.055,.19,.067),.013)
    b.begin("Forecastle | exposed deck ends")
    shelves=[
        (-.92,[(-15.53,-4.51),(-15.31,-4.04),(-15.47,-3.86),(-15,-3.57),(-15.19,-3.41),
               (-14.91,-3.18),(-15.08,-2.66),(-14.75,-2.4),(-14.84,-2.12),
               (-14.30,-1.94),(-13.41,-1.77),(-13.34,-4.80)]),
        (.06,[(-15.29,-4.24),(-15.04,-3.92),(-15.25,-3.66),(-14.75,-3.44),(-14.88,-3.15),
              (-14.62,-3.19),(-14.75,-2.76),(-14.35,-2.59),(-14.45,-2.31),(-14.06,-2.18),
              (-13.38,-1.94),(-13.31,-4.62)])]
    for z,outline in shelves:
        h["deck_plate"]("oxide" if z<0 else "faded",outline,z,.16)
    for y,length in [(-2.21,.90),(-3.52,1.15),(-4.27,1.36)]:
        beam("girder",(-14.07,y,-.83),(-14.06-length,y-.08,-.91),.17,.25)
        beam("steel",(-14.07,y,-.69),(-14.05-length,y-.08,-.76),.23,.057)
    for y in (-2.36,-3.38,-4.09):
        box("gun",(-14.62,y,-.44),(.28,.22,.81),.033)
    # The peel exposes both deck edges while preserving the mass of the shorter cheek.
    armor("verd",[(-14.03,-4.62,.86),(-14.35,-4.73,.72),(-14.73,-4.63,.66),
                  (-14.69,-4.41,.67),(-15.05,-4.51,.57),(-14.88,-4.23,.59),
                  (-15.11,-4.20,.51),(-14.92,-3.98,.51),(-14.54,-3.87,.66),(-14.07,-3.91,1.02)],.135)
