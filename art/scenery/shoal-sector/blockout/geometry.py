"""Mesh primitives for the Shoal blockouts. Coordinates are in game units."""
from contextlib import contextmanager
from math import sin, cos, pi, radians, atan2, ceil
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector

TAU = 2 * pi
transform = Matrix.Identity(4)
rng = random.Random()
materials = {}
palette = {
    "Basalt": .165, "Iron": .095, "Hull": .35,
    "Patch": .54, "Recess": .036, "Glass": .92
}
IRON, HULL, PATCH, DARK, LIGHT, ROCK = "Iron", "Hull", "Patch", "Recess", "Glass", "Basalt"


def reset(seed):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng.seed(seed)
    materials.clear()
    for name, value in palette.items():
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = (value, value, value, 1)
        materials[name] = mat


@contextmanager
def at(x=0, y=0, z=0, angle=0, scale=1):
    global transform
    previous = transform
    transform = previous @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(radians(angle), 4, 'Z') @ Matrix.Scale(scale, 4)
    try:
        yield
    finally:
        transform = previous


def mesh(name, verts, faces, mat):
    data = bpy.data.meshes.new(name)
    data.from_pydata([transform @ Vector(v) for v in verts], [], faces)
    data.materials.append(materials[mat])
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def bevel(obj, width, segments=2):
    bm=bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    edges=[e for e in bm.edges if e.is_manifold and e.calc_face_angle(0)>.38]
    bmesh.ops.bevel(bm,geom=edges,offset=width,segments=segments,affect='EDGES',clamp_overlap=True)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def solid(name, lower, upper, mat, rounded=True):
    n = len(lower)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2*n))]
    faces += [(i, (i+1)%n, n+(i+1)%n, n+i) for i in range(n)]
    obj=mesh(name, list(lower)+list(upper), faces, mat)
    thickness=min((Vector(a)-Vector(b)).length for a,b in zip(lower,upper))
    if rounded and thickness>=.08:
        bevel(obj,min(.13,thickness*.19),2 if thickness>=.85 else 1)
    return obj


def plate(name, outline, z, height, mat=HULL):
    return solid(name, [(x,y,z) for x,y in outline], [(x,y,z+height) for x,y in outline], mat)


def box(name, x, y, z, length, width, height, mat=HULL, clip=.12):
    a,b=length/2,width/2
    c=min(a,b)*clip
    outline=[(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]
    return plate(name, [(x+i,y+j) for i,j in outline],z-height/2,height,mat)


def rod(name, start, end, radius, mat=IRON, n=8, radius2=None):
    a,b=Vector(start),Vector(end)
    d=(b-a).normalized()
    normal=Vector((0,0,1)) if abs(d.z)<.85 else Vector((0,1,0))
    u=d.cross(normal).normalized()
    v=d.cross(u)
    if n<8:
        rim=[u*cos(i*TAU/n)+v*sin(i*TAU/n) for i in range(n)]
        return solid(name,[a+radius*t for t in rim],[b+(radius if radius2 is None else radius2)*t for t in rim],mat,False)
    r2=radius if radius2 is None else radius2
    length=(b-a).length
    lip=min(radius*.13,r2*.13,length*.22,.13)
    stations=[(0,radius-lip),(lip,radius),(length-lip,r2),(length,r2-lip)]
    return turned(name,a,d,u,v,stations,mat,segments(max(radius,r2)))


def segments(radius):
    return min(64,max(16,4*ceil((11+9*radius)/4)))


def turned(name, origin, axis, u,v, stations, mat,n,caps=True):
    verts=[origin+axis*x+r*(u*cos(TAU*i/n)+v*sin(TAU*i/n)) for x,r in stations for i in range(n)]
    faces=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(stations)-1) for i in range(n)]
    if caps:faces.extend([tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))])
    obj=mesh(name,verts,faces,mat)
    for p in obj.data.polygons:
        p.use_smooth=len(p.vertices)==4
    return obj


def pipe(name, path, radius, mat=IRON, n=8, closed=False):
    if n>=8: n=segments(radius) if radius>=.15 else 10
    pts=list(map(Vector,path))
    verts=[]
    for i,p in enumerate(pts):
        left=pts[(i-1)%len(pts)] if i or closed else p
        right=pts[(i+1)%len(pts)] if i+1<len(pts) or closed else p
        d=(right-left).normalized()
        up=Vector((0,0,1)) if abs(d.z)<.99 else Vector((0,1,0))
        u=d.cross(up).normalized()
        v=d.cross(u)
        verts.extend(p+radius*(u*cos(TAU*j/n)+v*sin(TAU*j/n)) for j in range(n))
    faces=[]
    for i in range(len(pts) if closed else len(pts)-1):
        k=(i+1)%len(pts)
        faces.extend((i*n+j,i*n+(j+1)%n,k*n+(j+1)%n,k*n+j) for j in range(n))
    if not closed:
        faces.extend([tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))])
    obj=mesh(name,verts,faces,mat)
    if n>=8:
        for p in obj.data.polygons: p.use_smooth=len(p.vertices)==4
    return obj


def arc(name, x,y,z, outer,inner,height, start=0,end=360,mat=HULL,n=0, squash=1):
    n=max(3,n,ceil((end-start)/360*max(32,segments(outer))))
    closed=abs(end-start-360)<1e-5
    lip=min(height*.28,(outer-inner)*.25,.12)
    profile=[(inner,lip),(inner+lip*.28,lip*.28),(inner+lip,0),
             (outer-lip,0),(outer-lip*.28,lip*.28),(outer,lip),
             (outer,height-lip),(outer-lip*.28,height-lip*.28),(outer-lip,height),
             (inner+lip,height),(inner+lip*.28,height-lip*.28),(inner,height-lip)]
    verts=[]
    rings=n if closed else n+1
    for i in range(rings):
        t=radians(start+(end-start)*i/n)
        verts.extend((x+r*cos(t),y+squash*r*sin(t),z+h) for r,h in profile)
    m=len(profile)
    faces=[(i*m+j,i*m+(j+1)%m,((i+1)%rings)*m+(j+1)%m,((i+1)%rings)*m+j) for i in range(n) for j in range(m)]
    if not closed:faces.extend([tuple(reversed(range(m))),tuple(range(n*m,n*m+m))])
    obj=mesh(name,verts,faces,mat)
    for p in obj.data.polygons:p.use_smooth=len(p.vertices)==4
    return obj


def disk(name,x,y,z,r,h,mat,n=16):
    return rod(name,(x,y,z),(x,y,z+h),r,mat,n)


def tank(name,x,y,z,length,radius,mat=HULL, bands=True):
    profile=[(-.5,.43),(-.479,.69),(-.452,.81),(-.414,.91),(-.335,1),
             (.335,1),(.414,.91),(.452,.81),(.479,.69),(.5,.43)]
    turned(name,Vector((x,y,z)),Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)),
           [(t*length,r*radius) for t,r in profile],mat,segments(radius))
    if bands:
        for f in [-.29,.27]:
            turned(name+" hoop",Vector((x+f*length,y,z)),Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)),
                   [(-length*.035,radius*.99),(-length*.025,radius*1.065),(length*.025,radius*1.065),(length*.035,radius*.99)],IRON,segments(radius),caps=False)


def rail(name, path, height=.45,r=.055):
    pipe(name+" handrail",[(x,y,z+height) for x,y,z in path],r,PATCH)
    for a,b in zip(path,path[1:]):
        a,b=Vector(a),Vector(b)
        count=max(1,round((b-a).length/1.5))
        for j in range(count):
            p=a.lerp(b,j/count)
            rod(name+" stanchion",p,p+Vector((0,0,height)),r,IRON)
    x,y,z=path[-1]
    rod(name+" end post",(x,y,z),(x,y,z+height),r,IRON)


def truss(name,start,end,width,depth,cells):
    a,b=Vector(start),Vector(end)
    along=b-a
    side=Vector((-along.y,along.x,0)).normalized()*width/2
    down=Vector((0,0,-depth))
    for s in [-1,1]:
        for h in [Vector((0,0,0)),down]:
            rod(name+" chord",a+s*side+h,b+s*side+h,width*.075,IRON,5)
        for i in range(cells):
            p=a+along*i/cells+s*side
            q=p+along/cells
            rod(name+" diagonal",p+(down if i%2 else Vector()),q+(Vector() if i%2 else down),width*.049,PATCH,5)
    for i in range(cells+1):
        p=a+along*i/cells
        rod(name+" cross tie",p-side,p+side,width*.06,IRON,5)


def basalt(name, outline, top, depth):
    # Fractures carry through the shoulders, with a broken crown over the central bench.
    cx=sum(x for x,y in outline)/len(outline)
    cy=sum(y for x,y in outline)/len(outline)
    rings=[]
    for scale,z,jitter in [(.48,-depth,.13),(.87,-depth*.72,.17),(1,-depth*.23,.09),(.88,-.12*depth,.09),(.68,-.045*depth,.14),(.33,-.095*depth,.16)]:
        ring=[]
        for i,(x,y) in enumerate(outline):
            qx,qy=outline[(i+1)%len(outline)]
            along=rng.uniform(-.15,.25)
            s=scale*(1+rng.uniform(-.065,.065))
            ring.append((cx+(x-cx+(qx-x)*along)*s,cy+(y-cy+(qy-y)*along)*s,top+z+rng.uniform(-jitter,jitter)*depth))
        rings.append(ring)
    n=len(outline)
    verts=sum(rings,[])+[(cx,cy,top+.065*depth)]
    faces=[tuple(reversed(range(n)))]
    for l in range(len(rings)-1):
        for i in range(n):
            a=l*n+i;b=l*n+(i+1)%n;c=b+n;d=a+n
            faces.extend([(a,b,c),(a,c,d)] if rng.random()<.5 else [(a,b,d),(b,c,d)])
    faces += [(5*n+i,5*n+(i+1)%n,len(verts)-1) for i in range(n)]
    return fractured_rock(name,verts,faces, min(2.4,depth*.36))


def fractured_rock(name,verts,faces,spacing):
    from mathutils import noise
    bm=bmesh.new()
    points=[bm.verts.new(Vector(v)) for v in verts]
    for f in faces:bm.faces.new([points[i] for i in f])
    bmesh.ops.triangulate(bm,faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bm.verts.index_update()
    verts=[v.co.copy() for v in bm.verts]
    triangles=[tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    for scale in [3.0,1.65,1.0]:
        normals={}
        for a,b,c in triangles:
            normal=(verts[b]-verts[a]).cross(verts[c]-verts[a])
            for p,q in [(a,b),(b,c),(c,a)]:
                edge=(min(p,q),max(p,q))
                if (verts[p]-verts[q]).length>spacing*scale:
                    normals[edge]=normals.get(edge,Vector())+normal
        mids={}
        for edge,n in sorted(normals.items()):
            a,b=edge
            center=verts[a].lerp(verts[b],.5)
            slip=noise.noise(center/(1.72*spacing))
            p=verts[a].lerp(verts[b],.5+.125*slip)
            fracture=noise.noise(p/(spacing*1.85))
            notch=-.18 if abs(fracture)<.13 else .055
            mids[edge]=len(verts)
            verts.append(p+n.normalized()*spacing*scale*(notch+fracture*.16))
        split=[]
        for a,b,c in triangles:
            for _ in range(3):
                ab=mids.get((min(a,b),max(a,b)))
                bc=mids.get((min(b,c),max(b,c)))
                ca=mids.get((min(c,a),max(c,a)))
                if ab is not None and (bc is not None or ca is None):break
                a,b,c=b,c,a
            if ab is None:split.append((a,b,c))
            elif bc is None:split.extend([(a,ab,c),(ab,b,c)])
            elif ca is None:split.extend([(a,ab,c),(ab,bc,c),(ab,b,bc)])
            else:split.extend([(a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca)])
        triangles=split
    return mesh(name,verts,triangles,ROCK)


def load_basalt():
    global field_stone
    root=Path(__file__).resolve().parents[4]
    path=root/'src/Asteroids3D/Assets/Visuals/Environment/Asteroids/DrawnField/Shape10/Asteroid10.fbx'
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    stone=next(o for o in bpy.context.selected_objects if o.type=='MESH')
    bm=bmesh.new()
    bm.from_mesh(stone.data)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.0001)
    bm.to_mesh(stone.data)
    bm.free()
    modifier=stone.modifiers.new("Outcrop facets",'DECIMATE')
    modifier.ratio=.32
    bpy.context.view_layer.objects.active=stone
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    coords=[stone.matrix_world @ v.co for v in stone.data.vertices]
    low=Vector([min(v[k] for v in coords) for k in range(3)])
    high=Vector([max(v[k] for v in coords) for k in range(3)])
    field_stone=([tuple((v[k]-(low[k]+high[k])*.5)/(high[k]-low[k]) for k in range(3)) for v in coords],[p.vertices[:] for p in stone.data.polygons])


def outcrop(x,y,z,l,w,h,angle,roll=0):
    verts,faces=field_stone
    rotation=Matrix.Rotation(radians(roll),3,'X')
    with at(x,y,z,angle):
        mesh("Exposed Shoal basalt",[(rotation @ Vector((vx*l,vy*w,vz*h))) for vx,vy,vz in verts],faces,ROCK)


def wheelhouse(x,y,z,l,w,h,angle=0):
    with at(x,y,z,angle):
        outline=[(-.49,-.39),(-.32,-.5),(.25,-.46),(.51,-.20),(.51,.22),(.23,.46),(-.32,.5),(-.49,.35)]
        def rim(scale,dx,level):
            return [((a*scale+dx)*l,b*scale*w,level*h) for a,b in outline]
        solid("Wheelhouse sill",rim(1,0,-.27),rim(1,0,.22),HULL)
        solid("Angled glazed bridge",rim(1,0,.22),rim(.78,-.09,.77),LIGHT)
        for i in [1,2,3,4,5,6]:
            rod("Bridge mullion",rim(1.005,0,.22)[i],rim(.787,-.09,.77)[i],min(l,w)*.036,IRON,5)
        solid("Bridge roof",rim(.8,-.09,.77),rim(.70,-.11,.92),HULL)
        box("Bridge ventilator",-l*.23,0,h*.92,l*.23,w*.27,h*.14,IRON)


def hab(x,y,z,length,width,height,angle=0):
    with at(x,y,z,angle):
        # Tapering upper shoulders carry a window band readable from above.
        a,b,h=length/2,width/2,height
        sections=[(-a,.69,.72),(-a*.82,1,1),(a*.72,1,1),(a,.72,.82)]
        verts=[]
        for xx,w,v in sections:
            verts += [(xx, yy*b*w,zz*h*v) for yy,zz in [(-.8,-.32),(.8,-.32),(1,.10),(.87,.59),(.54,.91),(-.54,.91),(-.87,.59),(-1,.10)]]
        faces=[tuple(reversed(range(8))),tuple(range(24,32))]
        faces += [(8*i+j,8*(i+1)+j,8*(i+1)+(j+1)%8,8*i+(j+1)%8) for i in range(3) for j in range(8)]
        mesh("Salvaged pressure cabin",verts,faces,HULL)
        for side in [-1,1]:
            for i in range(max(3,round(length/.58))):
                count=max(3,round(length/.58))
                xx=-a*.77+(i+.5)*length*.72/count
                reach=length*.72/count*.69/2
                window=[(xx-reach,side*b*.82,h*.66),(xx+reach,side*b*.82,h*.66),(xx+reach,side*b*.65,h*.83),(xx-reach,side*b*.65,h*.83)]
                mesh("Clerestory pane",window,[(0,1,2,3)],LIGHT)
        for f in [-.24,.12]:
            box("Roof repair plate",length*f,0,.918*h,length*.31,width*.44,.055*h,PATCH)
        disk("Pressure hatch",a*.49,0,h*.925,width*.17,h*.055,IRON)
        disk("Hatch lid",a*.49,0,h*.97,width*.125,h*.04,PATCH)
        for f in [-.42,.39]:
            rod("Cabin collar",(length*(f-.018),0,h*.27),(length*(f+.018),0,h*.27),.54*width,IRON,8)


def crate(x,y,z,l,w,h):
    box("Freight case",x,y,z,l,w,h,PATCH,.32)
    for f in [-.28,.28]:
        a,b=w*.517,h*.53
        c=min(a,b)*.24
        section=[(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]
        verts=[]
        for dx,scale in [(-.044,1),(-.034,1.045),(.034,1.045),(.044,1)]:
            verts.extend((x+l*(f+dx),y+dy*scale,z+dz*scale) for dy,dz in section)
        mesh("Raised case band",verts,[(k*8+j,k*8+(j+1)%8,(k+1)*8+(j+1)%8,(k+1)*8+j) for k in range(3) for j in range(8)],IRON)


def shell_grid(name, top, rows, cols, thick, mat):
    pts=list(map(Vector,top))
    faces=[]
    normals=[Vector() for p in pts]
    for i in range(rows-1):
        for j in range(cols-1):
            a=i*cols+j
            f=(a,a+cols,a+cols+1,a+1)
            faces.append(f)
            normal=(pts[f[1]]-pts[a]).cross(pts[f[3]]-pts[a]).normalized()
            for k in f:normals[k]+=normal
    count=len(pts)
    base=[p-n.normalized()*thick for p,n in zip(pts,normals)]
    faces.extend(tuple(k+count for k in reversed(f)) for f in faces[:])
    rim=list(range(cols))+[i*cols+cols-1 for i in range(1,rows)]
    rim+=list(range(count-2,count-cols-1,-1))+[i*cols for i in reversed(range(1,rows-1))]
    faces.extend((a,a+count,b+count,b) for a,b in zip(rim,rim[1:]+rim[:1]))
    return mesh(name,pts+base,faces,mat)


def engine(x,y,z,l,r):
    p=[(-.28,.42),(-.39,.56),(-.53,.84),(-.56,1.03),(-.53,1.12),(-.43,1.08),
       (-.35,.98),(-.23,.91),(-.11,.77),(.01,.85),(.31,.83),(.49,.72)]
    obj=turned("Reclaimed drive bell",Vector((x,y,z)),Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)),
               [(a*l,b*r) for a,b in p],HULL,segments(r))
    obj.data.materials.append(materials[DARK])
    for poly in obj.data.polygons:
        if poly.index<segments(r)*2:poly.material_index=1
    for f,rr in [(.04,.88),(.27,.86)]:
        rod("Jacket collar",(x+l*(f-.045),y,z),(x+l*(f+.045),y,z),r*rr,IRON,12)
    for j in range(6):
        a=TAU*j/6
        pipe("Bell cooling loop",[(x+l*t,y+r*b*cos(a),z+r*b*sin(a)) for t,b in [(-.46,1.06),(-.36,1.06),(-.20,.91),(.06,.88)]],max(.042,r*.085),PATCH,6)
