"""Mesh primitives for the Shoal blockouts. Coordinates are in game units."""
from contextlib import contextmanager
from math import sin, cos, pi, radians, atan2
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


def solid(name, lower, upper, mat):
    n = len(lower)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2*n))]
    faces += [(i, (i+1)%n, n+(i+1)%n, n+i) for i in range(n)]
    return mesh(name, list(lower)+list(upper), faces, mat)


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
    rim=[u*cos(i*TAU/n)+v*sin(i*TAU/n) for i in range(n)]
    return solid(name,[a+radius*t for t in rim],[b+(radius if radius2 is None else radius2)*t for t in rim],mat)


def pipe(name, path, radius, mat=IRON, n=8, closed=False):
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
    return mesh(name,verts,faces,mat)


def arc(name, x,y,z, outer,inner,height, start=0,end=360,mat=HULL,n=32, squash=1):
    verts=[]
    for i in range(n+1):
        t=radians(start+(end-start)*i/n)
        for r,h in [(inner,0),(outer,0),(outer,height),(inner,height)]:
            verts.append((x+r*cos(t),y+squash*r*sin(t),z+h))
    faces=[(4*i+j,4*i+(j+1)%4,4*i+4+(j+1)%4,4*i+4+j) for i in range(n) for j in range(4)]
    faces.extend([(0,3,2,1),tuple(range(n*4,n*4+4))])
    return mesh(name,verts,faces,mat)


def disk(name,x,y,z,r,h,mat,n=16):
    return rod(name,(x,y,z),(x,y,z+h),r,mat,n)


def tank(name,x,y,z,length,radius,mat=HULL, bands=True):
    profile=[(-.5,.58),(-.46,.83),(-.37,1),(.37,1),(.46,.83),(.5,.58)]
    for (a,r),(b,s) in zip(profile,profile[1:]):
        rod(name,(x+a*length,y,z),(x+b*length,y,z),r*radius,mat,12,s*radius)
    if bands:
        for f in [-.29,.27]:
            rod(name+" hoop",(x+(f-.025)*length,y,z),(x+(f+.025)*length,y,z),radius*1.055,IRON,12)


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
    for scale,z,jitter in [(.48,-depth,.13),(.87,-depth*.72,.17),(1,-depth*.23,.09),(.88,-.12*depth,.09),(.68,0,.055),(.33,.045*depth,.06)]:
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
    return mesh(name,verts,faces,ROCK)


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
    modifier.ratio=.14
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
        box("Case lashing",x+l*f,y,z,.085*l,w*1.024,h*1.045,IRON,.18)


def engine(x,y,z,l,r):
    rod("Drive jacket",(x-l*.5,y,z),(x+l*.5,y,z),r,HULL,12,r*.8)
    rod("Nozzle rim",(x-l*.56,y,z),(x-l*.38,y,z),r*1.14,PATCH,12)
    rod("Nozzle throat",(x-l*.57,y,z),(x-l*.56,y,z),r*.79,DARK,12)
    for f in [.02,.20,.38]:
        rod("Cooling collar",(x+l*(f-.035),y,z),(x+l*(f+.035),y,z),r*(1.06-.2*f),IRON,12)
