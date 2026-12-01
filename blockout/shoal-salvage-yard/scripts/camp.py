"""Generate the four camp assets using the wreck hull's existing Shoal materials."""
import math

from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

BASE=Path(__file__).resolve().parents[1]
MATERIAL_SOURCE=BASE.parent/'shoal-fable-r1/blend/hull-section.blend'
TAU=math.tau


def mesh(name, verts, faces, colors, outline=0):
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    if isinstance(colors,str):
        colors=[colors]*len(faces)
    mats=list(dict.fromkeys(colors))
    for mat in mats:
        data.materials.append(bpy.data.materials[mat])
    for face,mat in zip(data.polygons,colors):
        face.material_index=mats.index(mat)
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bm.to_mesh(data)
    bm.free()
    ob=bpy.data.objects.new(name,data)
    group.objects.link(ob)
    if outline:
        edge=bpy.data.objects.new(name+' / ink',data)
        group.objects.link(edge)
        for slot in edge.material_slots:
            slot.link='OBJECT'
            slot.material=bpy.data.materials['ink']
        mod=edge.modifiers.new('Ink','DISPLACE')
        mod.direction,mod.strength,mod.mid_level='NORMAL',outline,0
        edge.visible_shadow=False
        edge.hide_set(True)
    return ob


def loft(name,rings,rows,ends,ink=0):
    n=len(rings[0])
    faces=[tuple(reversed(range(n)))]
    colors=[ends[0]]
    for k,row in enumerate(rows):
        faces.extend((n*k+i,n*k+(i+1)%n,n*(k+1)+(i+1)%n,n*(k+1)+i) for i in range(n))
        colors.extend([row]*n if isinstance(row,str) else row)
    faces.append(tuple(range((len(rings)-1)*n,len(rings)*n)))
    return mesh(name,[p for ring in rings for p in ring],faces,colors+[ends[1]],ink)


def slab(name,outline,direction,top,side=None,ink=0):
    side=side or top
    return loft(name,[outline,[Vector(p)+Vector(direction) for p in outline]],[side],(top,side),ink)


def octagon(x,y,z,w,l,cut):
    a,b=w/2,l/2
    return [(x+u,y+v,z) for u,v in ((a-cut,-b),(a,-b+cut),(a,b-cut),(a-cut,b),
                                       (-a+cut,b),(-a,b-cut),(-a,-b+cut),(-a+cut,-b))]


def box(name,x,y,bottom,w,l,h,top,side=None,ink=0,cut=.06):
    return slab(name,octagon(x,y,bottom+h,w,l,min(cut,w*.24,l*.24)),(0,0,-h),top,side,ink)


def beam(name,start,end,w,h,mat,ink=0):
    a,b=Vector(start),Vector(end)
    d=(b-a).normalized()
    n=Vector((0,0,1)) if abs(d.z)<.9 else Vector((0,1,0))
    across=d.cross(n).normalized()*w/2
    up=across.cross(d).normalized()*h/2
    offsets=[across+up,across-up,-across-up,-across+up]
    return loft(name,[[p+q for q in offsets] for p in (a,b)],[mat],(mat,mat),ink)


def lathe(name,start,end,profile,mats,n=12,ink=0):
    a,b=Vector(start),Vector(end)
    d=(b-a).normalized()
    ref=Vector((0,0,1)) if abs(d.z)<.9 else Vector((1,0,0))
    ex=d.cross(ref).normalized()
    ey=d.cross(ex)
    rings=[[a+(b-a)*t+r*(ex*math.cos(i*TAU/n)+ey*math.sin(i*TAU/n)) for i in range(n)] for t,r in profile]
    return loft(name,rings,mats,(mats[0],mats[-1]),ink)


def pipe(name,points,r,mat):
    for a,b in zip(points,points[1:]):
        lathe(name,a,b,[(0,r),(1,r)],[mat],8)


def panel(name, xy, z, thick, face, edge=None,ink=0):
    return slab(name,[(x,y,z) for x,y in xy],(0,0,-thick),face,edge,ink)


def repaint(old,name,linear):
    mat=bpy.data.materials[old].copy()
    mat.name=name
    mat.diffuse_color=(*linear,1)
    for node in mat.node_tree.nodes:
        if node.bl_idname=='ShaderNodeMix':
            sockets=[s for s in node.inputs if s.type=='RGBA']
            sockets[0].default_value=(*[c*.5 for c in linear],1)
            sockets[1].default_value=(*linear,1)


def setup(name):
    global group
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(MATERIAL_SOURCE)) as (source,loaded):
        loaded.materials=[m for m in source.materials if m!='foot']
    group=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    bpy.context.scene.view_settings.view_transform='Standard'
    bpy.context.scene.render.engine='BLENDER_EEVEE'


def hab():
    for y in (-.94,.94):
        box('Bolt-down keel',0,y,0,4.32,.31,.24,'steel','slate',.016)
    rings=[octagon(x,0,z,w,l,c) for x,z,w,l,c in
          [(0,.17,4.52,2.27,.40),(0,.41,4.77,2.66,.35),(0,1.07,4.77,2.66,.35),
           (0,1.51,4.16,2.03,.31),(0,1.55,4.09,1.96,.30)]]
    loft('Recovered pressure cabin',rings,['rustdk','verd',['pale','pale','verd','pale','pale','pale','pale','pale'],'rust'],
         ('slate','pale'),.028)
    for x in (-1.30,.86):
        for side in (-1,1):
            beam('Exposed hoop', (x,side*1.345,.41),(x,side*1.345,1.03),.102,.065,'steel')
            beam('Exposed roof hoop',(x,side*1.345,1.02),(x,side*.986,1.543),.106,.057,'rust')
        beam('Exposed crown band',(x,-1.0,1.55),(x,1.,1.55),.102,.04,'rust')
    for x in (-.64,-.29):
        # The glazing occupies the slanted face, visible on approach and overhead.
        def face(x1,x2,z,y):
            return [(x1,-y,z),(x2,-y,z),(x2,-y+.135,z+.184),(x1,-y+.135,z+.184)]
        slab('Welded porthole rebate',face(x-.147,x+.147,1.12,1.305),(0,.022,-.02),'slate','rustdk')
        slab('Warm galley window',face(x-.112,x+.112,1.132,1.308),(0,.018,-.016),'win')
    deck=octagon(.02,.06,1.588,1.45,1.12,.10)
    slab('Salvaged enamel mess sign',deck,(0,0,-.035),'verd','rust',.012)
    # A worn bowl-and-steam mark can be read from the overhead flight camera.
    panel('Bowl mark',[(-.47,.02),(.49,.02),(.38,-.13),(.19,-.25),(-.16,-.25),(-.36,-.15)],
          1.601,.006,'pale')
    panel('Bowl foot',[(-.17,-.23),(.20,-.23),(.24,-.29),(-.21,-.29)],1.602,.006,'pale')
    for x in (-.22,.06,.30):
        for a,b in [((x,.12),(x-.044,.22)),((x-.044,.22),(x+.022,.32)),((x+.022,.32),(x,.39))]:
            beam('Steam mark',(*a,1.607),(*b,1.607),.048,.01,'pale')
    for j,y in enumerate((-.44,.36)):
        x=1.43
        box('Cooktop vent casing',x,y,1.552,.58,.51,.11,'steel','rust',.015)
        lathe('Cowl', (x,y,1.64),(x+.07,y,2.0-j*.10),[(0,.145),(.5,.14),(.60,.22),(.74,.23),(1,.15)],
              ['steel','rust','slate','rust'],10,.014)
    pipe('Insulated galley duct',[(1.46,.61,1.61),(1.45,.81,1.70),(.97,.82,1.70),(.82,.70,1.58)],.06,'steel')
    # The replacement airlock mates at the short end; its pressure hatch faces space.
    end=(2.56,.10,.79)
    lathe('Docking collar',(2.24,.10,.79),end,[(0,.46),(.40,.48),(.53,.40),(.80,.43),(1,.44)],
          ['rust','orange','rustdk','pale'],12,.018)
    lathe('Crew pressure door',end,(2.588,.10,.79),[(0,.347),(1,.342)],['steel'],12)
    beam('Horizontal latch',(2.604,-.11,.79),(2.604,.31,.79),.046,.05,'orange')
    for y in (-.07,.27):
        lathe('Airlock dog',(2.58,y,.79),(2.638,y,.79),[(0,.053),(1,.049)],['rust'],8)
    for y in (-.83,.80):
        box('Recovered tie plate',-1.69,y,1.557,.46,.16,.035,'verd','rust')
    panel('Weathered flank panel',[(-1.82,-.51),(-1.44,-.44),(-1.39,-.19),(-1.49,-.1),(-1.66,-.17),(-1.82,-.15)],
          1.56,.018,'rust')
    box('Short-end feed box',-2.375,.12,.54,.23,.73,.36,'rust','steel',.013)
    lathe('Galley service hose union',(2.31,-.63,.37),(2.62,-.63,.37),
          [(0,.135),(.24,.14),(.29,.092),(.62,.093),(.70,.119),(.91,.119),(1,.086)],
          ['steel','steel','rust','orange','orange','steel'],8,.009)
    lathe('Galley hose socket',(2.621,-.63,.37),(2.625,-.63,.37),[(0,.069),(1,.069)],['slate'],8)
    # Repairs follow the panel edges and leave the mess emblem clear.
    panel('Corner plate stripped to primer',[(-2.02,.47),(-1.89,.71),(-1.58,.72),(-1.69,.64),
          (-1.64,.59),(-1.82,.57),(-1.87,.45)],1.561,.01,'rust')
    panel('Weathered cream edge',[(-1.19,-.89),(-.85,-.90),(-.82,-.85),(-.93,-.79),(-.99,-.82),
          (-1.08,-.77),(-1.19,-.83)],1.562,.01,'rust')
    for side,x,w in [(-1,-1.65,.34),(-1,.44,.21),(1,1.12,.31)]:
        coords=[(x-w,.57),(x-.06,.61),(x+.01,.58),(x+.10,.64),(x+w,.65),(x+w*.5,.71),
                (x+.07,.70),(x-.10,.75),(x-w,.69)]
        slab('Scraped flank skin',[(xx,1.335*side,z) for xx,z in coords],(0,-side*.012,0),'rust')
    for x in (-1.91,-1.57):
        for y in (-.68,.56):
            lathe('Patch rivet',(x,y,1.552),(x,y,1.576),[(0,.035),(1,.031)],['steel'],6)
    for j in range(4):
        box('Coarse return grille',1.90,-.39+j*.18,1.551,.21,.054,.022,'slate',cut=.01)
    # Center the attachment about the two mounting rails.
    for ob in group.objects:
        ob.location.x-=.07


def dome():
    for mat, rgb in [('Cabbage shade',(.065,.195,.057)),('Leaf green',(.17,.42,.080)),
                     ('Pea shoot',(.42,.59,.085)),('Leaf vein',(.49,.55,.12))]:
        repaint('verd',mat,rgb)
    for z0,z1,r0,r1,mat in [(0,.13,1.32,1.42,'rustdk'),(.13,.26,1.42,1.52,'steel'),
                              (.26,.43,1.52,1.50,'verd'),(.43,.48,1.52,1.47,'orange')]:
        lathe('Recovered tank flange',(0,0,z0),(0,0,z1),[(0,r0),(1,r1)],[mat],12,.012)
    lathe('Hydroponic floor',(0,0,.465),(0,0,.491),[(0,1.40),(1,1.40)],['slate'],12)
    for x in (-.43,.43):
        box('Raised planting tray',x,0,.48,.73,1.83,.13,'girder','steel',.012)
        box('Growing medium',x,0,.61,.67,1.76,.034,'rustdk',cut=.07)
    for i,(xc,yc,size) in enumerate([(-.44,-.59,.37),(-.41,0,.42),(-.40,.54,.40),(.43,-.50,.38),
                                      (.43,.05,.35),(.43,.55,.34)]):
        for tier,(factor,lift) in enumerate([(1,.00),(.62,.12)]):
            for j in range(6):
                ang=(j/6+i*.19+tier*.10)*TAU
                f=Vector((math.cos(ang),math.sin(ang),0))
                s=Vector((-f.y,f.x,0))
                c=Vector((xc,yc,.67+lift))
                length=size*factor
                verts=[c,c+f*length*.46+s*length*.31+Vector((0,0,.13)),c+f*length+Vector((0,0,.22+tier*.08)),
                       c+f*length*.51-s*length*.31+Vector((0,0,.12)),c+f*length*.58+Vector((0,0,.17))]
                col=('Cabbage shade','Leaf green','Pea shoot')[(i+j+tier)%3]
                mesh('Splayed edible leaf',verts,[(0,1,4),(1,2,4),(2,3,4),(3,0,4)],
                     [col,col,'Leaf green' if col=='Pea shoot' else 'Cabbage shade',col])
    radius_z=[(1.46,.47,0),(1.26,.96,0),(.84,1.32,.05),(.38,1.53,.07)]
    n=10
    rings=[[(r*math.cos(TAU*(i/n+a)),r*math.sin(TAU*(i/n+a)),z) for i in range(n)] for r,z,a in radius_z]
    glass=bpy.data.materials.new('Clear salvaged glazing')
    glass.use_nodes=True
    nt=glass.node_tree
    nt.nodes.clear()
    clear=nt.nodes.new('ShaderNodeBsdfTransparent')
    sheen=nt.nodes.new('ShaderNodeEmission')
    sheen.inputs[0].default_value=(.14,.36,.42,1)
    mix=nt.nodes.new('ShaderNodeMixShader')
    mix.inputs[0].default_value=.075
    nt.links.new(clear.outputs[0],mix.inputs[1])
    nt.links.new(sheen.outputs[0],mix.inputs[2])
    nt.links.new(mix.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
    glass.diffuse_color=(.18,.38,.44,.12)
    glass.surface_render_method='BLENDED'
    for level in range(3):
        for i in range(n):
            j=(i+1)%n
            pts=(rings[level][i],rings[level][j],rings[level+1][j],rings[level+1][i])
            mesh('Salvaged pane',pts,[(0,1,2),(0,2,3)],glass.name)
            beam('Pane upright',pts[0],pts[3],.042,.040,'pale' if level else 'rust')
            beam('Hoop',pts[0],pts[1],.038,.038,'orange')
    mesh('Roof pane',rings[-1],[tuple(range(n))],glass.name)
    for i in range(n):
        beam('Crown frame',rings[-1][i],rings[-1][(i+1)%n],.040,.044,'pale')
    lathe('Irrigation service hose union',(-1.18,-.60,.37),(-1.56,-.60,.37),
          [(0,.125),(.42,.125),(.48,.083),(.70,.083),(.77,.103),(.93,.103),(1,.077)],
          ['steel','steel','rust','orange','orange','steel'],8,.008)
    lathe('Irrigation hose socket',(-1.561,-.60,.37),(-1.565,-.60,.37),[(0,.059),(1,.059)],['slate'],8)
    for y in (-.10,.10):
        box('Water feed',1.41,y,.17,.29,.085,.09,'steel','rust')
    for side in (-1,1):
        for ang in (.4,1.3,2.2):
            x,y=1.455*math.cos(ang)*side,1.455*math.sin(ang)*side
            lathe('Sill rivet',(x,y,.408),(x,y,.465),[(0,.045),(1,.040)],['pale'],6)


def stores():
    for x in (-1.67,1.67):
        box('Transverse skid',x,0,0,.32,2.24,.22,'girder','rustdk',.014)
    box('Reused freight pallet',0,0,.20,4.42,2.34,.28,'steel','rustdk',.025,cut=.28)
    for y in (-1.04,1.04):
        beam('Pallet edge',(-1.92,y,.5),(1.92,y,.5),.13,.13,'orange')
    for x in (-1.56,1.5):
        for side in (-1,1):
            p=[(x-.22,side*1.06,.37),(x-.22,side*1.29,.46),(x-.13,side*1.38,.49),
               (x+.16,side*1.38,.49),(x+.22,side*1.29,.46),(x+.22,side*1.06,.37)]
            pipe('Berthing eye',p,.049,'rust')
    for j,(x,y,w,l,h,color) in enumerate([(-1.38,-.32,1.03,1.05,.64,'verd'),(-.25,-.32,1.06,1.05,.75,'pale'),
                                               (.9,-.39,1.03,1.04,.59,'rust'),(-1.37,.63,1.03,.50,.49,'pale')]):
        box('Sealed stores case',x,y,.48,w,l,h,color,'rust',.018,cut=.12)
        box('Case lid',x,y,.48+h-.035,w+.038,l+.035,.11,color,'steel',.012,cut=.10)
        for xx in (-w*.30,w*.30):
            path=[(x+xx,y-l*.52,.51),(x+xx,y-l*.52,.48+h+.083),(x+xx,y+l*.52,.48+h+.083),
                  (x+xx,y+l*.52,.51)]
            for a,b in zip(path,path[1:]):
                beam('Cargo webbing',a,b,.058,.019,'orange' if j!=2 else 'verd')
            box('Ratchet buckle',x+xx,y,.48+h+.084,.093,.13,.035,'steel','pale',cut=.018)
    for x,y in ((-1.38,-.32),(-.25,-.32),(.9,-.39)):
        w,l=(1.03,1.05)
        deck_z=.48+(.64 if x < -.8 else .75 if x<0 else .59)+.077
        panel('Case paint scar',[(x-.16,y+.33),(x-.03,y+.39),(x-.04,y+.33),(x+.09,y+.35),
              (x+.13,y+.27),(x+.02,y+.28),(x-.05,y+.23),(x-.11,y+.27)],deck_z,.007,'rust')
        for delta in (-.21,.21):
            box('Lid clasp',x+delta,y-l/2-.014,deck_z-.22,.094,.049,.21,'steel','rust',cut=.012)
    for j,y in enumerate((.43,.83)):
        x0,x1=-.76,1.75
        lathe('Pressurized stores',(x0,y,.82),(x1,y,.82),[(0,.10),(.04,.17),(.11,.205),(.87,.205),(.95,.17),(1,.082)],
              ['rust','steel','verd' if j else 'pale','steel','rust'],12,.013)
        for x in (-.31,1.12):
            lathe('Bottle clamp',(x,y,.82),(x+.09,y,.82),[(0,.216),(1,.216)],['orange' if j else 'rust'],12,.008)
        for x in (-.42,1.22):
            box('Bottle cradle',x,y,.48,.24,.34,.21,'girder','rustdk',cut=.035)
    box('Packing stop',1.82,-.40,.47,.32,.94,.28,'pale','verd',.01)


def beacon():
    # A split float puts the lamp clear of the flag without a long vertical mast.
    lathe('Buoy spine',(-.91,-.23,.35),(.71,.16,.42),[(0,.12),(.10,.33),(.22,.42),(.60,.43),(.80,.30),(1,.18)],
          ['steel','rust','verd','pale','rustdk'],8,.020)
    lathe('Salvage collar',(-.57,-.149,.37),(-.40,-.108,.38),[(0,.43),(1,.43)],['orange'],8,.011)
    box('Signal battery',-.18,-.56,.14,.74,.51,.46,'pale','steel',.014,cut=.13)
    pipe('Towing eye',[(-.74,-.15,.39),(-1.06,-.17,.35),(-1.18,-.37,.31),(-1.08,-.55,.33),(-.64,-.54,.39)],.045,'rust')
    mast=[(.30,.15,.49),(.47,.37,.84),(.77,.65,1.03)]
    pipe('Bent signal arm',mast,.074,'rust')
    a,b=mast[-2:]
    lathe('Arm cuff',a,b,[(.66,.096),(.82,.096)],['pale'],8)
    lathe('Signal head seat',(.77,.65,.99),(.77,.65,1.12),[(0,.12),(1,.145)],['steel'],10)
    lathe('Amber recovery lamp',(.77,.65,1.11),(.77,.65,1.27),[(0,.108),(.72,.106),(1,.072)],['win','win'],10)
    for x in (-.060,.06):
        beam('Lamp guard',(.77+x,.61,1.11),(.77+x,.61,1.28),.018,.018,'girder')
    pipe('Pennant whisker',[(.34,.26,.72),(.50,.54,1.02),(.53,1.01,1.19),(.51,1.23,1.24)],.034,'steeldk' if bpy.data.materials.get('steeldk') else 'steel')
    flag=[(.50,.73,1.09),(.51,1.14,1.21),(.43,1.28,1.16),(.23,1.42,1.14),(-.22,1.66,1.03),
          (-.10,1.42,.99),(-.39,1.39,.93),(.06,1.09,.96),(.30,.93,1.01)]
    slab('Identity pennant',flag,(0,0,-.018),'orange','rust',.009)
    slab('Faded pennant tip',[(-.08,1.48,1.032),(-.22,1.66,1.034),(-.10,1.42,.996),(-.28,1.397,.952),(-.05,1.39,1.003)],
         (0,0,-.007),'pale')
    pipe('Lashing handle',[(-.44,-.04,.52),(-.54,.17,.74),(-.28,.34,.78),(-.19,.26,.68)],.030,'steel')
    for j,(a,b) in enumerate([((-.35,-.087,.744),(-.28,-.067,.763)),((-.23,-.112,.777),(-.12,-.086,.789))]):
        beam('Chipped shoulder',a,b,.029,.012,'rust')
    for i in range(2):
        box('Battery tab',-.31+i*.23,-.56,.599,.11,.25,.018,'orange',cut=.03)


def save(slug,name,build):
    setup(name)
    build()
    bpy.context.view_layer.update()
    group.asset_mark()
    group.asset_data.description=name+' from the Shoal salvage camp.'
    objs=[o for o in group.objects if not o.name.endswith('/ ink')]
    pts=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
    low=[min(p[i] for p in pts) for i in range(3)]
    high=[max(p[i] for p in pts) for i in range(3)]
    print(slug,'bounds',low,high,'source tris',sum(len(f.vertices)-2 for o in objs for f in o.data.polygons))
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'blend'/(slug+'.blend')),compress=True)


save('mess-hab','Mess hab',hab)
save('grow-dome','Grow dome',dome)
save('stores-raft','Stores raft',stores)
save('claim-beacon','Claim beacon',beacon)
