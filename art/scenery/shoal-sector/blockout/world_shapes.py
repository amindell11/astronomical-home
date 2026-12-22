"""Silhouette, shoulder and inset geometry for the three same-world review assets."""
from math import atan2,cos,sin,pi
from mathutils import Vector
from geometry import at,mesh,IRON,DARK,HULL,PATCH,LIGHT
from working_modules import beam,cylinder,turned,X,Y,Z


TAU=2*pi


def inset(poly,distance):
    # Intersect parallel offsets. All authoring outlines run counterclockwise.
    points=[Vector(p) for p in poly]
    result=[]
    for i,p in enumerate(points):
        a=(p-points[i-1]).normalized()
        b=(points[(i+1)%len(points)]-p).normalized()
        n1=Vector((-a.y,a.x));n2=Vector((-b.y,b.x))
        normal=n1+n2
        result.append(tuple(p+distance*normal/normal.dot(n1)))
    return result


def plate(name,poly,base,top,chamfer,rim=0,well=0,mat=HULL):
    profile=[(chamfer*.56,base),(0,base+chamfer*.52),(0,top-chamfer),(chamfer,top)]
    if rim:
        profile.extend([(chamfer+rim,top),(chamfer+rim+well*.36,top-well)])
    vs=[]
    for d,h in profile:vs.extend((x,y,h) for x,y in inset(poly,d))
    n=len(poly)
    fs=[tuple(reversed(range(n)))]
    fs.extend((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(profile)-1) for i in range(n))
    fs.append(tuple(range(len(vs)-n,len(vs))))
    return mesh(name,vs,fs,mat)


def rectangle(x,y,l,w,c):
    a,b=l/2,w/2
    return [(x+i,y+j) for i,j in [(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),
            (a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]]


def slab(name,x,y,l,w,base,top,clip,edge,rim=0,well=0,mat=HULL):
    return plate(name,rectangle(x,y,l,w,clip),base,top,edge,rim,well,mat)


def wheel(name,x,y,z,r,depth,profile,mat,n=40):
    return turned(name,Vector((x,y,z)),Z,X,Y,[(d*depth,r*k) for d,k in profile],mat,n)


def machinery(name,x,y,z,r,depth):
    # The well in the top casting is open; a recessed cover closes the shaft.
    wheel(name,x,y,z,r,depth,[(0,.83),(.12,1),(.78,1),(1,.89),(1,.63),(.71,.55),(.55,.55)],HULL)
    wheel("Recessed service cover",x,y,z+depth*.54,r*.51,depth*.19,[(0,1),(.72,1),(1,.89)],PATCH,32)


def pressure_bottle(x,y,z,l,r):
    shape=[(-.50,.61),(-.475,.81),(-.415,.96),(-.36,1),(.36,1),(.415,.96),(.475,.81),(.50,.61)]
    turned("Pressure bottle",Vector((x,y,z)),X,Y,Z,[(t*l,v*r) for t,v in shape],HULL,20)
    for t in [-.255,.255]:
        turned("Forged bottle band",Vector((x+t*l,y,z)),X,Y,Z,
               [(-.042*l,r*.99),(-.033*l,r+.12),(.033*l,r+.12),(.042*l,r*.99)],PATCH,20,False)


def knee(name,x,y,z,w,h,depth):
    poly=[(x-w/2,y-depth/2),(x+w/2,y-depth/2),(x+w/2,y+depth/2),(x-w/2,y+depth/2)]
    return plate(name,poly,z,z+h,min(.11,h*.17,depth*.12),mat=IRON)


def tank_bay(x,y,z,l,w,r):
    # An exposed bank shares one frame and one thick manifold across the ends.
    slab("Bay bed",x,y,l+.35,w,z,z+.36,.39,.12,mat=IRON)
    for j in [-1,0,1]:
        yy=y+j*(r*2+.12)
        for s in [-1,1]:
            knee("Cast cradle block",x+s*l*.255,yy,z+.20,.42,r*.91,r*1.59)
        pressure_bottle(x,yy,z+.30+r,l,r)
    for s in [-1,1]:
        slab("Bay headframe",x+s*(l/2+.09),y,.45,w+.22,z+.13,z+.30+r*1.47,.105,.09,mat=IRON)


def strip(name,x,y,z,length,width=.60):
    outline=rectangle(x,y,length,width,.15)
    rings=[(0,0),(.014,.14),(.077,.24),(.15,.24),(.172,.102)]
    vs=[]
    for inset_d,h in rings:
        for px,py in inset(outline,inset_d):
            slope=(py-y)/width+.5
            vs.append((px,py,z+h+slope*(.215 if h else 0)))
    n=len(outline);fs=[tuple(reversed(range(n)))]
    fs.extend((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(rings)-1) for i in range(n))
    fs.append(tuple(range(n*4,n*5)))
    mesh(name,vs,fs,IRON)
    if length>2.0:
        for dx in [-length*.18,length*.18]:
            beam("Glazing mullion",(x+dx,y-width*.5+.14,z+.18),(x+dx,y+width*.5-.14,z+.32),.125,.13,HULL)


def vents(x,y,z,l,w,count):
    slab("Recessed ventilation pocket",x,y,l,w,z-.025,z+.12,.15,.045,.10,.09,IRON)
    for j in range(count):
        xx=x-l*.32+j*l*.64/max(1,count-1)
        beam("Vent blade",(xx,y-w*.31,z+.076),(xx+.07,y+w*.31,z+.14),.12,.13,HULL)


def bridge(name,a,b,width,depth):
    a,b=Vector(a),Vector(b);d=b-a
    run=d.xy.length;angle=atan2(d.y,d.x)*180/pi
    with at(a.x,a.y,0,angle):
        outline=[(-.18,-width*.22),(.34,-width*.5),(run-.54,-width*.5),(run+.08,-width*.20),
                 (run+.08,width*.23),(run-.34,width*.5),(.24,width*.5),(-.18,width*.23)]
        # Ring heights follow the grade from one landing to the other.
        vs=[]
        profile=[(.08,-depth),(0,-depth+.10),(0,-.17),(.15,0)]
        if width>1.4:profile.extend([(.31,0),(.34,-.13)])
        for inset_d,h in profile:
            for x,y in inset(outline,inset_d):vs.append((x,y,a.z+d.z*x/run+h))
        n=len(outline);fs=[tuple(reversed(range(n)))]
        fs.extend((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(profile)-1) for j in range(n))
        fs.append(tuple(range(n*(len(profile)-1),n*len(profile))))
        mesh(name,vs,fs,HULL)
