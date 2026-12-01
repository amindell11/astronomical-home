"""Fractured shell backbone and four individually placeable parts from its wreck."""
import math
from mathutils import Matrix, Vector


def _rod(h, color, a, c, r, sides=10):
    h["kit"]["can"](h["b"],color,a,c,[(r,0),(r,(Vector(c)-Vector(a)).length)],sides)


def _lathe(h, color, a, c, profile, sides=12):
    h["kit"]["can"](h["b"],color,a,c,profile,sides)


def _sheet(h, mat, pts, direction):
    pts=list(map(Vector,pts))
    h["kit"]["thicken"](h["b"],mat,pts,[p-Vector(direction) for p in pts],[tuple(range(len(pts)))])


def _loft(h,color,rings):
    h["b"].emit(color,*h["kit"]["loft"](rings))


def build_keel(h):
    b,kit=h["b"],h["kit"]
    transform=kit["R"]("X",-22).to_3x3()
    def pt(x,y,z):
        twist=math.radians(11*math.sin((x+1)*.18)+max(0,abs(x)-6)*2*(1 if x>0 else -1))
        ca,sa=math.cos(twist),math.sin(twist)
        return transform@Vector((x,y*ca-z*sa+.48*math.sin(x*.23),z*ca+y*sa+.33*math.sin(.27*x+.83)))
    def rail(mat, coords,w,d):
        for a,c in zip(coords,coords[1:]):
            h["beam"](mat,pt(*a),pt(*c),w,d)
    def rib(x,shape):
        for y,z in zip(shape,shape[1:]):
            for mat,dx,thick in (("rust",-.22,.13),("girder",0,.20),("rust",.22,.12)):
                a=(x+dx,y[0],y[1]); c=(x+dx,z[0],z[1])
                rail(mat,[a,c],thick,.33 if not dx else .43)
    cross=[(-1.93,.84),(-1.29,1.62),(.40,1.87),(1.54,1.54),(2.21,.81),
           (2.24,-.24),(1.26,-1.18),(-.12,-1.53),(-1.71,-1.13)]
    b.begin("Keel | split rolled flanges")
    for j,(y,z) in enumerate([(-1.89,.84),(.42,1.82),(2.18,.80),(2.20,-.23),
                             (1.26,-1.16),(-.12,-1.55),(-1.72,-1.12)]):
        starts=(-8.72,-10.15,-8.94,-9.91,-9.25,-8.53,-7.89)
        ends=(8.19,8.64,9.75,8.94,9.67,10.34,8.74)
        xs=[starts[j],-6.85,-3.42,-.54,2.08,5.31,7.4,ends[j]]
        path=[(x,y+(.18 if k==0 else .24 if k==len(xs)-1 else 0)*(-1)**j,
               z+(.27 if k==0 else .32 if k==len(xs)-1 else 0)*(-1)**j) for k,x in enumerate(xs)]
        rail("girder",path,.24,.37)
        rail("rust",[(x,y,z+.17) for x,y,z in path],.39,.11)
    b.begin("Keel | intermittent hoop frames")
    for j,x in enumerate((-7.26,-4.06,-.81,2.41,5.57,8.02)):
        shape=cross if j not in (0,5) else cross[1:-1]
        rib(x,shape)
    for j in (1,3,4):
        x=(-7.26,-4.06,-.81,2.41,5.57,8.02)[j]
        rail("rust",[(x,-1.68,-1.13),(x+.19,-2.02,-.64),(x+.33,-2.00,.30),(x+.23,-1.91,.81)],.22,.20)
    b.begin("Keel | broken coolant main")
    pipe=[(-9.45,-2.10,-.37),(-8.88,-2.01,-.32),(-7.24,-1.78,-.12),(-4.15,-1.63,-.14),
          (-1.14,-1.64,-.11),(2.42,-1.55,-.19),(5.51,-1.70,-.28),(7.82,-1.75,-.41)]
    for j,(a,c) in enumerate(zip(pipe,pipe[1:])):
        p,q=pt(*a),pt(*c)
        _rod(h,"verd" if j not in (0,4) else "gun",p,q,.355,12)
        d=q-p
        lo=p+d*.56
        _lathe(h,"oxide",lo,q,[(.35,0),(.43,.045),(.44,.19),(.38,.25)])
    mouth=pt(*pipe[0]); axis=(mouth-pt(*pipe[1])).normalized()
    _lathe(h,"oxide",mouth, mouth+axis,[(.35,-.21),(.45,-.08),(.45,.11),(.29,.11),(.28,-.08)])
    _rod(h,"slate",mouth-.064*axis,mouth-.043*axis,.273)
    # Inboard skin shades the pipe while the broken near side leaves its run visible.
    b.begin("Keel | hollow box liner")
    for j,(left,right) in enumerate([(-7.82,-6.3),(-5.95,-4.14),(-3.99,-1.09),(-.71,2.30),(2.58,5.50),(5.71,7.77)]):
        face=[pt(left,1.50,1.43),pt(right,1.62,1.27),pt(right-.31,2.15,.14),pt(right-.56,1.98,-.52),
              pt(left+.10,1.87,-.67),pt(left-.10,2.08,-.03)]
        _sheet(h,"slate" if j%3 else "gun",face,(0,.13,0))
    def height(y):
        for (y0,z0),(y1,z1) in zip(cross,cross[1:5]):
            if y<=y1: return z0+(z1-z0)*(y-y0)/(y1-y0)
        return .80
    def lid(name,mat,xy,raise_by=.12,lift=0):
        b.begin(name)
        pts=[pt(x,y,height(y)+raise_by+lift*max(0,(abs(x)-6)/3)) for x,y in xy]
        _sheet(h,mat,pts,transform@Vector((0,0,.145)))
    covers=[
      ("verd",[(-10.26,.38),(-9.97,.24),(-10.42,-.01),(-8.95,-.19),(-9.44,-.55),(-8.54,-.63),(-8.37,-.97),
               (-5.13,-.93),(-4.77,-.41),(-4.97,.42),(-7.15,.73),(-9.25,.89)],.34),
      ("faded",[(-9.07,1.11),(-8.21,.80),(-5.15,.48),(-4.81,.66),(-4.97,1.65),(-5.61,1.80),
                (-6.94,1.56),(-7.45,1.75),(-7.83,1.47),(-8.53,1.52)],.10),
      ("faded",[(-7.84,-1.26),(-5.12,-1.02),(-4.80,-.53),(-3.30,-.60),(-3.06,-1.46),(-4.11,-1.66),
                (-4.50,-1.98),(-5.73,-1.76),(-6.32,-1.91),(-6.49,-1.61),(-7.47,-1.64)],.24),
      ("verd",[(-4.80,-.44),(-4.38,-.85),(-2.16,-.80),(-1.81,-.33),(-1.0,-.51),(.26,-.36),(.79,.49),
               (-1.23,.77),(-2.13,.50),(-2.74,.68),(-4.75,.40)],.03),
      ("gun",[(-4.51,.54),(-1.79,.65),(-1.27,.88),(.52,.60),(1.04,1.34),(.71,1.72),(-2.62,1.66),
              (-3.02,1.28),(-4.58,1.61)],0),
      ("verd",[(.36,-.50),(2.05,-1.17),(2.43,-1.06),(3.13,-1.48),(4.72,-1.53),(5.05,-.25),
               (3.72,-.07),(2.95,.08),(2.62,.02),(1.38,.44)],.03),
      ("chalk",[(.57,.58),(2.79,.12),(3.57,.31),(4.69,-.02),(5.49,.62),(5.06,1.23),(5.22,1.65),
                (4.04,1.47),(3.73,1.65),(3.22,1.45),(1.22,1.69)],.18),
      ("verd",[(5.42,-.26),(6.62,-.75),(7.39,-.61),(7.84,-.96),(8.84,-.81),(8.36,-.53),(9.70,-.60),
               (9.41,-.35),(8.75,-.10),(9.19,-.07),(8.46,.20),(6.51,.40),(5.72,.55)],.50)]
    for j,(mat,outline,lift) in enumerate(covers):
        lid("Keel | sprung scarf plate %02d"%(j+1),mat,outline,.21 if j in (2,6) else .13,lift)
    b.begin("Keel | peeled scabs and yard marks")
    for x,y in ((-6.63,-.26),(-6.31,-.31),(3.72,-.82)):
        xy=[(x,y),(x+.16,y+.02),(x+.34,y+.36),(x+.18,y+.37)]
        _sheet(h,"orange",[pt(x,y,height(y)+.193) for x,y in xy],(0,0,.025))
    for x,y,l in [(-5.28,-.30,.6),(-3.05,-.43,.61),(2.08,.26,.39),(4.20,-.54,.43),(6.51,-.12,.57)]:
        xy=[(x,y),(x+l*.3,y-.13),(x+l*.58,y-.07),(x+l*.71,y-.12),(x+l,y+.03),(x+l*.42,y+.08)]
        _sheet(h,"oxide",[pt(x,y,height(y)+.219) for x,y in xy],(0,0,.025))
    b.begin("Keel | torn ventral plates")
    for left,right,color in [(-6.5,-4.2,"gun"),(-3.9,-.90,"rust"),(-.70,1.70,"verd"),(2.5,5.45,"gun"),(5.64,7.3,"oxide")]:
        pts=[pt(left,-1.65,-1.24),pt(right,-1.68,-1.26),pt(right+.36,-.38,-1.63),
             pt(right-.36,.21,-1.64),pt(right-.23,.45,-1.42),pt(left+.1,.67,-1.47)]
        _sheet(h,color,pts,(0,0,-.11))
    b.begin("Keel | hanging signal leads")
    for dx,dz in ((0,0),(.19,.24)):
        coords=[(-5.78+dx,-1.72,-.92),(-5.62+dx,-2.25,-1.50),(-5.20+dx,-2.20,-2.02-dz),
                (-4.60+dx,-2.16,-2.23-dz),(-3.91+dx,-1.81,-2.0-dz),(-3.47+dx,-1.69,-1.23)]
        kit["tube"](b,"rustdk" if not dx else "steel",[pt(*p) for p in coords],.059,sides=6,smooth=3)


def _elbow(h, scale=1, start=-52, stop=55):
    b=h["b"]
    def span(color,r,w,d,lo,hi,y=0):
        def profile(a):
            t=math.radians(a)
            return [Vector(((rr*math.sin(t))*scale,(y+dy)*scale,(rr*math.cos(t)-2.78)*scale))
                    for rr,dy in [(r-w/2,-d/2),(r+w/2,-d/2),(r+w/2,d/2),(r-w/2,d/2)]]
        n=math.ceil((hi-lo)/7)
        _loft(h,color,[profile(lo+(hi-lo)*k/n) for k in range(n+1)])
    span("oxide",3.23,.14,.80,start,stop)
    span("girder",2.76,.16,.76,start+2,stop-3)
    span("rust",3.00,.45,.21,start+1,stop-1)
    for a in (start+6,(start+stop)/2,stop-9):
        span("oxide",3.00,.60,.83,a,a+2)
        angle=math.radians(a+1)
        x,z=3*math.sin(angle)*scale,(3*math.cos(angle)-2.78)*scale
        _rod(h,"gun",(x,-.42*scale,z),(x,-.48*scale,z),.115*scale,8)


def build_scrap(h,i):
    b,kit=h["b"],h["kit"]
    if i==0:
        b.begin("Shell shard | surviving arched stringer")
        with b.push(kit["R"]("Z",12)@kit["R"]("X",-26)):
            _elbow(h,1.08,-53,55)
        b.begin("Shell shard | laminated glacis")
        def skin(x,y,z=0):
            return Vector((x,y,.65-.115*x*x-.06*abs(y)+.16*y+z))
        split=[(-2.86,-.48),(-2.64,-.75),(-3.08,-.89),(-2.28,-1.06),(-2.55,-1.31),(-1.73,-1.27),
               (-1.33,-1.49),(.32,-1.44),(.80,-1.12),(1.29,-1.20),(2.59,-1.02),(2.27,-.62),
               (2.68,-.40),(2.41,-.09),(1.35,-.22),(.74,-.08),(-1.68,-.13)]
        plates=[("verd",split),("chalk",[(-2.16,-.01),(-.75,-.025),(-.61,.74),(-1.27,1.0),(-1.7,.81),(-2.47,.89),(-2.21,.51),(-2.41,.38)]),
                ("faded",[(-.66,-.05),(.71,.04),(1.47,-.12),(2.31,.05),(2.86,.03),(2.57,.33),(2.84,.52),
                          (1.77,.61),(1.24,.99),(.62,.82),(-.45,1.15),(-.56,.72)])]
        for mat,poly in plates:
            _sheet(h,mat,[skin(x,y) for x,y in poly],(0,0,.13))
        for x in (.08,.42,.76):
            _sheet(h,"orange",[skin(x+a,-.93+c,.075) for a,c in [(0,0),(.16,.03),(.28,.44),(.12,.42)]],(0,0,.02))
    elif i==1:
        b.begin("Pressure bottle | cylinder and liner")
        a=(-1.67,0,0);c=(1.79,0,0)
        _lathe(h,"verd",a,c,[(.18,0),(.19,.17),(.34,.26),(.48,.51),(.52,.64),(.52,2.70),(.48,2.91),
                            (.33,3.04),(.25,3.18),(.22,3.30)])
        for x in (-1.15,.86):
            _lathe(h,"rust",(x,0,0),c,[(.49,0),(.56,.035),(.55,.14),(.49,.19)])
        _lathe(h,"gun",(1.41,0,0),c,[(.255,0),(.26,.12),(.31,.14),(.31,.26),(.17,.26),(.15,.12)],8)
        _lathe(h,"rustdk",a,c,[(.20,0),(.23,.13),(.27,.17)])
        b.begin("Pressure bottle | faded fill stripe")
        _lathe(h,"faded",(-.77,0,0),c,[(.526,0),(.526,.26)])
    elif i==2:
        b.begin("Severed hoop elbow")
        with b.push(kit["R"]("X",-41) @ Matrix.Scale(.86,4)):
            _elbow(h,.97)
            h["beam"]("rust",(-2.28,.17,-.96),(-2.56,.38,-1.17),.20,.115)
            h["beam"]("rustdk",(2.07,-.15,-.65),(2.39,-.43,-1.02),.18,.13)
    else:
        b.begin("Ejected pump | cast shell and damage")
        h["spine_shell"]("gun",[(-1.29,.77,.78,.18,.02),(-1.06,1.16,1.09,.19,.03),
                              (.76,1.16,1.09,.18,.02),(1.08,.88,.78,.15,0)])
        h["box"]("verd",(-.02,0,.59),(1.79,1.05,.18),.14)
        h["box"]("rustdk",(-.04,-.62,.02),(1.70,.17,.76),.09)
        for j in (-.20,0,.20):
            h["beam"]("faded",(-.69,-.73,j-.035),(.64,-.73,j+.02),.11,.10)
        for y in (-.32,.32):
            h["beam"]("oxide",(-1.10,y,-.18),(-1.68,y-.11,-.36),.12,.16)
        _lathe(h,"rust",(1.0,0,.08),(1.55,0,.08),[(.23,0),(.23,.15),(.14,.20),(.13,.42),(.20,.45),(.19,.54)],9)
        _rod(h,"slate",(1.52,0,.08),(1.55,0,.08),.11,8)
        for j,y in enumerate((-.31,.28)):
            _rod(h,"verd",(-.69,y,.77),(.39,y,.77),.15)
            for x in (-.48,.15):
                _rod(h,"oxide",(x,y,.77),(x+.09,y,.77),.18)
