from math import radians, degrees, cos, sin, atan2, ceil
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from working_modules import *

TERRACES=[
    (21, ('long-hab','crew-container','docking-node')),
    (59, ('cut-fuselage','tank-pump','long-hab')),
    (99, ('long-hab','crew-container','long-hab')),
    (142,('reactor-radiator','tank-pump','crew-container')),
    (181,('crew-container','long-hab','cut-fuselage')),
    (217,('cut-fuselage','crew-container','long-hab')),
    (264,('long-hab','reactor-radiator','crew-container')),
    (305,('long-hab','cut-fuselage','docking-node'))]


def terrain():
    verts=[];faces=[]
    for o in bpy.context.scene.objects:
        base=len(verts)
        verts.extend(o.matrix_world@v.co for v in o.data.vertices)
        faces.extend(tuple(base+j for j in p.vertices) for p in o.data.polygons)
    return BVHTree.FromPolygons(verts,faces)


def rock_level(tree,pos):
    pt=tree.ray_cast(Vector((pos.x,pos.y,20)),Vector((0,0,-1)))[0]
    return pt.z if pt else None


def guardrail(a,b):
    a,b=Vector(a),Vector(b)
    for h in [.115,.23]:
        line("Walkway guardrail",[a+Z*h,b+Z*h],.0045,PATCH)
    count=max(1,ceil((b-a).length/.53))
    for j in range(count+1):
        p=a.lerp(b,j/count)
        beam("Guardrail post",p,p+Z*.23,.013,.013,IRON)


def footway(a,b):
    a,b=Vector(a),Vector(b)
    beam("Walkway deck",a-Z*.018,b-Z*.018,.324,.038,HULL)
    side=Z.cross(b-a).normalized()
    for s in [-1,1]:
        beam("Walkway edge channel",a+side*.159*s-Z*.043,b+side*.159*s-Z*.043,.024,.088,IRON)


def bridge(a,b):
    a,b=Vector(a),Vector(b)
    delta=b.z-a.z
    horizontal=Vector((b.x,b.y,a.z))
    run=(horizontal-a).length
    if run<.1:return
    # A level catwalk meets a ladder landing where terrace elevations differ.
    footway(a,horizontal)
    side=Z.cross(horizontal-a).normalized()
    for s in [-1,1]:
        offset=s*side*.156
        guardrail(a+offset,horizontal+offset)
    line("Water distribution main",[a-side*.19-Z*.10,horizontal-side*.19-Z*.10,b-side*.19-Z*.10],.022,IRON)
    if abs(delta)>.04:
        low,high=sorted([a.z,b.z])
        with at(b.x,b.y,0,degrees(atan2(side.y,side.x))):
            panel("Ladder landing",0,0,a.z-.035,.39,.34,.07,HULL)
            panel("Ladder landing",0,0,b.z-.035,.39,.34,.07,HULL)
            for y in [-.056,.056]:
                beam("Access ladder stile",(0,y,low),(0,y,high+.05),.013,.013,PATCH)
            for i in range(ceil((high-low)/.065)+1):
                h=low+i*(high-low)/ceil((high-low)/.065)
                beam("Access ladder rung",(0,-.055,h),(0,.055,h),.012,.012,PATCH)
    # Paired lower chords carry the span into end shoes; the access ladder carries no deck load.
    bays=max(2,ceil(run/.85))
    for s in [-1,1]:
        v=side*(.14*s)
        d=min(.33,run*.074)
        beam("Bridge lower chord",a+v-Z*d,horizontal+v-Z*d,.034,.047,IRON)
        for j in range(bays):
            start=a.lerp(horizontal,j/bays)+v
            end=a.lerp(horizontal,(j+1)/bays)+v
            beam("Bridge diagonal",start-Z*(d if j%2 else .055),end-Z*(.055 if j%2 else d),.022,.027,HULL)
        beam("Landing hanger",horizontal+v-Z*d,b+v+Z*.015,.041,.044,IRON)
    for fraction in [.22,.50,.78]:
        p=a.lerp(horizontal,fraction)
        beam("Pipe bearer",p+side*.16-Z*.054,p-side*.22-Z*.082,.025,.032,IRON)


def fit_terraces():
    tree=terrain()
    anchors=[]
    focus={}
    inhabitants=0
    for index,(azimuth,types) in enumerate(TERRACES):
        theta=radians(azimuth)
        outward=Vector((cos(theta),sin(theta),0))
        along=Vector((sin(theta),-cos(theta),0))
        def xy(x,y):return origin+along*x+outward*y
        hit=next(r*.08 for r in range(14,300) if rock_level(tree,outward*(r*.08)) is not None)
        origin=outward*(hit+.08)
        angle=azimuth-90
        widths=[MODULES[key][3] for key in types]
        total=sum(widths)+.76
        cursor=-total/2
        slots=[]
        samples=[]
        for key,w in zip(types,widths):
            x=cursor+w/2
            cursor+=w+.38
            slots.append((key,x))
            if key=='docking-node':continue
            for dx in [-w*.4,w*.4]:
                for y in [.67,1.75,MODULES[key][2]-.07]:
                    h=rock_level(tree,xy(x+dx,y))
                    if h is not None:samples.append(h)
        samples.sort()
        floor=samples[round((len(samples)-1)*.84)]+.06
        walkway=floor+.115
        with at(origin.x,origin.y,0,angle):
            footway((-total/2-.16,0,walkway),(total/2+.16,0,walkway))
            for side in [-1,1]:
                reach=.70 if types[0 if side<0 else -1]=='docking-node' else 2.15
                beam("Terrace toe girder",(side*(total/2-.06),-.15,floor-.13),
                     (side*(total/2-.06),reach,floor-.13),.11,.15)
            line("Terrace utility header",[(-total/2-.15,.20,walkway-.055),(total/2+.16,.20,walkway-.055)],.025,PATCH)
            for key,x in slots:
                title,make,length,width,pop=MODULES[key]
                inhabitants+=pop
                reverse=key=='docking-node'
                y=.20+length/2 if not reverse else -.77-length/2
                if reverse:
                    footway((x,-.02,walkway),(x,-.80,walkway))
                    for s in [-1,1]:
                        beam("Docking arm side girder",(x+s*.34,.66,floor-.10),(x+s*.34,y-.63,floor-.10),.074,.13)
                        beam("Dock bracket diagonal",(x+s*.34,.78,floor-.84),(x+s*.34,y-.26,floor-.15),.065,.085,PATCH)
                        panel("Capture guide",x+s*.34,y-.57,floor+.06,.10,.32,.20,IRON)
                    guardrail((x-width*.50-.18,-.158,walkway),(x-.19,-.158,walkway))
                    guardrail((x+.19,-.158,walkway),(x+width*.50+.18,-.158,walkway))
                else:
                    guardrail((x-width*.5-.18,-.158,walkway),(x+width*.5+.18,-.158,walkway))
                with at(x,y,floor,-90 if reverse else 90):make()
                for dx in [-width*.35,width*.35]:
                    beam("Module cradle",(x+dx,.06,floor-.037),(x+dx,y+(.5 if not reverse else -.5),floor-.037),.075,.089)
                for sy in ([.62] if reverse else [.61,min(length-.15,2.5)]):
                    p=xy(x,sy)
                    rock=rock_level(tree,p)
                    if rock is not None and floor-rock>.03:
                        beam("Rock socket support",(x,sy,rock-.20),(x,sy,floor+.013),.11,.125)
                        beam("Skid cross bearer",(x-width*.42,sy,floor-.05),(x+width*.42,sy,floor-.05),.085,.095,HULL)
                if key=='tank-pump':
                    line("Pump discharge to settlement main",[(x-.30,y+1.17,floor+.59),(x-.30,y+1.27,floor+.59),
                         (x-.46,y+1.27,floor+.59),(x-.46,y+1.16,floor+.27),(x-.46,.33,floor+.27),
                         (x-.46,.20,walkway-.055)],.031,PATCH)
                elif key=='reactor-radiator':
                    line("Converter feeder to power trunk",[(x-.43,y-.05,floor+.32),(x-.58,y-.05,floor+.32),
                         (x-.58,.42,floor+.27),(x-.58,.20,walkway-.055)],.026,IRON)
                elif not reverse:
                    line("Module service branch",[(x+width*.39,.20,walkway-.055),(x+width*.39,.53,walkway-.055),
                           (x+width*.34,.62,floor+.24),(x+width*.22,.68,floor+.24)],.016,IRON)
                lamp=x-width*.40
                beam("Low work lamp post",(lamp,-.16,walkway),(lamp,-.16,walkway+.29),.017,.019)
                panel("Task lamp housing",lamp,-.16,walkway+.29,.078,.041,.032,IRON,.003,.001)
                panel("Task lamp lens",lamp,-.17,walkway+.306,.045,.021,.009,LIGHT,.002,.001)
        ends=[xy(total/2+.16,0)+Z*walkway,xy(-total/2-.16,0)+Z*walkway]
        anchors.append(ends)
        if index in [0,3]:
            focus['dock' if index==0 else 'plant']=[origin.x,origin.y,walkway,angle]
    for first,second in zip(anchors,anchors[1:]):bridge(first[1],second[0])
    bpy.context.scene['berths']=inhabitants
    return focus
