"""Broken segmented mirror and its surviving two-axis cradle."""
import math
from mathutils import Matrix, Vector


VIEW=(-.48,-1,.61)


def build(h):
    b,kit=h["b"],h["kit"]
    beam,box,axle=h["beam"],h["box"],h["tube_axis"]
    kit["PALETTE"].update(optical_blue="#667995",optical_steel="#87929F",
                          optical_silver="#B7B2A8",optical_champagne="#C8B59A",glass="#566779")
    normal=Vector((-.42,-.47,.775)).normalized()
    across=Vector((1,0,0))
    across=(across-normal*normal.dot(across)).normalized()
    rise=normal.cross(across)
    center=Vector((3.20,.55,.97))
    radius=9.36
    focal_length=9.35
    hex_radius=1.26
    detached=False

    def face(u,v,offset=0):
        sag=(u*u+v*v)/(4*focal_length)
        return center+across*u+rise*v+normal*(sag+offset)

    def rim(angle,r=1,off=0):
        a=math.radians(angle)
        return face(radius*r*math.cos(a),radius*r*math.sin(a),off)

    petal_origin=face(-.74*radius,0)
    drift=Vector((-10.0,2.85,1.35))
    tilt=Matrix.Rotation(math.radians(-11),4,rise) @ Matrix.Rotation(math.radians(7),4,across)
    petal_pose=Matrix.Translation(petal_origin+drift) @ tilt @ Matrix.Translation(-petal_origin)

    def part(label):
        if detached:
            b.begin("Mirror cradle | Detached mirror petal",frame=Matrix.Translation(petal_origin))
        else:
            b.begin("Mirror cradle | "+label)

    def plate(mat,points,direction,depth):
        points=list(map(Vector,points))
        kit["thicken"](b,mat,points,[p-direction*depth for p in points],[tuple(range(len(points)))])

    def strut(mat,p,q,w,height):
        beam(mat,p,q,w,height)

    def spoke(angle,start,end):
        runs=[start+(end-start)*k/4 for k in range(5)]
        for idx,(a,c) in enumerate(zip(runs,runs[1:])):
            p=rim(angle,a,-.34)
            q=rim(angle,c,-.34)
            p_low=rim(angle,a,-1.56)
            q_low=rim(angle,c,-1.56)
            strut("oxide",p,q,.235,.20)
            strut("gun",p_low,q_low,.30,.28)
            strut("rust",p if idx%2 else p_low,q_low if idx%2 else q,.115,.14)
            strut("girder",q,q_low,.10,.16)

    def annulus(start,end):
        count=math.ceil((end-start)/12)
        for k in range(count):
            a=start+(end-start)*k/count
            c=start+(end-start)*(k+1)/count
            p=rim(a)
            q=rim(c)
            p_low=rim(a,1,-1.55)
            q_low=rim(c,1,-1.55)
            strut("oxide",p,q,.40,.27)
            strut("rustdk",p_low,q_low,.40,.285)
            strut("girder",p,q_low,.17,.195)
            strut("rust",p,p_low,.16,.20)

    def rim_armor(a,c,mat,bite=0):
        count=max(3,math.ceil((c-a)/5))
        rings=[]
        for k in range(count+1):
            s=k/count; ang=a+(c-a)*s
            wear=(.0,.16,.05,.46,.11,.27,.67)[round(s*6)]*bite
            rings.append([rim(ang,.985,.20),rim(ang,1.115-wear*.025,.22),
                          rim(ang,1.135-wear*.025,-.13),rim(ang,1.10,-.50+wear*.32),
                          rim(ang,.98,-.18)])
        b.emit(mat,*kit["loft"](rings))

    def rim_mark(mat,coords):
        plate(mat,[rim(a,r,.275) for a,r in coords],normal,.045)

    def clip_polygon(poly, distance):
        result=[]
        for j,p in enumerate(poly):
            q=poly[(j+1)%len(poly)]
            d,e=distance(*p),distance(*q)
            if d>=0:
                result.append(p)
            if d*e<0:
                t=d/(d-e)
                result.append((p[0]+t*(q[0]-p[0]),p[1]+t*(q[1]-p[1])))
        return result

    rim_steps=72
    aperture=radius*.988
    clip_radius=aperture*math.cos(math.pi/rim_steps)
    boundary=[(math.cos(i*math.tau/rim_steps),math.sin(i*math.tau/rim_steps)) for i in range(rim_steps)]

    def facet_outline(u,v):
        outline=[(u+hex_radius*.984*math.cos(k*math.tau/6),v+hex_radius*.984*math.sin(k*math.tau/6))
                 for k in range(6)]
        if math.hypot(u,v)+hex_radius>clip_radius:
            for x,y in boundary:
                outline=clip_polygon(outline,lambda pu,pv:clip_radius-x*pu-y*pv)
                if not outline:
                    break
        return outline

    part("Cradle twin keels")
    for sign in (-1,1):
        y=sign*2.08
        path=[(-8.1,y,-5.87),(-4.72,y,-5.55),(4.78,y,-5.60),(11.18,y,-5.18),(14.24,y,-4.64)]
        for p,q in zip(path,path[1:]):
            strut("gun",p,q,.38,.35)
            strut("oxide",Vector(p)-Vector((0,0,.94)),Vector(q)-Vector((0,0,.94)),.34,.31)
        for x in (-5.4,-2.8,-.41,2.2,4.76,7.2,9.53,11.71):
            strut("rust",(x,y,-5.62),(x+1.01,y,-6.41),.145,.20)
    for x in (-4.82,-1.36,3.38,7.77,11.15):
        strut("girder",(x,-2.22,-5.64),(x,2.22,-5.64),.24,.26)
    for xa,xb,w,mat in [(-7.36,-4.5,1.91,"faded"),(-4.34,-.86,2.16,"verd"),
                         (-.74,4.38,2.15,"gun"),(4.50,8.1,2.08,"rust"),(8.23,12.66,1.96,"verd")]:
        pts=[(xa,-w,-5.36),(xb-.23,-w,-5.34),(xb,-w+.44,-5.34),(xb,w-.17,-5.34),
             (xa+.3,w,-5.35),(xa,w-.18,-5.35)]
        plate(mat,pts,Vector((0,0,1)),.15)
    part("Pinned trunnion standards")
    for j,angle in enumerate((-55,125)):
        a=math.radians(angle)
        out=across*math.cos(a)+rise*math.sin(a)
        pivot=rim(angle,1.065,-1.10)
        foot=Vector((pivot.x, -2.08 if j==0 else 2.08, -5.47))
        for d,pad in [(-4.26,-.16),(4.42,.20)]:
            base=foot+Vector((d,pad,0))
            elbow=base.lerp(pivot,.45)+Vector((.38 if d>0 else -.49,pad*.8,0))
            strut("girder",base,elbow,.89,.78)
            strut("rust",elbow,pivot,.78,.72)
            lift=out*.37
            strut("verd" if d<0 else "faded",base+lift,elbow+lift,.77,.175)
            strut("verd",elbow+lift,pivot+lift,.64,.165)
        for mat,rad,length,dx in [("gun",1.47,1.29,-.56),("oxide",1.32,.31,.72),
                                  ("faded",1.05,.21,1.01),("rust",.74,.27,1.21),("steel",.45,.10,1.46)]:
            axle(mat,pivot+out*dx,out,[(rad*.95,0),(rad,length*.26),(rad*.92,length)],12)
        if j==0:
            heel=foot+Vector((-1.84,-.18,.04))
            path=[heel,heel.lerp(pivot,.25)+Vector((1.18,-.29,-.22)),
                  heel.lerp(pivot,.59)+Vector((1.24,-.20,-.35)),pivot]
            for idx,(aa,cc) in enumerate(zip(path,path[1:])):
                v=cc-aa;aa=aa+.015*v;cc=cc-.020*v
                tangent=v.normalized()
                w=tangent.cross(out).normalized()
                ring=lambda ctr,width,depth:[ctr+w*width*s+out*depth*t for s,t in
                                             ((-1,-1),(1,-1),(1,1),(-1,1))]
                b.emit(("oxide","verd","faded")[idx],*kit["loft"]([ring(aa,.53,.31),ring(cc,.66,.31)]))
    part("Cradle hydraulics and service rail")
    for y in (-1.5,1.38):
        kit["pipe"](b,"verd",[(11.9,y,-5.11),(9.8,y,-5.02),(9.30,y,-4.43),
                 (7.48,y,-4.43),(7.0,y,-4.94),(4.20,y,-4.94)],.145,bend=.22,collars="oxide")
    for x in (4.7,5.29):
        axle("faded",(x,-1.06,-5.16),(0,0,1),[(.18,0),(.25,.18),(.25,.82),(.18,.98)],8)
    box("rustdk",(11.73,.31,-4.99),(2.55,1.39,.63))
    for y in (-.44,-.02,.40):
        strut("gun",(10.85,y,-4.61),(12.42,y,-4.61),.15,.12)
    for x in (-3.57,-1.86,.08):
        strut("orange",(x,-1.89,-5.24),(x,-1.89,-4.79),.048,.05)
    strut("tan",(-3.57,-1.89,-4.79),(.08,-1.89,-4.79),.062,.062)
    box("gun",(2.54,-1.70,-5.40),(2.91,1.15,.88),.15)
    box("verd",(2.55,-2.12,-4.98),(2.77,.60,.20),.09)
    box("slate",(2.49,-2.29,-5.34),(2.13,.12,.32),.07)
    for x in (1.69,2.00,2.31):
        box("win",(x,-2.39,-5.31),(.16,.06,.10),.025)

    for detached in (False,True):
        name="Detached mirror wing" if detached else "Dish"
        start,end=(136,216) if detached else (-143,133)
        spokes=[137,157,179,199,215] if detached else [-142,-120,-91,-60,-25,7,37,69,98,132]
        with b.push(petal_pose if detached else Matrix.Identity(4)):
            part(name+" triangulated radial frames")
            annulus(start,end)
            for a in spokes:
                spoke(a,.30 if detached else .025,1.015)
            if detached:
                for a in (141,176,216):
                    p=rim(a,.57,-.60); q=rim(a,.34,-.70)
                    strut("girder",p,q,.19,.21)
            part(name+" battered rim plates")
            spans=([(140,158,"faded"),(159,179,"verd"),(180,201,"verd"),(202,214,"chalk")] if detached else
                   [(-143,-120,"verd"),(-119,-98,"faded"),(-97,-77,"rust"),(-76,-52,"verd"),(-51,-26,"verd"),
                    (-25,0,"chalk"),(1,27,"verd"),(28,56,"faded"),(57,82,"verd"),(84,104,"gun"),(113,132,"chalk")])
            for idx,(a,c,mat) in enumerate(spans):
                rim_armor(a,c,mat,int(idx==0 or idx==len(spans)-1))
                mid=a+(c-a)*.66
                rim_mark("rust",[(mid-3.7,1.103),(mid-1.1,1.095),(mid-.4,1.066),
                         (mid+.7,1.079),(mid+1.5,1.061),(mid+2.2,1.079),(mid+3.2,1.103)])
            for a in ((176,179,182) if detached else (-24,-21,-18)):
                rim_mark("orange",[(a,1.012),(a+1.42,1.013),(a+1.9,1.089),(a+.56,1.091)])
            if detached:
                for angle,length in [(139,1.91),(152,1.28),(212,1.76)]:
                    root=rim(angle,.61,-.70)
                    end=rim(angle,.43,-.83)+across*length*.25
                    strut("oxide",root,end,.29,.24)
                    strut("gun",root-normal*.19,end-normal*.19-rise*.22,.31,.15)
            else:
                part("Sheared lower rim skin")
                rim_mark("faded",[(-143,1.004),(-139,1.004),(-136,1.063),(-139,1.098),
                        (-145,1.108),(-146,1.077),(-150,1.079),(-148,1.051),(-151,1.040),(-145,1.024)])
            part(name+" silvered hexagonal tiles")
            for col in range(-6,7):
                for row in range(-5,6):
                    u=1.5*hex_radius*col
                    v=math.sqrt(3)*hex_radius*(row+.5*(col%2))
                    angle=math.degrees(math.atan2(v,u))%360
                    wing=135<=angle<=217 and math.hypot(u,v)>.29*radius
                    if wing!=detached or (col,row) in [(-2,-1),(-1,1),(-2,2),(1,3),(-3,-2)]:
                        continue
                    outline=facet_outline(u,v)
                    if len(outline)<3:
                        continue
                    area=abs(sum(a[0]*c[1]-a[1]*c[0] for a,c in zip(outline,outline[1:]+outline[:1])))/2
                    if area<.13:
                        continue
                    u=sum(x for x,y in outline)/len(outline)
                    v=sum(y for x,y in outline)/len(outline)
                    ctr=face(u,v)
                    tangent_u=across+normal*u/(2*focal_length)
                    tangent_v=rise+normal*v/(2*focal_length)
                    outward=tangent_u.cross(tangent_v).normalized()

                    def tile_point(pu,pv):
                        return ctr+tangent_u*(pu-u)+tangent_v*(pv-v)

                    corners=[tile_point(x,y) for x,y in outline]
                    b.emit("rustdk",*kit["loft"]([[p-outward*.20 for p in corners],corners]))
                    light=u*.70-v*.43
                    mat="optical_blue" if light<-.65 else "optical_steel" if light<2.15 else "optical_silver" if light<4.9 else "optical_champagne"
                    glass=[(x+(u-x)*.025,y+(v-y)*.025) for x,y in outline]
                    plate(mat,[tile_point(x,y)+outward*.035 for x,y in glass],outward,.045)
                    for low,high,reflection in [(-2.6,-1.75,"optical_silver"),(3.04,3.32,"optical_steel")]:
                        stripe=clip_polygon(glass,lambda x,y:.47*x+y-low)
                        stripe=clip_polygon(stripe,lambda x,y:high-.47*x-y)
                        if len(stripe)>=3:
                            plate(reflection,[tile_point(x,y)+outward*.075 for x,y in stripe],outward,.026)
                    axle("tan",corners[1].lerp(ctr,.05),outward,[(.068,0),(.061,.081)],6)

    detached=False
    part("Focal carriage triangulated booms")
    focus=center+normal*focal_length
    joint=focus-normal*1.94+rise*.32
    for u,v in ((1.45,6.27),(-.70,-5.35),(6.79,.47)):
        base=face(u,v,-.47)
        elbow=base.lerp(joint,.57)+rise*(.63 if v>0 else -.26)
        for p,q,w in ((base,elbow,.31),(elbow,joint,.20)):
            strut("oxide",p,q,w,w*1.16)
            strut("tan",p+across*.14,q+across*.14,w*.24,w*.35)
        axle("gun",elbow-across*.20,across,[(.28,0),(.28,.43)],8)
        axle("tan",elbow+across*.24,across,[(.14,0),(.13,.065)],8)
    for s in (-1,1):
        strut("gun",joint+rise*.28,focus+across*s*.52+rise*.52,.14,.21)
    kit["tube"](b,"rustdk",[face(1.45,6.27),joint.lerp(face(1.45,6.27),.52)-rise*.96,
                          joint-rise*.47,focus+rise*.35],.07,smooth=4)
    part("Focal receiver")
    for mat,r,dx,length in [("gun",.65,-.46,.85),("orange",.68,-.20,.44),("oxide",.61,.24,.25),
                            ("steeldk",.51,.48,.17),("glass",.36,.645,.06)]:
        axle(mat,focus+normal*dx,normal,[(r*.91,0),(r,.07),(r*.95,length)],8)
    axle("optical_silver",focus+normal*.709-across*.105+rise*.095,normal,[(.082,0),(.065,.015)],8)
