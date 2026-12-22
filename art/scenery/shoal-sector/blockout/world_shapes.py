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


def sharp_stations(obj,n):
    for edge in obj.data.edges:
        i,j=edge.vertices
        if i//n==j//n:edge.use_edge_sharp=True
    return obj


def wheel(name,x,y,z,r,depth,profile,mat,n=40):
    obj=turned(name,Vector((x,y,z)),Z,X,Y,[(d*depth,r*k) for d,k in profile],mat,n)
    return sharp_stations(obj,n)


def machinery(name,x,y,z,r,depth):
    # The well in the top casting is open; a recessed cover closes the shaft.
    wheel(name,x,y,z,r,depth,[(0,.86),(.09,1),(.84,1),(1,.93),(1,.68),(.75,.60),(.60,.60)],HULL)
    wheel("Recessed service cover",x,y,z+depth*.54,r*.51,depth*.19,[(0,1),(.72,1),(1,.89)],PATCH,32)


def pressure_bottle(x,y,z,l,r):
    shape=[(-.50,.61),(-.475,.81),(-.415,.96),(-.36,1),(.36,1),(.415,.96),(.475,.81),(.50,.61)]
    sharp_stations(turned("Pressure bottle",Vector((x,y,z)),X,Y,Z,[(t*l,v*r) for t,v in shape],HULL,20),20)
    for t in [-.255,.255]:
        sharp_stations(turned("Forged bottle band",Vector((x+t*l,y,z)),X,Y,Z,
               [(-.035*l,r*.99),(-.029*l,r+.064),(.029*l,r+.064),(.035*l,r*.99)],PATCH,20,False),20)


def knee(name,x,y,z,w,h,depth):
    poly=[(x-w/2,y-depth/2),(x+w/2,y-depth/2),(x+w/2,y+depth/2),(x-w/2,y+depth/2)]
    return plate(name,poly,z,z+h,min(.11,h*.17,depth*.12),mat=IRON)


def tank_bay(x,y,z,l,w,r):
    # An exposed bank shares one frame and one thick manifold across the ends.
    slab("Bay bed",x,y,l+.35,w,z,z+.29,.39,.075,mat=IRON)
    for j in [-1,0,1]:
        yy=y+j*(r*2+.12)
        for s in [-1,1]:
            knee("Cast cradle block",x+s*l*.255,yy,z+.20,.42,r*.91,r*1.59)
        pressure_bottle(x,yy,z+.30+r,l,r)
    for s in [-1,1]:
        slab("Bay headframe",x+s*(l/2+.09),y,.45,w+.22,z+.13,z+.30+r*1.47,.105,.050,mat=IRON)


def pipe_run(name,points,r=.075,mat=IRON):
    from geometry import pipe
    return pipe(name,points,r,mat,10)


def louvres(x,y,z,l,w,count,angle=0):
    with at(x,y,z,angle):
        from geometry import solid
        slab("Pressed vent surround",0,0,l,w,-.035,.091,.10,.023,.047,.080,IRON)
        for j in range(count):
            xx=(j-(count-1)/2)*(l-.25)/count
            dx=min(.082,l/(count*3.6))
            face=[(xx-dx,-w*.385,.023),(xx+dx,-w*.385,.136),(xx+dx,w*.385,.136),(xx-dx,w*.385,.023)]
            solid("Folded louvre blade",face,[(a,b,c+.026) for a,b,c in face],HULL,False)


def access(x,y,z,size=.34):
    slab("Service coaming",x,y,size*1.28,size,z-.027,z+.035,.065,.018,mat=IRON)
    slab("Flush service cover",x,y,size*1.12,size*.82,z+.018,z+.064,.049,.017,mat=PATCH)


def housing(name,length,width,height,windows,door=True,*,grow_glass=False, form="standard"):
    """Punched faces share the shell vertices. The glazing follows the pitched front shoulder."""
    a,b=length/2,width/2
    foot=.07
    rise=min(.41,width*.30,height-(.68 if door else .235))
    head=height-.065-rise
    roof_front=-b+rise*1.06
    def ring(x,s):
        return [(x,-b*s,.16),(x,-b*s,head),(x,roof_front*s,height-.065),
                (x,(roof_front+.075)*s,height),(x,b*s-.12,height),(x,b*s,height-.12),
                (x,b*s,foot),(x,-b*s+.12,foot)]
    ends={"standard":(.28,.36,.78,.70),"can":(.15,.18,.91,.94),
          "shed":(.11,.52,1,.54),"lookout":(.47,.16,.45,.97),"driver":(.16,.23,.62,.45)}
    lcut,rcut,ls,rs=ends[form]
    cs=[ring(-a,ls),ring(-a+lcut,1),ring(a-rcut,1),ring(a,rs)]
    if form in ("can","lookout","driver"):
        lowering={"can":(.13,.13),"lookout":(.31,0),"driver":(.12,.15)}[form]
        for end,dz in zip((cs[0],cs[-1]),lowering):
            for k in (1,2,3,4,5):
                x,y,z=end[k];end[k]=(x,y,z-dz*min(1,height))
    if form=="shed":
        for end in cs:
            x,y,z=end[5];end[5]=(x,y,z-min(.27,height*.23))
            x,y,z=end[4];end[4]=(x,y-width*.16,z)
    vs=sum(cs,[]);fs=[tuple(range(7,-1,-1)),tuple(range(24,32))]
    for j in range(3):
        for k in range(8):
            if j==1 and (k in (1,3) or (door and k==0)):continue
            fs.append((j*8+k,j*8+(k+1)%8,(j+1)*8+(k+1)%8,(j+1)*8+k))
    finishes={}
    left=-a+lcut;right=a-rcut
    def recess(k,cx,l,t0,t1,reveal,pane,mullions):
        v0,v1=Vector(cs[1][k]),Vector(cs[1][k+1])
        def p(x,t):
            u=v0.lerp(v1,t);u.x=x;return u
        x0=max(left+.052,cx-l/2);x1=min(right-.052,cx+l/2);l=x1-x0
        corners=[8+k,16+k,17+k,9+k]
        hole=[p(x0,t0),p(x1,t0),p(x1,t1),p(x0,t1)]
        off=Vector((0,0,-reveal)) if k==3 else Vector((0,reveal,-reveal*.66 if k==1 else 0))
        base=len(vs);vs.extend(hole+[v+off for v in hole])
        for i in range(4):
            j=(i+1)%4
            fs.append((corners[i],corners[j],base+j,base+i))
            finishes[len(fs)]=IRON
            fs.append((base+i,base+j,base+4+j,base+4+i))
        finishes[len(fs)]=pane
        fs.append(tuple(range(base+4,base+8)))
        for u in mullions:
            x=x0+l*u
            beam("Window frame",p(x,t0)+off*.40,p(x,t1)+off*.40,min(.095,l*.13),.085,HULL)
    cx,l=windows
    divisions={"can":[.16,.84],"shed":[.50],"lookout":[],"driver":[]}
    bars=divisions.get(form,[.25,.50,.75] if l>2.1 else ([.34,.67] if l>1.2 else [.50]))
    recess(1,cx,l,.07,.94,.055,"Roof glass",bars)
    roof_span=cs[1][4][1]-cs[1][3][1]
    skylight_width=min(.27,roof_span*.32)
    if grow_glass:
        recess(3,0,length*.92,.07,.88,.055,"Roof glass",[.18,.39,.61,.82])
    elif form in ("can","shed","lookout","driver"):
        specifications={"can":(.19,.21,.11,.71,[]),"shed":(-.07,.63,.20,.42,[.22,.72]),
                        "lookout":(-.09,.34,.09,.65,[.68]),"driver":(.04,.34,.14,.59,[])}
        pos,span,t0,t1,bars=specifications[form]
        recess(3,length*pos,length*span,t0,t1,min(.05,width*.052),"Roof glass",bars)
    else:
        recess(3,-length*.14,min(length*.46,1.74),.075,.075+skylight_width/roof_span,.062,"Roof glass",[.51])
    # The eyebrow shields the strip; a thin sill catches light below the recessed panes.
    x0=max(left+.052,cx-l/2);x1=min(right-.052,cx+l/2)
    brow_y=-b+.96*(roof_front+b)
    brow_z=head+.92*(height-.065-head)
    beam("Window head flashing",(x0-.055,brow_y+.028,brow_z+.014),(x1+.055,brow_y+.028,brow_z+.014),.079,.055,HULL)
    beam("Continuous window sill",(x0,-b+.025,head+.025),(x1,-b+.025,head+.025),.088,.054,PATCH)
    if door:
        dx=left+.31
        recess(0,dx,.20,.025,.025+.44/(head-.16),.07,PATCH,[])
        slab("Door threshold",dx,-b-.055,.38,.25,.095,.16,.05,.016,mat=HULL)
    from geometry import materials
    obj=mesh(name,vs,fs,HULL)
    import bpy
    glass=bpy.data.materials.get("Roof glass") or bpy.data.materials.new("Roof glass")
    glass.diffuse_color=(.19,.19,.19,1)
    glass.use_nodes=True
    materials["Roof glass"]=glass
    shader=glass.node_tree.nodes.get('Principled BSDF')
    if shader:
        shader.inputs['Base Color'].default_value=glass.diffuse_color
        shader.inputs['Emission Color'].default_value=(.78,.78,.78,1)
        shader.inputs['Emission Strength'].default_value=.12
    for slot,mat in enumerate([IRON,'Roof glass',PATCH],1):
        obj.data.materials.append(materials[mat])
        for index,finish in finishes.items():
            if finish==mat:obj.data.polygons[index].material_index=slot
    return obj


def short_truss(name,a,b,w,depth,bays):
    a,b=Vector(a),Vector(b);d=b-a;side=Z.cross(d).normalized()
    for s in [-1,1]:
        beam(name+" chord",a+side*w*.5*s,b+side*w*.5*s,.10,depth,HULL)
    for j in range(bays):
        p=a.lerp(b,j/bays);q=a.lerp(b,(j+1)/bays)
        sign=1 if j%2 else -1
        beam(name+" diagonal",p+side*sign*w*.5,q-side*sign*w*.5,.105,depth*.72,IRON)


def bridge(name,a,b,width,depth):
    a,b=Vector(a),Vector(b);d=b-a
    run=d.xy.length;angle=atan2(d.y,d.x)*180/pi
    with at(a.x,a.y,0,angle):
        outline=[(-.15,-width*.21),(.24,-width*.5),(run-.33,-width*.5),(run+.05,-width*.26),
                 (run+.05,width*.24),(run-.26,width*.5),(.19,width*.5),(-.15,width*.20)]
        vs=[]; edge=min(.07,depth*.22,width*.12)
        profile=[(edge,-depth),(0,-depth+edge),(0,-edge),(edge,0)]
        for off,h in profile:
            for x,y in inset(outline,off):vs.append((x,y,a.z+d.z*x/run+h))
        n=len(outline);fs=[tuple(reversed(range(n)))]
        fs.extend((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(3) for j in range(n))
        fs.append(tuple(range(3*n,4*n)))
        mesh(name,vs,fs,HULL)
