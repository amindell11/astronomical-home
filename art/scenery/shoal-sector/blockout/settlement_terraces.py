"""Housing on the west cut, a freight and utilities bench at the mouth, and three outliers."""
from math import radians,cos,sin,ceil
import bpy
from working_modules import *
from working_ships import freight_case,worklight
from worked_basalt import Site,fracture_inner_wall,dress_face,finish_quarry_faces

DOOR_X={'long-hab':1.615,'crew-container':.97,'cut-fuselage':1.364,'docking-node':.735}


def footway(a,b):
    a,b=Vector(a),Vector(b)
    side=Z.cross(b-a).normalized()
    beam("Walkway deck",a-Z*.018,b-Z*.018,.328,.038,HULL)
    for s in [-1,1]:
        beam("Walkway edge channel",a+side*.158*s-Z*.039,b+side*.158*s-Z*.039,.024,.08,IRON)


def handrail(a,b):
    a,b=Vector(a),Vector(b)
    for h in [.115,.23]:line("Access rail",[a+Z*h,b+Z*h],.0045,PATCH)
    n=max(1,ceil((b-a).length/.62))
    for j in range(n+1):
        p=a.lerp(b,j/n)
        beam("Rail stanchion",p,p+Z*.23,.012,.013)


def stairs(a,b):
    a,b=Vector(a),Vector(b)
    n=max(2,ceil(abs(b.z-a.z)/.046))
    d=b-a
    side=Z.cross(d).normalized()
    for s in [-1,1]:
        off=side*s*.18
        beam("Stair stringer",a+off-Z*.05,b+off-Z*.05,.027,.071,IRON)
    for j in range(n):
        p=a.lerp(b,j/n);q=a.lerp(b,(j+1)/n)
        q.z=p.z
        beam("Stair tread",p-Z*.012,q-Z*.012,.368,.026,PATCH)
    handrail(a+side*.18,b+side*.18)


def placed(key,front,y,z,az,variant,sill=True):
    name,make,length,width,pop=MODULES[key]
    offset=DOOR_X.get(key,length/2)
    with at(front,y,z,az):
        with at(offset,0,0):make(variant)
        if sill:
            for x in [.21,length*.73]:
                beam("Skid bearing shoe",(x,-width*.47,-.041),(x,width*.47,-.041),.11,.099,IRON)
        if key in DOOR_X:
            threshold=.15 if key=='cut-fuselage' else .12
            footway((-.43,0,threshold),(.025,0,threshold))
    return pop


def stack(front,y,z,az,levels):
    people=0
    with at(front,y,z,az):
        for level,(key,variant,step) in enumerate(levels):
            h=level*1.07
            people+=placed(key,step,0,h,0,variant,sill=level==0)
            if level:
                below=MODULES[levels[level-1][0]][3]
                half=max(below,MODULES[key][3])*.5+.04
                length=MODULES[key][2]+(.5 if variant%4==1 else .09)
                for s in [-1,1]:
                    for xx in [step+.13,step+length-.20]:
                        beam("Stack frame upright",(xx,s*half,h-1.07),(xx,s*half,h-.023),.063,.068,IRON)
                    beam("Transfer girder",(step-.11,s*half,h-.033),(step+length,s*half,h-.033),.069,.081,HULL)
                for xx in [step+.16,step+length-.23]:
                    beam("Module bearing crosshead",(xx,-half,h-.029),(xx,half,h-.029),.067,.075,PATCH)
                footway((-.33,0,h+.12),(step-.16,0,h+.12))
    return people


def gallery(x,y0,y1,z):
    footway((x,y0,z),(x,y1,z))


def pipe_rack(a,b):
    a,b=Vector(a),Vector(b)
    side=Z.cross(b-a).normalized()
    for j,r in enumerate([.046,.031,.022]):
        off=side*(j-1)*.102
        line("Shared utility main",[a+off,b+off],r,HULL if j==0 else IRON)
    n=max(2,ceil((b-a).length/1.14))
    for j in range(n+1):
        p=a.lerp(b,j/n)-Z*.057
        beam("Pipe rack saddle",p-side*.17,p+side*.17,.054,.053,IRON)
        beam("Rack socket",p-Z*.19,p,.045,.048,PATCH)


def yard(x,y,z,length,width):
    panel("Common yard deck",x,y,z-.07,length,width,.14,IRON,.12)
    step=length/5
    for j in range(5):
        xx=x-length/2+(j+.5)*step
        for s in [-1,1]:
            panel("Recovered yard floor plate",xx,y+s*width*.245,z+.016,step-.035,width*.48,.038,
                  PATCH if j==1 and s==1 else HULL,.027,.006)
    for j in [-.38,.33]:
        beam("Yard tie-down channel",(x+j*length,y-width*.43,z+.034),(x+j*length,y+width*.43,z+.034),.032,.021,IRON)


def west_district():
    site=Site(-9.6,.65,90,410)
    floor=1.02
    middle=2.09
    high=3.16
    site.cut("Open west cliff face",[(-4.42,-5.30),(3.80,-5.15),(4.31,-2.07),(3.87,-1.06),
                                    (1.35,-.86),(-.78,-1.18),(-3.72,-1.05),(-4.88,-2.58)],floor-.34,19)
    site.bench("West yard bench",-4.72,4.22,-1.46,2.53,floor)
    site.bench("West second bench south",-4.46,-.94,2.49,5.95,middle)
    site.bench("West second bench north",-1.0,4.27,2.44,5.25,middle)
    site.bench("High passage",-4.10,3.65,5.54,6.16,high)
    site.bench("Undercut dwellings",-3.86,-1.44,5.98,8.85,high,roof=high+1.12)
    shoulder=site.world(1.42,6.02,0)
    upper=Site(shoulder.x,shoulder.y,site.angle-24,417)
    upper.bench("Upper service bench",-1.77,1.77,-.21,3.09,high)
    site.bench("Old landing at the yard",.34,3.02,-2.62,-1.03,floor-.18)
    people=0
    with site.space():
        people+=stack(-3.55,.21,floor,0,[('long-hab',1,0),('cut-fuselage',2,.28),('crew-container',1,.68)])
        people+=stack(-3.55,1.47,floor,0,[('long-hab',2,0),('crew-container',2,.28)])
        for tier,span in [(0,1.98),(1,1.98),(2,1.65)]:
            z=floor+tier*1.07+.12
            gallery(-3.86,-.87,span,z)
            for yy in [.21,1.47] if tier<2 else [.21]:
                footway((-3.86,yy,z),(-3.63,yy,z))
        stairs((-4.18,-.82,floor+.12),(-4.18,1.48,middle+.12))
        stairs((-4.52,1.48,middle+.12),(-4.52,-.82,high+.12))
        for zz,yy in [(floor+.12,-.82),(middle+.12,1.48),(high+.12,-.82)]:
            footway((-4.52,yy,zz),(-3.86,yy,zz))
        yard(1.72,-.17,floor+.084,3.92,2.15)
        footway((-3.86,-.86,floor+.12),(.48,-.86,floor+.12))
        people+=stack(1.26,1.80,floor,-18,[('crew-container',1,0)])
        people+=stack(.70,-1.83,floor-.18,-8,[('crew-container',0,0)])
        footway((.37,-1.80,floor-.06),(.37,-1.36,floor-.06))
        stairs((.37,-1.36,floor-.06),(.37,-.88,floor+.12))
        gallery(.92,.72,2.31,floor+.12)
        for yy in [1.80]:footway((.92,yy,floor+.12),(1.14,yy,floor+.12))
        with at(-.42,1.61,floor+.19):
            panel("Stores rack",0,0,.09,.94,.65,.20,IRON)
            for k in [-.22,.22]:panel("Galley stores bin",k,0,.29,.39,.47,.30,PATCH if k<0 else HULL)
        with at(2.94,.63,floor+.24):
            pressure_shell("Yard service water",0,0,.24,.98,.18,HULL,16)
            for k in [-.32,.32]:panel("Water tank saddle",k,0,.068,.12,.35,.15,IRON)
            line("Tank draw-off",[(.44,0,.22),(.54,0,.22),(.54,-.23,.10),(.30,-.23,-.06)],.020,PATCH)
        # Doors on the second bench share a gallery above the yard.
        footway((-3.24,2.70,middle+.12),(3.84,2.70,middle+.12))
        for xx,key,style in [(-2.86,'cut-fuselage',0),(-1.66,'crew-container',2),(-.57,'long-hab',2),(1.10,'long-hab',3),(2.60,'crew-container',1)]:
            levels=[(key,style,0)]
            if xx in [-2.86,1.10]:levels.append(('crew-container',3,.24))
            people+=stack(xx,2.98,middle,105 if xx==-2.86 else (77 if xx==2.60 else 90),levels)
        stairs((3.44,.12,floor+.12),(3.44,2.70,middle+.12))
        footway((-2.93,2.56,high+.12),(1.35,2.56,high+.12))
        stairs((-1.0,2.17,middle+.12),(.98,2.17,high+.12))
        for xx in [-1.0,.98]:
            zz=(middle if xx<0 else high)+.12
            gallery(xx,2.17,2.70,zz)
        for xx in [-2.86,1.1]:gallery(xx,2.55,2.85,high+.12)
        # A short switchback reaches the two doors recessed under a retained roof.
        stairs((3.71,3.13,middle+.12),(3.71,5.87,high+.12))
        gallery(3.71,2.70,3.13,middle+.12)
        footway((-3.62,5.89,high+.12),(3.82,5.89,high+.12))
        for xx,key,v in [(-3.10,'crew-container',1),(-2.10,'cut-fuselage',2)]:
            people+=stack(xx,6.19,high,90,[(key,v,0)])
        pipe_rack((-3.32,-1.19,floor+.25),(3.73,-1.19,floor+.25))
        pipe_rack((3.96,-1.18,floor+.25),(3.96,2.32,floor+.25))
        line("Rising service header",[(3.73,-1.19,floor+.25),(3.96,-1.19,floor+.25)],.046,HULL)
        line("Rising service header",[(3.96,2.32,floor+.25),(3.96,2.52,middle+.25),(3.96,5.75,middle+.25),(3.84,5.75,high+.25),
              (.0,5.75,high+.25),(-.18,5.96,high+.38),(-.18,8.43,high+.38),(-.08,8.53,high+.59)],.037,PATCH)
        for xx in [-2.80,-.63,1.79]:
            line("Branch to dwelling",[(xx,-1.19,floor+.25),(xx,-.48,floor+.25),(xx,-.35,floor+.19),(xx,-.08,floor+.19)],.024,IRON)
        for xx in [.35,2.77]:
            panel("Yard bench",xx,-.60,floor+.195,.56,.13,.16,PATCH)
        for xx in [-3.84,3.42]:
            beam("Work light post",(xx,-.84,floor+.12),(xx,-.84,floor+.72),.023,.023)
            worklight(xx,-.84,floor+.735)
        cable=[(-3.84,-.84,floor+.72),(-.60,-.84,floor+.62),(3.42,-.84,floor+.72)]
        line("Yard lighting cable",cable,.008,IRON)
        for xx in [-2.2,-.6,1.3]:worklight(xx,-.84,floor+.631+abs(xx+.6)*.029)
        footway((1.42,5.89,high+.12),(1.42,6.02,high+.12))
        p0=site.world(-.08,8.53,high+.59);p1=upper.world(-1.11,2.58,high+.59)
    with upper.space():
        footway((-1.43,0,high+.12),(1.10,0,high+.12))
        people+=placed('tank-pump',-.86,.22,high,90,1)
        people+=placed('crew-container',.62,.22,high,90,2)
        line("Upper pump branch",[(-1.16,2.57,high+.59),(-1.34,2.75,high+.55),(-1.35,2.12,high+.31)],.032,PATCH)
    line("Service bench feeder",[p0,p0+Z*.09,p1+Z*.09,p1],.033,IRON)
    return people,site


def workshop():
    panel("Workshop floor",0,0,.10,2.22,1.51,.19,IRON)
    panel("Workshop rear bulkhead",0,.69,.60,2.18,.14,.92,HULL)
    for s in [-1,1]:
        panel("Workshop side wall",s*1.04,0,.57,.13,1.49,.9,HULL)
    for j in range(3):
        xx=-.77+j*.77
        fishplate("Donor workshop roof",xx,.12,1.04,.83,1.32,.064,PATCH if j==1 else HULL)
    for xx in [-.86,.82]:
        beam("Roller shutter guide",(xx,-.68,.16),(xx,-.68,1.04),.06,.08,IRON)
    for j in range(4):beam("Part-raised shop shutter",(-.83,-.69,.99-j*.06),(.82,-.69,.99-j*.06),.063,.058,HULL)
    panel("Repair bench",0,.46,.39,1.59,.42,.35,IRON)
    cylinder("Pump awaiting repair",(-.55,.43,.65),(.14,.43,.65),.14,PATCH,18)


def plant_dock():
    site=Site(13.10,4.28,-10,804)
    floor=2.80
    site.cut("Open cargo and docking approach",[(-3.41,-4.5),(4.60,-5.2),(4.47,-2.76),(3.66,-.73),(-1.61,-.70),(-3.65,-1.33)],floor-.39,18)
    site.cut("Stepped berthing slot",[(.21,-4.9),(3.61,-5.1),(3.28,-2.27),(2.97,-1.54),
                                     (1.23,-1.46),(.62,-2.46)],floor-3.7,17)
    site.bench("Freight wharf cut",-3.65,4.12,-1.05,2.43,floor)
    site.bench("Heat rejection ledge",-3.37,3.95,2.38,4.92,floor+.74)
    people=0
    with site.space():
        z=floor
        yard(.76,-.10,z+.09,5.95,1.62)
        with at(-2.28,1.48,z):workshop()
        for x in [-2.34,-.91]:
            placed('reactor-radiator',x,2.46,z+.74,90,0 if x<-2 else 1)
        for x in [.47,1.42]:
            placed('tank-pump',x,2.48,z+.74,90,0 if x<1 else 1)
        people+=placed('crew-container',2.72,2.44,z+.74,90,2)
        footway((-2.85,2.15,z+.86),(3.28,2.15,z+.86))
        stairs((3.32,.30,z+.12),(3.32,2.17,z+.86))
        for x in [-2.32,-.96,.46,1.4,2.72]:
            footway((x,2.16,z+.86),(x,2.53,z+.86))
        pipe_rack((-2.98,4.60,z+1.00),(2.84,4.60,z+1.00))
        for x in [.47,1.42]:
            line("Pump discharge manifold",[(x-.30,4.84,z+1.33),(x-.30,4.95,z+1.33),(x-.42,4.95,z+1.33),(x-.42,4.60,z+1.00)],.032,PATCH)
        for x in [-2.34,-.91]:
            line("Radiator feeder",[(x-.55,4.14,z+1.18),(x-.65,4.14,z+1.18),(x-.65,4.60,z+1.00)],.031,IRON)
        line("Wharf shore service",[(2.84,4.60,z+1),(3.61,4.6,z+1),(3.61,2.38,z+.94),(3.61,2.15,z+.27),(3.61,-.82,z+.27),(2.05,-.82,z+.27),(2.05,-2.52,z+.27)],.045,PATCH)
        # The lock is cantilevered into the east approach. The travelling hoist straddles the freight apron.
        for x in [1.94,2.66]:
            beam("Freight dock longeron",(x,.78,z-.09),(x,-3.51,z-.09),.15,.22,IRON)
            beam("Dock knee",(x,.58,z-1.08),(x,-2.71,z-.12),.103,.134,HULL)
        placed('docking-node',2.30,-1.94,z,-90,1)
        footway((2.3,-.55,z+.12),(2.30,-2.1,z+.12))
        for y in [-.80,.68]:
            beam("Handling crane runway",(-.97,y,z+.15),(1.67,y,z+.15),.068,.09,IRON)
            panel("Portal truck",.27,y,z+.25,.43,.16,.13,HULL)
            for dx in [-.15,.15]:
                beam("Loading portal leg",(.27+dx,y,z+.26),(.27+dx*.25,y*.90,z+1.86),.067,.084,PATCH)
        beam("Loading portal bridge",(.27,-1.38,z+1.86),(.27,.82,z+1.86),.18,.19,HULL)
        panel("Cargo trolley",.27,-.07,z+1.92,.32,.34,.135,IRON)
        for x in [.19,.34]:line("Lifting fall",[(x,-.07,z+1.90),(x,-.07,z+.80)],.009)
        panel("Lifting spreader",.265,-.07,z+.77,.72,.30,.09,HULL)
        freight_case(.28,-.07,z+.40)
        with at(1.62,1.43,z+.39,90):
            freight_case(0,0,0)
            for dx in [-.43,.43]:beam("Freight dunnage",(dx,-.33,-.34),(dx,.33,-.34),.09,.16,HULL)
        with at(-.42,1.63,z+.40):
            freight_case(0,0,0)
            for dx in [-.43,.43]:beam("Freight dunnage",(dx,-.33,-.34),(dx,.33,-.34),.09,.18,HULL)
        footway((-2.28,.74,z+.18),(-1.55,.18,z+.12))
    return people,site


def outlier(x,y,az,z,keys,seed):
    site=Site(x,y,az,seed)
    w=sum(MODULES[k][3] for k in keys)+.64
    site.cut("Outlier landing notch",[(-.45,-2.5),(.59,-2.15),(.48,-.15),(-.36,-.15)],z-.27,13)
    site.bench("Remote pressure cut",-w*.5,w*.5,-.36,3.45,z)
    people=0
    with site.space():
        pos=-w*.5+.13
        footway((-w*.5+.02,0,z+.12),(w*.5-.02,0,z+.12))
        for j,key in enumerate(keys):
            width=MODULES[key][3]
            pos+=width*.5
            people+=placed(key,pos,.24,z,90,(j+seed)%4)
            pos+=width*.5+.25
        footway((0,.05,z+.12),(0,-.98,z+.12))
        for s in [-1,1]:
            beam("Landing knee",(.14*s,.18,z-.27),(.14*s,-.85,z+.056),.039,.060,IRON)
        panel("Mooring shoe",w*.44,-.1,z+.16,.18,.24,.18,IRON)
        worklight(w*.41,-.10,z+.26)
    return people


def continuous_decks():
    from collections import defaultdict,Counter
    from mathutils.geometry import delaunay_2d_cdt
    levels=defaultdict(list)
    for o in bpy.context.scene.objects:
        if o.name.startswith(('Walkway deck','Stair tread')):
            points=[o.matrix_world@v.co for v in o.data.vertices]
            z=max(v.z for v in points)
            levels[round(z,5)].append((o,[v.xy for v in points if abs(v.z-z)<.00001]))
    for z,parts in levels.items():
        if len(parts)<2:continue
        vertices=[];polys=[]
        for obj,ring in parts:
            mid=sum(ring,Vector((0,0)))/len(ring)
            from math import atan2
            ring.sort(key=lambda v:atan2(v.y-mid.y,v.x-mid.x))
            polys.append(list(range(len(vertices),len(vertices)+len(ring))))
            vertices.extend(ring)
        vs,_,fs,_,_,orig=delaunay_2d_cdt(vertices,[],polys,0,.000008)
        top=[tuple(f) for f,owners in zip(fs,orig) if owners]
        count=Counter(tuple(sorted((a,b))) for f in top for a,b in zip(f,f[1:]+f[:1]))
        n=len(vs);faces=list(top)
        faces.extend(tuple(i+n for i in reversed(f)) for f in top)
        for f in top:
            for a,b in zip(f,f[1:]+f[:1]):
                if count[tuple(sorted((a,b)))]==1:faces.append((a,a+n,b+n,b))
        mesh("Continuous deck landing",[(v.x,v.y,z+h) for h in [0,-.038] for v in vs],faces,HULL)
        for o,_ in parts:bpy.data.objects.remove(o,do_unlink=True)


def fit_terraces():
    fracture_inner_wall()
    main,west=west_district()
    industry,east=plant_dock()
    remote=outlier(1.2,8.82,-13,1.10,['long-hab','cut-fuselage'],713)
    remote+=outlier(5.8,-9.63,165,-1.04,['long-hab','crew-container'],219)
    remote+=outlier(-4.5,-10.35,160,2.30,['cut-fuselage'],584)
    finish_quarry_faces()
    dress_face(west,-4.2,3.90,8.61,3.16,372)
    dress_face(west,-3.7,3.85,5.62,2.09,823)
    dress_face(east,-3.21,3.85,4.89,3.54,508)
    continuous_decks()
    scene=bpy.context.scene
    scene['berths']=main+industry+remote
    scene['west_district_berths']=main
    return {'main':[-12.0,.59,2.42,90],'dock':[13.85,3.23,3.22,-10],'plant':[12.48,7.19,3.87,-10]}
