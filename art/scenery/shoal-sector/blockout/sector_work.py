"""Shared hardware and bedrock operations for the production-scale Shoal kit."""
import bpy
from math import radians,atan2,degrees,ceil,sin,cos,pi
from mathutils import Vector
from working_modules import *
from working_ships import freight_case,worklight,nozzle,hull,sight_slit
from settlement_terraces import footway,placed,handrail,yard
from worked_basalt import Site,terrain,ROCK
from geometry import arc,solid,mesh,at


def girder(name,a,b,w,h,mat=IRON):
    a,b=Vector(a),Vector(b)
    beam(name+" web",a,b,.19*w,.83*h,mat)
    for dz in [-.46*h,.46*h]:
        beam(name+" flange",a+Z*dz,b+Z*dz,w,.11*h,HULL)


def tray(name,x,y,z,l,w):
    panel(name+" floor",x,y,z,l,w,.07,IRON)
    for s in [-1,1]:beam(name+" curb",(x-l/2,y+s*w*.48,z+.07),(x+l/2,y+s*w*.48,z+.07),.055,.16,HULL)


def eye(name,x,y,z,r,mat=IRON):
    arc(name,x,y,z,r,r*.57,max(.026,r*.31),mat=mat,n=16)


def brackets(x,y,z,l,w):
    for dx in [-l*.36,l*.36]:
        beam("Bedplate cross bearer",(x+dx,y-w/2,z),(x+dx,y+w/2,z),.12,.14,IRON)


def stairs_or_door(x,y,base,height):
    ladder(x,y,base,base+height)
    for zz in [base+.10,base+height-.12]:
        beam("Ladder wall bracket",(x-.07,y,zz),(x+.065,y,zz),.12,.026,IRON)


def conveyor(a,b,w,name):
    a,b=Vector(a),Vector(b);d=b-a
    side=Z.cross(d).normalized()
    for s in [-1,1]:
        offset=side*(w*.49*s)
        girder(name+" side frame",a+offset-Z*.12,b+offset-Z*.12,.09,.27)
        beam(name+" ore skirt",a+offset+Z*.12,b+offset+Z*.12,.061,.25,PATCH)
    beam(name+" belt",a,b,w*.93,.073,DARK)
    for j in range(ceil(d.length/.72)+1):
        p=a.lerp(b,j/ceil(d.length/.72))
        beam(name+" flight",p-side*w*.43+Z*.043,p+side*w*.43+Z*.043,.056,.052,HULL)
    for p in [a,b]:
        cylinder(name+" pulley",p-side*w*.57-Z*.06,p+side*w*.57-Z*.06,.19,IRON,18)
        cylinder(name+" bearing",p+side*w*.55-Z*.06,p+side*w*.68-Z*.06,.12,PATCH,14)


def apron(x0,x1,y,z):
    footway((x0,y,z),(x1,y,z))
    for xx in [x0+.18,x1-.18]:beam("Socketed walkway bearer",(xx,y-.22,z-.075),(xx,y+.37,z-.075),.075,.15,IRON)


def cut_pad(name,cx,cy,az,l,w,z):
    site=Site(cx,cy,az,round(200+l*43+w*21))
    site.bench(name,-l/2,l/2,-w/2,w/2,z)
    return site


def stock_bin(x,y,z,l,w,h):
    panel("Sealed steel bin",x,y,z+h/2,l,w,h,HULL,.028)
    panel("Removable bin lid",x,y,z+h+.012,l+.018,w+.018,.031,PATCH,.025)
    for dx in [-l*.32,l*.32]:
        line("Cradle strap",[(x+dx,y-w*.54,z),(x+dx,y-w*.50,z+h+.036),(x+dx,y+w*.5,z+h+.036),(x+dx,y+w*.54,z)],.016,IRON)


def rock_shell(path):
    import geometry as g
    bpy.ops.wm.open_mainfile(filepath=str(path))
    rocks=[]
    for o in list(bpy.context.scene.objects):
        if any(m and m.name=='Basalt' for m in o.data.materials):rocks.append(o)
        else:bpy.data.objects.remove(o,do_unlink=True)
    for j,o in enumerate(rocks):o.name=f'Exposed Shoal basalt • {j+1:02d}'
    g.materials.clear()
    for n,v in g.palette.items():
        mat=bpy.data.materials.get(n) or bpy.data.materials.new(n)
        mat.diffuse_color=(v,v,v,1);g.materials[n]=mat
    return rocks
