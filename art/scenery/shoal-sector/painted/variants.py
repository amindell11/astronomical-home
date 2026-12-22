"""Blender 5.1 background entry point. Rearrange painted parts into sibling pieces that share an existing atlas.

Parts keep their PaintUV, so a variant needs no new paint. Run once per group:
blender -b --factory-startup --python-exit-code 1 -P variants.py -- --group smallcraft
"""
import sys,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import bpy
import numpy as np
from mathutils import Matrix,Vector
import homestead_paint as paint

ROOT=Path(__file__).resolve().parent


def move(x=0,y=0,z=0,turn=0,scale=1,flip=False):
    size=Matrix.Diagonal((scale,-scale if flip else scale,scale,1))
    return Matrix.Translation((x,y,z))@Matrix.Rotation(np.radians(turn),4,'Z')@size


def base(o):return o.get('part',o.name).split('.')[0]


def box(o):
    p=np.array([o.matrix_world@v.co for v in o.data.vertices]);return p.min(0),p.max(0)


def bring(piece,want=lambda o:True):
    """Append a painted piece and keep only the parts asked for."""
    with bpy.data.libraries.load(str(ROOT/(piece+'.blend'))) as (have,get):get.objects=list(have.objects)
    out=[]
    for o in get.objects:
        if o is None or o.type!='MESH':continue
        bpy.context.scene.collection.objects.link(o);o['part']=o.name
        out.append(o)
    bpy.context.view_layer.update()
    kept=[o for o in out if want(o)]
    for o in out:
        if o not in kept:bpy.data.objects.remove(o,do_unlink=True)
    return kept


def named(*names):return lambda o:base(o) in names
def without(*names):return lambda o:base(o) not in names


def place(parts,m):
    for o in parts:
        o.data=o.data.copy();o.data.transform(m@o.matrix_world);o.matrix_world=Matrix.Identity(4)
        if m.determinant()<0:o.data.flip_normals()
    bpy.context.view_layer.update();return parts


def again(parts,m):
    out=[]
    for o in parts:
        c=o.copy();c.data=o.data.copy();c['part']=o['part'];bpy.context.scene.collection.objects.link(c);out.append(c)
    bpy.context.view_layer.update();return place(out,m)


def middle(parts):
    a=[box(o) for o in parts];return (np.min([p[0] for p in a],0)+np.max([p[1] for p in a],0))/2


# ---- lines and frames
def tow_cable():
    bring('Lantern String',named('Tensioned steel messenger','Cable ferrule','Anchor tongue'))


FRAME=('Carrier side sill web','Carrier side sill flange','End yoke','Automatic drawhead','Draft gear')
def carrier(bays):
    """One ore carrier. Each bay holds a full drum, a dented one, or the braced frame alone."""
    rear=lambda o:middle([o])[0]<0
    parts=bring('Ore Drum String',lambda o:base(o)!='Flexible brake coupling')
    drum=('Saddle crosshead','Pressure bottle','Forged bottle band','Hinged clamping jaw','Brake and clamp actuator','Service coaming','Flush service cover')
    bay=lambda n:next((i for i,x in enumerate((-7.3,-4.7,-2.0,1.75,4.45,7.1)) if abs(middle([n])[0]-x)<1.25),None)
    stock={i:[o for o in parts if base(o) in drum and bay(o)==i] for i in range(6)}
    brace=[o for o in parts if base(o)=='Vacant drum bay diagonal']
    centres=(-7.3,-4.7,-2.0)
    keep=[]
    for i,load in enumerate(bays):
        if load is None:keep+=again(brace,move(centres[i]+2.0))
        else:
            src,flip=load;x=(-7.3,-4.7,None,1.75,4.45,7.1)[src]
            keep+=again(stock[src],move(centres[i]-(-x if flip else x),turn=180 if flip else 0))
    for o in parts:
        frame=base(o) not in drum+('Vacant drum bay diagonal',) and middle([o])[0]<.1
        if not frame:bpy.data.objects.remove(o,do_unlink=True)
    bpy.context.view_layer.update()
    place(list(bpy.context.scene.objects),move(4.4))


# ---- small craft
def skiff_empty():bring('Ore Skiff',without('Loaded ore'))
def skiff_flat():
    bring('Ore Skiff',without('Loaded ore','Demountable ore skip','Skip latch'))
    box_=bring('Netted Cargo',lambda o:base(o) in ('Freight container','Container end casting') and middle([o])[0]<-.6 and middle([o])[1]<-.1)
    c=middle(box_);place(box_,move(-.32,0,.27)@Matrix.Translation(-Vector(c)))


CASE=('Freight container','Container end casting')
def boxes():return bring('Netted Cargo',lambda o:base(o) in CASE+('Upper freight container',))
def case(parts,col,row):
    return [o for o in parts if base(o) in CASE and abs(middle([o])[0]-(col*1.32))<.68 and (middle([o])[1]>-.05)==(row>0)]
def loose_container():
    parts=boxes();keep=case(parts,1,1)
    for o in parts:
        if o not in keep:bpy.data.objects.remove(o,do_unlink=True)
    c=middle(keep);place(keep,Matrix.Translation(-Vector(c)))
def cargo_stack():
    """Seven cases strapped two high, one bay already emptied."""
    parts=bring('Netted Cargo',lambda o:base(o)!='Woven cargo sling')
    gone=case(parts,1,-1);upper=[o for o in parts if base(o)=='Upper freight container']
    again([upper[1]],move(-1.32));place([upper[1]],move(1.32))
    for o in gone:bpy.data.objects.remove(o,do_unlink=True)


HOLD=('Sealed salvage case','Case side presswork','Flush container lid','Case restraint','Salvaged beam flange','Salvaged beam web','Bundle tie')
def hauler_empty():bring('Scrap Hauler',without(*HOLD))
def hauler_boxes():
    bring('Scrap Hauler',without(*HOLD))
    parts=boxes();c=middle([o for o in parts if base(o) in CASE])
    up=[o for o in parts if base(o)=='Upper freight container']
    bpy.data.objects.remove(up[0],do_unlink=True)
    parts=[o for o in bpy.context.scene.objects if base(o) in CASE+('Upper freight container',)]
    drop=[o for o in case(parts,1,1)]
    for o in drop:bpy.data.objects.remove(o,do_unlink=True)
    parts=[o for o in bpy.context.scene.objects if base(o) in CASE+('Upper freight container',)]
    place(parts,move(-.12,-.08,-.12,scale=.93)@Matrix.Translation(-Vector(c)))


# ---- boats
LIVING=('Family accommodation deck','Upper berth extension','Pressed vent surround','Folded louvre blade','Acquired courier bunk',
        'Pressurised family passage','Galley planter saddle','Glazed growing tray','Family entry landing','Landing bracket','Door threshold')
STORES=('Stores and galley envelope','Galley lid step','Service coaming','Flush service cover','Freight bin','Removable bin lid','Hold-down band',
        'Outboard stores runner','Galley water and return line')
GLAZING=('Window frame','Window head flashing','Continuous window sill')
def hull(drop):
    def want(o):
        if base(o) in drop:return False
        return not (base(o) in GLAZING and middle([o])[0]<2.3)
    return bring('Houseboat',want)


def house(name,x,scale,reach,turn=0):
    """Lift one Lantern Rock home off its terrace and seat it along the boat's spine."""
    rock=bring('Lantern Rock')
    shell=next(o for o in rock if base(o)==name)
    p=np.array([(shell.matrix_world@v.co)[:2] for v in shell.data.vertices])
    lo,hi=box(shell);centre=(p.min(0)+p.max(0))/2
    hullp=p-p.mean(0);_,_,vt=np.linalg.svd(hullp,full_matrices=False);axis=vt[0]
    a=np.arctan2(axis[1],axis[0]);R=Matrix.Rotation(-a,4,'Z');q=(np.array(R.to_2x2())@(p-centre).T).T
    mid=(q.min(0)+q.max(0))/2;half=(q.max(0)-q.min(0))/2+reach
    skip=('basalt','terrace','gallery','tair','Occupied','apron','deck','walk','rail','link','main','tunnel','Gallery','ridge','bench')
    keep=[]
    for o in rock:
        l,h=box(o);c=np.array(R.to_2x2())@((l+h)[:2]/2-centre)-mid
        inside=np.all(abs(c)<half) and l[2]>lo[2]-.05 and h[2]<hi[2]+.6
        if o is shell or (inside and not any(s in base(o) for s in skip) or inside and 'roof sheet' in base(o)):keep.append(o)
    print('HOUSE',name,sorted({base(o) for o in keep}))
    for o in rock:
        if o not in keep:bpy.data.objects.remove(o,do_unlink=True)
    lift=Matrix.Translation((x,-.10,-.36))@Matrix.Rotation(np.radians(turn),4,'Z')@Matrix.Scale(scale,4)@Matrix.Translation((-mid[0],-mid[1],0))@R@Matrix.Translation((-centre[0],-centre[1],-lo[2]))
    place(keep,lift)


def boat_rust():hull(LIVING);house('Short upper family hab',-.42,.82,(.15,.1))
def boat_sage():hull(LIVING+STORES);house('West gallery home',.28,.80,(.12,.1))
def boat_tan():
    hull(LIVING+STORES);house('Family stores and living quarters',1.0,.74,(.12,.1),180)
    tank=[o for o in bpy.context.scene.objects if base(o) in ('Pressure bottle','Forged bottle band') and middle([o])[0]<-1.5]
    again(tank,Matrix.Translation((1.55,.35,.12)))
def boat_barge():
    hull(LIVING+STORES);b=bring('Scrap Bales',without('Sling lug backing','Sling attachment'))
    place(b,move(.2,-.12,.34,turn=2,scale=.93))


# ---- yard stock
def bale():
    b=bring('Scrap Bales',lambda o:middle([o])[0]>.45 or box(o)[0][0]>.0 and box(o)[1][0]>1.2);place(b,Matrix.Translation(-Vector(middle(b))))
def bale_row():
    b=bring('Scrap Bales',lambda o:base(o) not in ('Sling lug backing','Sling attachment') and box(o)[0][2]<.15)
    left=[o for o in b if middle([o])[0]<-.3];place(left,move(.05,.30,.02,turn=9))


def tank_single():
    parts=bring('Tank Cluster',lambda o:base(o) in ('Pressure bottle','Forged bottle band','Saddle block') and middle([o])[1]<-.4)
    c=middle(parts);place(parts,Matrix.Translation(-Vector(c)))
def tank_pair():
    top=lambda o:base(o) in ('Pressure bottle','Forged bottle band','Saddle block') and box(o)[0][2]>.05
    drop=('Bent valve branch','Fractured pipe with exposed wall','Remaining socket')
    bring('Tank Cluster',lambda o:not top(o) and base(o) not in drop and base(o)!='Upper saddle stay')


def farm(rock,tunnels,trays,tanks,extra=()):
    """A growing bench on one of the other home rocks."""
    bring(rock,lambda o:'basalt' in base(o) or 'cut floor' in base(o) or base(o) in extra)
    kit=('Hydroponic pressure trough','Glazed growing tunnel','Tunnel coupling rib','Nutrient pipe','Window frame','Window head flashing','Continuous window sill','Door threshold')
    tray=('Racked planting tray','Tray saddle','Crop channel','Sealed grow lamp','Shared lamp bar','Lamp hanger')
    tank=('Pressure bottle','Forged bottle band','Water skid','Feed pump','Recessed service cover')
    parts=bring('Grow Terrace',lambda o:base(o) in kit+tray+tank)
    front=[o for o in parts if base(o) in kit and middle([o])[1]<-1.55+.10*middle([o])[0]]
    back=[o for o in parts if base(o) in kit and o not in front]
    trayset=[o for o in parts if base(o) in tray];tankset=[o for o in parts if base(o) in tank]
    for stock,seats in ((back,tunnels),(trayset,trays),(tankset,tanks)):
        for x,y,z,turn,scale in seats:
            c=Vector(middle(stock));low=min(box(o)[0][2] for o in stock)
            again(stock,move(x,y,z,turn,scale)@Matrix.Translation((-c.x,-c.y,-low)))
    for o in parts:bpy.data.objects.remove(o,do_unlink=True)


def terrace_b():farm('Hab Rock A',[(-.65,.72,.47,-2,.93)],[(-.9,-.80,.47,-3,.72)],[(2.35,-.75,.47,80,.8)])
def terrace_c():
    farm('Hab Rock C',[(-4.75,.55,.42,88,.44)],[(-3.35,.55,.42,88,.60),(3.8,.80,.12,8,.66)],[(3.2,-.55,.12,4,.7)],('Enclosed transfer passage',))


VARIANTS={
 'SmallCraft':{'Tow Cable':tow_cable,'Ore Skiff Empty':skiff_empty,'Ore Skiff Box':skiff_flat,'Freight Container':loose_container,'Cargo Stack':cargo_stack,
               'Scrap Hauler Empty':hauler_empty,'Scrap Hauler Boxes':hauler_boxes},
 'Mining':{'Open Carrier':lambda:carrier((None,None,None)),'Ore Carrier A':lambda:carrier(((0,False),(1,False),(3,False))),
           'Ore Carrier B':lambda:carrier((None,(4,False),(5,True))),'Ore Carrier C':lambda:carrier(((3,True),None,(1,False)))},
 'Homestead':{'Houseboat Rust':boat_rust,'Houseboat Sage':boat_sage,'Houseboat Tan':boat_tan,'Scrap Barge':boat_barge,'Scrap Bale':bale,'Scrap Bale Row':bale_row},
 'Wrecks':{'Tank':tank_single,'Tank Pair':tank_pair},
 'Homes':{'Grow Terrace B':terrace_b,'Grow Terrace C':terrace_c},
}


def main():
    rows=json.loads((ROOT/'variants.json').read_text()) if (ROOT/'variants.json').exists() else {}
    only=sys.argv[sys.argv.index('--only')+1].split(',') if '--only' in sys.argv else None
    for name,make in VARIANTS[paint.GROUP.name].items():
        if only and name not in only:continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        make()
        objects=list(bpy.context.scene.objects);first=objects[0].data.materials[0]
        first.name=paint.MATERIAL
        for o in objects:
            o.data.materials.clear();o.data.materials.append(first)
        c=Vector(middle(objects))
        for o in objects:o.data.transform(Matrix.Translation(-c)@o.matrix_world);o.matrix_world=Matrix.Identity(4)
        bpy.data.orphans_purge(do_recursive=True)
        next(m for m in bpy.data.materials).name=paint.MATERIAL
        lo=np.min([box(o)[0] for o in objects],0);hi=np.max([box(o)[1] for o in objects],0)
        triangles=0
        for o in objects:o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
        row={'name':name,'group':paint.GROUP.name,'dimensions':dict(zip('xyz',(round(float(v),4) for v in hi-lo))),'triangles':triangles}
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/(name+'.blend')),compress=True)
        paint.export(row);rows[name]=row;print('VARIANT',row,flush=True)
        (ROOT/'variants.json').write_text(json.dumps(dict(sorted(rows.items())),indent=1)+'\n')


if __name__=='__main__':main()
