"""Full-kit fittings. Datums are taken from the saved layout before replacing its equipment."""
import bpy
from mathutils import Vector
from world_shapes import *
from geometry import solid,ROCK
from sector_work import girder,eye,conveyor
from world_standard import deck_walk


def objects(prefix):
    return sorted((o for o in bpy.context.scene.objects if o.name.startswith(prefix)),key=lambda o:o.name)


def retain(prefixes=(),rock=False):
    for o in list(bpy.context.scene.objects):
        if o.name.startswith(prefixes):continue
        if rock and any(m and m.name=='Basalt' for m in o.data.materials):continue
        bpy.data.objects.remove(o,do_unlink=True)


def remove(prefixes):
    for o in list(bpy.context.scene.objects):
        if o.name.startswith(prefixes):bpy.data.objects.remove(o,do_unlink=True)


def bounds(o):
    pts=[o.matrix_world@v.co for v in o.data.vertices]
    return [Vector([fn(p[k] for p in pts) for k in range(3)]) for fn in (min,max)]


def pad(prefix,index=0):
    obj=objects(prefix)[index]
    vs=[obj.matrix_world@v.co for v in obj.data.vertices];z=max(v.z for v in vs)
    pts=[v for v in vs if abs(v.z-z)<.001]
    return sum(pts,Vector())/len(pts)


def small_bin(x,y,z,l,w,h,mat=HULL):
    slab("Freight bin",x,y,l,w,z,z+h,.075,.034,mat=mat)
    slab("Removable bin lid",x,y,l+.025,w+.025,z+h-.02,z+h+.046,.065,.019,mat=PATCH)
    for dx in [-l*.29,l*.29]:
        pipe_run("Hold-down band",[(x+dx,y-w*.52,z+.01),(x+dx,y-w*.52,z+h+.056),
                 (x+dx,y+w*.52,z+h+.056),(x+dx,y+w*.52,z+.01)],.036,IRON)


def branch_hab(name,x,y,az,z,l,w,h,variant):
    with at(x,y,z,az):
        slab("Bolted bearing sill",0,0,l-.14,w-.10,-.085,.15,.14,.04,mat=IRON)
        forms={"Shipboard galley":"shed","Crew stores":"can","Prospector's pressure cabin":"lookout",
               "Family sleeping wing":"can","Family kitchen and dayroom":"shed","Winding engine control room":"lookout"}
        housing(name,l,w,h,(-.04,min(l*.53,2.62)),form=forms.get(name,"standard"))
        if variant=='air':
            louvres(l*.30,w*.19,h,.54,min(.36,w*.35),3,90)
            pipe_run("Filter return",[(l*.47,.22,h-.13),(l*.42,w*.44,h+.02),(l*.20,w*.44,h+.02)],.062)
        elif variant=='locker':
            slab("Pressurised side locker",l*.18,w*.49,.89,.48,.13,.67,.13,.048)
        elif variant=='seam':
            plate("Replaced roof corner",[(l*.12,.03),(l*.40,.03),(l*.39,w*.38),(l*.23,w*.38)],h-.028,h+.056,.021,mat=PATCH)
        deck_walk("Threshold walk",[(-l*.5+.10,-w*.5-.20,.145),(l*.5-.12,-w*.5-.20,.145)],.46)


def deck_marks(x,y,z,length,width):
    for sx in [-1,1]:
        for sy in [-1,1]:
            pt=Vector((x+sx*length/2,y+sy*width/2,z))
            beam("Inset deck corner",pt,pt-X*sx*.64,.066,.016,IRON)
            beam("Inset deck corner",pt,pt-Y*sy*.42,.066,.016,IRON)


def work_lamp(x,y,z):
    slab("Industrial work light",x,y,.32,.18,z-.055,z+.08,.041,.023,mat=IRON)
    slab("Work light lens",x,y-.046,.23,.073,z+.076,z+.095,.016,.008,mat=LIGHT)
