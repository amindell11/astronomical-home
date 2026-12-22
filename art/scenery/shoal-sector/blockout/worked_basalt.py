"""Local excavations and wear on the settlement rock. All cut dimensions are game units."""
from math import radians,cos,sin,pi,ceil
from random import Random
import bpy
import bmesh
from mathutils import Vector
from mathutils import noise
from mathutils.bvhtree import BVHTree
from working_modules import *
from geometry import ROCK


def rock_objects():
    return [o for o in bpy.context.scene.objects if o.type=='MESH' and any(m and m.name=='Basalt' for m in o.data.materials)]


def terrain():
    vs=[];faces=[]
    for o in rock_objects():
        base=len(vs)
        vs.extend(o.matrix_world@v.co for v in o.data.vertices)
        faces.extend(tuple(base+j for j in p.vertices) for p in o.data.polygons)
    return BVHTree.FromPolygons(vs,faces)


def angular_stone(name,x,y,z,l,w,h,turn,rng):
    points=[]
    n=6 if l<.55 else 8
    for i in range(n):
        a=(i+rng.uniform(-.18,.18))*TAU/n
        r=rng.uniform(.79,1.12)
        points.append((l*.5*cos(a)*r,w*.5*sin(a)*r))
    rings=[]
    strata=[(.64,.64,-.66,-.08),(1,1,-.13,0),(.86,.90,.32,.03),(.52,.61,.51,.11)]
    if l<.55:strata.pop(2)
    for sx,sy,zz,shear in strata:
        rings.append([(xx*sx+l*shear,yy*sy,h*(zz+rng.uniform(-.075,.075))) for xx,yy in points])
    with at(x,y,z,turn):
        obj=loft(name,rings,ROCK)
        bm=bmesh.new();bm.from_mesh(obj.data)
        bmesh.ops.triangulate(bm,faces=bm.faces[:])
        bm.to_mesh(obj.data);bm.free()


def fracture_inner_wall():
    rng=Random(701)
    sites=[(-12,1,6),(14,6,4),(1.5,10,1.9),(-4,-10.8,1.9),(6,-10.0,1.9)]
    for o in rock_objects():
        bm=bmesh.new();bm.from_mesh(o.data)
        for threshold in [2.2,1.15]:
            edges=[]
            for e in bm.edges:
                p=o.matrix_world@((e.verts[0].co+e.verts[1].co)*.5)
                d=min(((p.x-x)**2+(p.y-y)**2)**.5-r for x,y,r in sites)
                n=sum((f.normal for f in e.link_faces),Vector()).normalized()
                inward=-(p.x*n.x+p.y*n.y)/max(1,(p.x*p.x+p.y*p.y)**.5)
                if (d<2.1 or (inward>.43 and p.xy.length<14)) and e.calc_length()>threshold*(1+max(0,d)*.17):
                    edges.append(e)
            if not edges:continue
            result=bmesh.ops.subdivide_edges(bm,edges=edges,cuts=1,use_grid_fill=True)
            bm.normal_update()
            for v in result['geom_inner']:
                if not isinstance(v,bmesh.types.BMVert):continue
                p=o.matrix_world@v.co
                fault=noise.noise(p*.83)
                v.co-=v.normal*(.055+.21*abs(fault))*(.6 if threshold<2 else 1.0)
            bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
        bm.to_mesh(o.data);bm.free();o.data.update()
    tree=terrain()
    for i in range(80):
        t=radians(8+i*4.1)
        direction=Vector((cos(t),sin(t),.0))
        h=rng.uniform(-2.7,.8)
        p,n,_,_=tree.ray_cast(Vector((0,0,h)),direction,22)
        if p is None:continue
        nearest=min(((p.x-x)**2+(p.y-y)**2)**.5-r for x,y,r in sites)
        if nearest>3 and i%4:continue
        length=rng.uniform(.7,1.9) if nearest<2 else rng.uniform(1.4,2.7)
        angular_stone("Fractured inner-wall ledge",p.x+.14*direction.x,p.y+.14*direction.y,p.z,
                      length,rng.uniform(.53,.96),rng.uniform(.32,.68),t*180/pi+90,rng)


class Site:
    def __init__(self,x,y,azimuth,seed):
        self.origin=Vector((x,y,0))
        a=radians(azimuth)
        self.along=Vector((cos(a),sin(a),0))
        self.back=Vector((-sin(a),cos(a),0))
        self.angle=azimuth
        self.rng=Random(seed)

    def world(self,x,y,z):
        return self.origin+self.along*x+self.back*y+Z*z

    def space(self):
        return at(self.origin.x,self.origin.y,0,self.angle)

    def cut(self,name,outline,bottom,top):
        rng=self.rng
        perimeter=[]
        for j,(x,y) in enumerate(outline):
            xx,yy=outline[(j+1)%len(outline)]
            n=max(1,ceil(((x-xx)**2+(y-yy)**2)**.5/1.36))
            for k in range(n):perimeter.append((x+(xx-x)*k/n,y+(yy-y)*k/n))
        center=Vector((sum(x for x,y in outline)/len(outline),sum(y for x,y in outline)/len(outline)))
        rays=[(Vector((x,y))-center).normalized() for x,y in perimeter]
        sections=[(bottom,0)]
        # A quarry bench broadens in broken lifts. Its top edge follows three fracture planes.
        for h,flare in [(.41,.075),(.52,.27),(1.10,.32),(1.22,.61),(1.97,.67),(2.14,.96),(3.26,1.05),(3.47,1.37)]:
            if bottom+h<top-.09:sections.append((bottom+h,flare))
        sections.append((top,sections[-1][1]+.08))
        rings=[]
        for k,(level,flare) in enumerate(sections):
            row=[]
            for i,(x,y) in enumerate(perimeter):
                reach=flare*(.65+.52*sin(i*.93)+.45*rng.random())
                drift=rays[i]*reach
                dz=0 if k in [0,len(sections)-1] else .06*sin(i*1.23+k*.3)
                row.append(self.world(x+drift.x,y+drift.y,level+dz))
            rings.append(row)
        cutter=loft("Temporary excavation",rings,ROCK)
        bm=bmesh.new();bm.from_mesh(cutter.data)
        bmesh.ops.triangulate(bm,faces=bm.faces[:]);bm.to_mesh(cutter.data);bm.free()
        low=[p for ring in rings for p in ring]
        bpy.context.view_layer.update()
        xmin,xmax=min(v.x for v in low),max(v.x for v in low)
        ymin,ymax=min(v.y for v in low),max(v.y for v in low)
        for o in rock_objects():
            if not o.name.startswith(('Hollow basalt ridge','Exposed Shoal basalt','Fractured inner-wall ledge')):continue
            bb=[o.matrix_world@Vector(v) for v in o.bound_box]
            if (max(v.x for v in bb)<xmin or min(v.x for v in bb)>xmax or max(v.y for v in bb)<ymin
                or min(v.y for v in bb)>ymax or max(v.z for v in bb)<bottom or min(v.z for v in bb)>top):continue
            modifier=o.modifiers.new(name,'BOOLEAN')
            modifier.operation='DIFFERENCE'
            modifier.solver='MANIFOLD'
            modifier.object=cutter
            bpy.context.view_layer.objects.active=o
            bpy.ops.object.modifier_apply(modifier=modifier.name)
            if not len(o.data.polygons):bpy.data.objects.remove(o,do_unlink=True)
        bpy.data.objects.remove(cutter,do_unlink=True)

    def bench(self,name,x0,x1,y0,y1,z,roof=16):
        rng=self.rng
        clipped=min(.37,(x1-x0)*.09,(y1-y0)*.16)
        outline=[(x0+clipped,y0),(x1-clipped*.8,y0),(x1,y0+clipped),(x1,y1-.17),
                 (x1-.25,y1),(x0+.37,y1),(x0,y1-.23),(x0,y0+clipped)]
        self.cut(name,outline,z-.092,roof)
        with self.space():
            floor=[(x,y,z-.018) for x,y in outline]
            # The toe tapers back under the floor into the uncut wall.
            middle=[(x+rng.uniform(-.10,.1),y+.13+rng.uniform(-.07,.07),z-.40-rng.random()*.18) for x,y in outline]
            bottom=[(x*.96,y+.53,z-1.55-rng.random()*.54) for x,y in outline]
            loft(name+" cut floor",[bottom,middle,floor],ROCK)
            # The split drill line survives in pieces on the shoulder of the bench.
            for frac in [.14,.68]:
                cx=x0+(x1-x0)*frac
                cy=y1-.18
                length=min(1.21,(x1-x0)*.24)
                drilled_lip(cx,cy,z-.03,length,rng)
                for j in range(6):
                    xx=cx+rng.uniform(-.63,.59)*length
                    yy=cy-rng.uniform(.12,.34)
                    s=rng.uniform(.12,.31)
                    angular_stone("Split basalt spoil",xx,yy,z+s*.22,s*1.44,s,s*.72,rng.uniform(-60,60),rng)
            for frac in [.19,.83]:
                xx=x0+(x1-x0)*frac
                panel("Rock anchor bearing plate",xx,y0+.17,z+.004,.135,.155,.04,IRON,.007)
                cylinder("Rock bolt", (xx,y0+.17,z+.009),(xx,y0+.17,z+.075),.035,PATCH,6)
            for frac in [.31,.76]:
                xx=x0+(x1-x0)*frac
                angular_stone("Sheared bench nose",xx,y0+.038,z-.32,
                              min(1.77,(x1-x0)*.32),.42,.63,-4+8*rng.random(),rng)


def finish_quarry_faces():
    o=bpy.data.objects["Hollow basalt ridge"]
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    for pass_no in range(2):
        candidates=[]
        for e in bm.edges:
            p=o.matrix_world@((e.verts[0].co+e.verts[1].co)*.5)
            west=max(abs(p.x+12.4)-4.2,abs(p.y-.5)-4.6)
            east=max(abs(p.x-13.55)-3.7,abs(p.y-5.25)-3.1)
            remote=min((p.xy-Vector((x,y))).length-r for x,y,r in [(1.2,10.4,1.9),(5.8,-11.3,1.7),(-4.5,-11.8,1.9)])
            distance=max(0,min(west,east,remote))
            if distance>3.1 or abs(p.z)>7 or not e.is_manifold:continue
            n=(e.link_faces[0].normal+e.link_faces[1].normal).normalized()
            if n.z>.995 or n.z<-.85:continue
            priority=e.calc_length()/(.53+distance*.69)
            if priority>1.35:candidates.append((priority,e))
        candidates.sort(key=lambda item:item[0],reverse=True)
        result=bmesh.ops.subdivide_edges(bm,edges=[e for _,e in candidates[:560]],cuts=1,use_grid_fill=True)
        bm.normal_update()
        for v in result['geom_inner']:
            if not isinstance(v,bmesh.types.BMVert):continue
            p=o.matrix_world@v.co
            joint=abs(sin(2.67*p.z+.62*p.x+.74*p.y))
            notch=.26 if joint<.35 else .06
            v.co-=v.normal*(notch+.10*abs(noise.noise(p*1.49)))/(1+pass_no*.52)
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    bm.to_mesh(o.data);bm.free();o.data.update()


def dress_face(site,x0,x1,back,z0,seed):
    rng=Random(seed)
    tree=terrain()
    for j in range(19):
        x=x0+(x1-x0)*j/18
        h=z0+rng.uniform(.23,1.82)
        start=site.world(x,back-.17,h)
        p,n,_,_=tree.ray_cast(start,site.back,2.75)
        if p is None or abs(n.z)>.86:continue
        along=n.cross(Z).normalized()
        up=n.cross(along).normalized()
        if j%4==1:
            points=[p+along*a+up*b for a,b in [(-.09,-.09),(.09,-.09),(.09,.09),(-.09,.09)]]
            solid("Rock face anchor plate",[v-n*.014 for v in points],[v+n*.025 for v in points],IRON,False)
            cylinder("Face restraint bolt",p+n*.012,p+n*.087,.033,PATCH,6)
        else:
            atrock=p-n*.10
            angular_stone("Parted basalt slab",atrock.x,atrock.y,atrock.z,rng.uniform(.53,1.27),
                          rng.uniform(.30,.45),rng.uniform(.19,.39),site.angle+rng.uniform(-11,11),rng)


def drilled_lip(x,y,z,length,rng):
    # Each socket has an open mouth and a recessed bottom in the same mesh.
    count=max(3,round(length/.23))
    n=8
    for j in range(count):
        xx=x-length/2+length*(j+.5)/count
        a=length/count*.5
        b=.105+rng.uniform(-.018,.018)
        r=rng.uniform(.027,.039)
        top=z+.15+.014*rng.uniform(-1,1)
        pts=[]
        for ring in range(4):
            for k in range(n):
                u,v=cos(TAU*k/n),sin(TAU*k/n)
                scale=1/max(abs(u)/a,abs(v)/b)
                if ring==0:pts.append((xx+scale*u,y+scale*v,z-.025))
                elif ring==1:pts.append((xx+scale*u,y+scale*v,top+.015*v))
                elif ring==2:pts.append((xx+r*u,y+r*v,top))
                else:pts.append((xx+r*.88*u,y+r*.88*v,z+.018))
        faces=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
        faces.extend((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(3) for i in range(n))
        mesh("Drill-and-split socket",pts,faces,ROCK)
