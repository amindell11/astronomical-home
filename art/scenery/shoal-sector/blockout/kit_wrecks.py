from math import ceil
from kit_hardware import *
from geometry import shell_grid,arc
from world_standard import bell


def shell_rows(name,rows,thickness,mat):
    # The changing X limits describe the tear; the transverse samples carry the fold.
    top=[]
    for y,left,right,z,tilt in rows:
        for u in [0,.46,1]:
            x=left+(right-left)*u
            top.append(Vector((x,y,z+tilt*(u-.5))))
    shell_grid(name,top,len(rows),3,thickness,mat)


def broken_pipe(a,b,r):
    a,b=Vector(a),Vector(b)
    d=(b-a).normalized();u=d.cross(Z if abs(d.z)<.95 else Y).normalized();v=d.cross(u)
    l=(b-a).length
    sharp_stations(turned("Fractured pipe with exposed wall",a,d,u,v,[(0,r),(.78*l,r),(l,r*.94),(l,r*.64),(.72*l,r*.64)],HULL,18),18)
    cylinder("Remaining socket",a-d*.042,a+d*.104,r*1.24,IRON,16)


def berth():
    retain(('Ram cylinder','Launch piston','Ram collar','Berth cradle rib','Curved shell stringer','Peeled pressure skin',
            'Shredded upper armour','Clamshell hinge','Single lifeboat','Lifeboat umbilical','Cradle inner deck edge',
            'Launch skid','Release piston'))
    # Missing sheets expose the pressure ribs on different bays of the two halves.
    for sign,xx in [(-1,2.0),(1,5.1)]:
        candidates=sorted([o for o in objects('Peeled pressure skin') if sign*o.location.y>0],key=lambda o:abs(o.location.x-xx)+abs(o.location.z+.3)*.40)
        for o in candidates[:2]:bpy.data.objects.remove(o,do_unlink=True)
    with at(2.31,.13,-.63,-3):
        for yy in [-.44,.44]:
            bell(-1.65,yy,-.11,.19,.64)
        with at(.21,-.01,.53):housing("Emergency launch pressure cabin",3.04,1.42,.83,(.43,1.23),False)
        access(-1.28,0,.99,.33)
    for sign in [-1,1]:
        ribs=sorted([o for o in objects("Berth cradle rib") if o.location.y*sign>0],key=lambda o:o.location.x)
        low=[min([o.matrix_world@v.co for v in o.data.vertices],key=lambda p:p.z)+Z*.11 for o in ribs]
        a,b=low[1],low[4]
        side=Z.cross(b-a).normalized()
        for p in [a,b]:
            beam("Berth latch pedestal",p-Z*.15,p+Z*.48,.32,.38,IRON)
        short_truss("Peeling sill reinforcement",a+Z*.42,b+Z*.42,.37,.18,5)
        p=low[-1]
        broken_pipe(p,p+Vector((.87,sign*.24,-.20)),.14)
    with at(-5.79,0,-.16):
        slab("Ram inspection saddle",0,0,2.45,1.36,-.68,.20,.24,.075)
        louvres(-.62,.18,.203,.70,.58,4)
        access(.78,-.06,.207,.38)
    pipe_run("Split launch pressure line",[(-7.13,-.69,-.56),(-6.81,-1.0,-.23),(-4.95,-1.0,-.23),(-4.49,-.67,-.64)],.095,IRON)


def rib_hulk():
    retain(('Box keel','Keel diaphragm','Rolled rib flange','Transverse frame web','Buckled deck shelf',
            'Ruptured hull strake','Deck transverse','Deck plate remnant','Underdeck hanger',
            'Pressure bulkhead wing','Bulkhead hat section','Header over torn door'))
    # A surviving machinery bay anchors the aft end; the forward end trails open frames.
    for yy in [-1.90,1.84]:
        p=[(-10.67,yy-.66,-.62),(-5.93,yy-.64,-.46),(-5.23,yy-.14,-.29),(-6.34,yy+.62,-.29),(-10.39,yy+.58,-.58)]
        solid("Surviving deck wing",p,[(x,y,z+.15) for x,y,z in p],HULL,False)
    shell_rows("Retained stern armour",[(.38,-11.42,-7.49,.02,.34),(.78,-11.04,-6.04,.37,.38),
        (1.37,-11.10,-5.73,.61,.54),(1.68,-10.76,-6.77,.64,.52),(2.17,-10.42,-6.48,.54,.56),
        (2.73,-9.92,-7.05,.14,.48)],.21,HULL)
    for xx in [-9.65,-7.43]:
        girder("Stern shoulder knee",(xx,.49,-1.35),(xx,1.42,.68),.20,.26,IRON)
    for x in [-9.29,-6.60]:
        girder("Machine-room floor transverse",(x,-2.7,-.77),(x,2.41,-.77),.21,.30)
        for y in [-.90,.90]:beam("Floor knee",(x,y*.5,-1.60),(x,y,-.77),.16,.19,IRON)
    with at(-7.65,-.16,-.73):
        pressure_bottle(0,0,.64,4.57,.61)
        for x in [-1.41,1.23]:slab("Accumulator saddle",x,0,.41,1.27,-.12,.27,.10,.055,mat=IRON)
    shell_rows("Folded engine-room shoulder",[(-3.08,-11,-5.08,-.32,.63),(-2.69,-11.07,-4.12,-.22,.68),
        (-2.35,-10.82,-4.83,-.07,.72),(-2.0,-10.99,-4.03,.16,.80),(-1.67,-10.77,-5.31,.20,.86)],.15,PATCH)
    for j,x in enumerate([-7.94,-5.28,-2.59,.12,2.70,5.32]):
        beam("Deck edge compression chord",(x-.35,1.6,-1.30),(x+2.32,1.59+.18*sin(j),-.92),.15,.18,HULL)
        beam("Deck edge stay",(x,1.61,-1.21),(x,.51,-1.69),.16,.16,IRON)
    broken_pipe((-7.37,-.80,-.81),(-4.12,-.82,-.32),.18)
    broken_pipe((7.40,1.49,-.71),(10.3,1.13,-.88),.13)


def hinge_shard():
    retain()
    shell_rows("Fractured hatch shoulder",[(-.78,-1.14,.71,-.30,.20),(-.54,-1.24,1.05,-.25,.16),
        (-.34,-1.17,.62,-.22,.19),(-.14,-1.09,.32,-.13,.22),(.13,-1.03,.59,.16,.06),(.47,-.91,-.03,.43,-.12)],.13,HULL)
    girder("Exposed hatch frame",(-1.18,-.53,-.18),(1.24,.03,.01),.22,.26,IRON)
    beam("Jamb return",(-.99,-.51,-.26),(-.98,.39,.38),.15,.18,PATCH)
    shell_rows("Remaining outer armour lap",[(-.67,-.99,.14,-.22,.14),(-.49,-1.08,.29,-.13,.21),
         (-.28,-1.02,.07,-.06,.17),(-.02,-.90,-.26,.10,.18)],.12,PATCH)
    girder("Torn transverse hull rib",(-.47,-.40,-.14),(-.55,.76,.21),.21,.22,IRON)
    girder("Hatch jamb with broken end",(.74,-.04,.03),(.66,.80,.22),.18,.19,PATCH)
    beam("Hatch frame return",(-.56,.72,.21),(.14,.77,.22),.18,.14,HULL)
    cylinder("Sheared hinge",(-.90,.08,.20),(-.90,.32,.37),.105,IRON,12)


def pipe_chase():
    retain()
    def point(u,v):
        angle=-.55+1.86*v
        bend=-.66+1.00*u
        offset=1.31*sin(angle)-.44
        x=(3.74+offset)*sin(bend)+.40
        y=(3.74+offset)*cos(bend)-3.55
        z=-.71+1.31*cos(angle)+.17*sin(u*pi)
        return Vector((x,y,z))
    for j,(u0,u1) in enumerate([(0,.46),(.452,.76),(.75,.91)]):
        pts=[]
        for v in [k/9 for k in range(10)]:
            for u in [u0,(u0+u1)/2,u1]:
                p=point(u,v)
                if j==2:p.x+=((u-u0)/(u1-u0))*(.31*sin(17*v)-v*.64)
                p.z+=.055*j;pts.append(p)
        shell_grid("Curved duct skin",pts,10,3,.15,PATCH if j==1 else HULL)
    for u in [.13,.55,.79]:
        pipe_run("Exposed transverse frame",[point(u,j/11)-Z*.06 for j in range(12)],.104,IRON)
    for v,q in [(.20,(.67,-.23,-.15)),(.68,(.36,.09,-.48))]:
        path=[point(u,v)-Z*.10 for u in [.13,.38,.65,.8,.92]]
        pipe_run("Pipe inside open chase",path,.105,IRON)
        broken_pipe(path[-1],path[-1]+Vector(q),.119)
    p=point(.29,.27)
    slab("Chase joint cover",p.x,p.y,.58,.36,p.z-.045,p.z+.09,.076,.027,mat=PATCH)


def penetration():
    retain()
    shape=[(-2.81,-1.73),(-1.88,-2.13),(.13,-1.82),(1.75,-1.90),(2.70,-1.22),
           (2.25,-.83),(3.01,-.52),(2.21,-.17),(2.65,.25),(1.56,.41),(1.78,1.34),
           (.32,1.53),(.06,1.91),(-1.75,1.92),(-2.61,1.26)]
    center=Vector((-.39,-.13))
    def height(x,y):return -.10+.11*x+.10*y+max(0,y-.44)*.82
    rim=[]
    for i,(x,y) in enumerate(shape):
        nextp=Vector(shape[(i+1)%len(shape)]);p=Vector((x,y))
        for j in range(max(1,ceil((p-nextp).length/.31))):
            rim.append(p.lerp(nextp,j/max(1,ceil((p-nextp).length/.31))))
    n=len(rim);vs=[]
    for kind in ['outer-low','outer-high','lap-outer','lap-high','bore-high','bore-low']:
        for v in rim:
            u=(v-center).normalized()
            p=v if kind.startswith('outer') else center+u*(1.21 if kind.startswith('lap') else .79)
            z=height(*p)+{'outer-low':-.19,'outer-high':0,'lap-outer':0,'lap-high':.125,'bore-high':.125,'bore-low':-.19}[kind]
            vs.append((p.x,p.y,z))
    fs=[(k*n+j,k*n+(j+1)%n,((k+1)%6)*n+(j+1)%n,((k+1)%6)*n+j) for k in range(6) for j in range(n)]
    mesh("Torn bulkhead and flanged penetration",vs,fs,HULL)
    p=[(-2.42,-1.47),(-.82,-1.47),(-.35,-1.19),(-.78,-1.03),(-1.22,-.69),(-2.49,-.61)]
    low=[(x,y,height(x,y)-.02) for x,y in p]
    solid("Retained pressure-door keeper",low,[(x,y,z+.16) for x,y,z in low],PATCH,False)
    for y in [-1.35,.92]:
        girder("Projecting transverse frame",(-2.70,y,height(-2.70,y)-.13),(3.32 if y<0 else 2.15,y+.11,height(2.8,y)-.04),.26,.37,IRON)
    broken_pipe((1.24,-1.34,height(1.24,-1.34)),(3.68,-1.05,.08),.17)


def cabin_deck():
    retain(('Deck bearer','Deck floor beam','Ragged cabin bulkhead','Wall stiffener'))
    shell_rows("Torn main deck", [(-1.70,-4.02,2.64,-.62,.18),(-1.43,-4.07,3.30,-.55,.25),
         (-1.21,-4.12,2.82,-.43,.33),(-.88,-4.04,1.26,-.31,.36),(-.53,-4.12,1.60,-.21,.38),
         (-.22,-4.09,.41,-.17,.32),(.12,-4.03,1.10,-.13,.32),(.65,-4.02,2.45,.01,.26),
         (1.25,-3.90,2.71,.09,.22),(1.65,-3.83,.15,.13,.20)],.17,HULL)
    shell_rows("Fallen roof corner",[(.18,-3.65,-1.77,.20,-.25),(.49,-3.82,-1.09,.45,-.39),
        (.80,-3.79,-1.52,.76,-.45),(1.26,-3.63,-.65,1.07,-.47),(1.55,-3.65,-1.18,1.15,-.42)],.145,PATCH)
    for x in [-3.42,-2.14]:
        beam("Folded roof rib",(x,.16,.13),(x,1.51,1.10),.115,.18,IRON)
    short_truss("Exposed deck bay",(1.27,-1.11,-.51),(3.82,-1.05,-.46),.66,.23,3)
    shell_rows("Spliced deck repair",[(-1.39,-2.82,-1.01,-.43,.23),(-1.08,-3.11,-.55,-.28,.24),
              (-.75,-3.03,-.83,-.18,.22),(-.62,-2.75,-1.12,-.16,.19)],.13,PATCH)
    broken_pipe((-.58,1.44,.24),(1.81,1.02,.16),.135)
    beam("Pipe clip backplate",(-.61,1.41,-.28),(-.61,1.43,.32),.20,.17,IRON)
    short_truss("Bare deck-edge rib bay",(1.82,-1.39,-.57),(3.91,-1.32,-.55),.40,.19,3)


def tank_cluster():
    tanks=[(o.location.copy(),o.dimensions.copy()) for o in objects("Scavenged pressure tank")]
    retain(('Saddle block','Manifold cradle','Upper saddle stay'))
    for pos,dims in tanks:pressure_bottle(*pos,dims.x,dims.y/2)
    for x in [-2.10,1.16]:
        for y in [-1.27,1.07]:
            slab("Keeper gusset",x,y,.33,.29,-.96,-.42,.06,.032,mat=IRON)
    with at(3.20,-.04,-.16):
        slab("Valve gallery",0,0,1.04,2.06,-.48,.39,.21,.061,mat=IRON)
        slab("One surviving valve cover",.04,-.49,.80,.78,.36,.49,.13,.046,mat=PATCH)
        machinery("Isolation bonnet",.04,.45,.36,.30,.29)
    for j,o in enumerate(objects("Pressure bottle")):
        lo,hi=bounds(o);p=Vector((hi.x-.06,o.location.y,o.location.z))
        pipe_run("Bent valve branch",[p,p+X*.23,Vector((3.19,p.y,p.z)),Vector((3.22,p.y,.12))],.089,HULL)
    broken_pipe((3.59,.10,.03),(4.51,.22,-.13),.155)
    for xx in [-1.92,.99]:
        girder("Cradle cap tie",(xx,-1.23,-.47),(xx,1.01,-.47),.22,.29,IRON)


WRECKS={19:berth,20:rib_hulk,21:hinge_shard,22:pipe_chase,23:penetration,24:cabin_deck,25:tank_cluster}
