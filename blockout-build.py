import bpy,bmesh,math,sys
from mathutils import Vector
from pathlib import Path
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene
root=sc.objects['SymmetryOrigin']
root.empty_display_size=.08
unit=3.2/1158
def pt(x,y,z):return Vector((x*unit,(601-y)*unit,z*unit))
for side,ref,extent in [('top','plan',1148),('side','elevation',740)]:
    o=sc.objects['reference.'+side]
    chosen=Path(__file__).parent/'segmented'/(ref+'.png')
    old=o.data
    o.data=bpy.data.images.load(str(chosen))
    bpy.data.images.remove(old)
    o.data.name=chosen.name
    w=max(o.data.size)*3.2/extent
    o.data.pack()
    o.data.filepath='//'+o.data.name
    o.empty_display_size=w
    o.color[3]=.45
    o.hide_set(True)
    o.hide_render=True
    o.hide_select=True
for cam in sc.collection.children['cameras'].objects:
    cam.data.ortho_scale=3.62
    cam.hide_set(True)
sc.world.color=(.003,.004,.007)
G,D,C,K,S,V,F,L=range(8)
mats=[]
for name,c in zip(['Gold','Gold Deep','Cream','Charcoal','Structure','Glass','Frame','Light'],['D6A020','8C6018','FFEBC0','464454','292938','343455','191C2C','95FFF3']):
    mat=bpy.data.materials.new('Apsis '+name)
    mat.diffuse_color=[((int(c[j:j+2],16)/255+.055)/1.055)**2.4 for j in (0,2,4)]+[1]
    mats.append(mat)
def link(o,role):
    bpy.data.collections['role.'+role].objects.link(o)
    o.parent=root
def solid(name,rings,materials,role='hull',cap=None):
    n=len(rings[0]); verts=[pt(*p) for row in rings for p in row]
    faces=[]; mi=[]
    def face(ix,col):
        faces.append(ix);mi.append(col)
    for i in range(len(rings)-1):
        for j in range(n):
            a=i*n+j;b=i*n+(j+1)%n
            face([a,b,b+n,a+n],materials(i,j) if callable(materials) else materials)
    for i in (0,len(rings)-1):
        face([i*n+j for j in range(n)],cap if cap!=None else materials(0,0) if callable(materials) else materials)
    return finish(name,verts,faces,mi,role)
def finish(name,verts,faces,mi,role='hull'):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    slots=sorted(set(mi))
    for m in slots:mesh.materials.append(mats[m])
    for poly,m in zip(mesh.polygons,mi):poly.material_index=slots.index(m)
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bm.calc_volume(signed=True)<0:bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
    seam=[f for f in bm.faces if all(abs(v.co.x)<1e-7 for v in f.verts)]
    if seam:bmesh.ops.delete(bm,geom=seam,context='FACES')
    skew=[f for f in bm.faces if len(f.verts)>3 and max(abs((v.co-f.verts[0].co).dot(f.normal)) for v in f.verts)>0.000001]
    if skew:bmesh.ops.triangulate(bm,faces=skew,quad_method='BEAUTY')
    bm.to_mesh(mesh);bm.free();mesh.update()
    obj=bpy.data.objects.new(name,mesh);link(obj,role)
    mod=obj.modifiers.new('Port and starboard','MIRROR');mod.mirror_object=root;mod.merge_threshold=.00001;mod.use_clip=True
    return obj
def keel(name,rows,col,wall=None,role='hull',profile=None,cap=None):
    if profile is None:profile=[(0,1),(.62,.97),(.93,.76),(1,.62),(1,.30),(.76,.08),(0,0)]
    rings=[[(a*w,y,b*(t-bot)+bot) for a,b in profile] for y,w,t,bot in rows]
    return solid(name,rings,lambda i,j:col(i,j) if callable(col) else col if wall is None or j<3 else wall,role,cap)
def box(name,rows,col,wall=None,role='hull',b=.15):
    p=[(b,1),(1-b,1),(1,1-b),(1,b),(1-b,0),(b,0),(0,b),(0,1-b)]
    rings=[[(l+(r-l)*a,y,z+(t-z)*v) for a,v in p] for y,l,r,t,z in rows]
    return solid(name,rings,lambda i,j:col if wall is None or j in (7,0,1) else wall,role)
def spar(name,p,q,w,h,col=K):
    a,b=Vector(p),Vector(q);d=b-a;r=Vector((d.y,-d.x,0)).normalized()
    u=Vector((0,0,1))
    def section(t,ww,hh):
        return [a+t*d+r*(x*ww/2)+u*(z*hh/2) for x,z in [(-.72,1),(.72,1),(1,.65),(1,-.65),(.72,-1),(-.72,-1),(-1,-.65),(-1,.65)]]
    solid(name,[section(0,w,h),section(1,w*.88,h*.86)],lambda i,j:col if j in (0,1,7) else S)
def light(name,x,y,z,w,l,depth):
    for bezel in (True,False):
        width=w+7 if bezel else w
        length=l+7 if bezel else l
        top=z if bezel else z+1.6
        bot=z-depth if bezel else z-2
        rows=[(y+v*length,x-width*f,x+width*f,top,bot) for v,f in [(-.5,.28),(-.5+min(.22,width*.19/length),.5),(.5-min(.22,width*.19/length),.5),(.5,.28)]]
        box(name+(' recess' if bezel else ' lens'),rows,F if bezel else L,S if bezel else L,'hull' if bezel else 'cores')

def datum(y):return 137-y*.242
def beam():
    path=[(163,230,197,202),(207,287,263,244),(264,386,342,347),(296,489,396,457),(315,582,429,564),(312,681,424,700),(304,754,421,799),(277,868,397,900),(236,945,333,1011),(217,1024,284,1052),(236,1086,275,1097)]
    section=[(0,-9),(.075,7),(.83,7),(1,-3),(.94,-18),(.13,-22),(0,-16)]
    rows=[]
    for a,b,c,d in path:
        rows.append([(a+s*(c-a),b+s*(d-b),datum(b+s*(d-b))+h) for s,h in section])
    solid('Continuous carrier rail',rows,lambda i,j:K if j in (0,1,4) else S,cap=S)
beam()
# Stations describe polygon corners; each plate is a single solid through the chine.
def shield(name,rows,base,front,back,main,edge,belly,keelTone,band=-1,slot=-1):
    verts=[];faces=[];mi=[]
    def point(p,z):
        x,y=p
        verts.append(pt(x,y,datum(y)+z))
        return len(verts)-1
    def face(ids,col):
        faces.append(ids);mi.append(col)
    def pocket(ids,trim,wall,floor,inset,depth):
        a,b,c,d=[verts[k] for k in ids]
        def uv(u,v):return a.lerp(b,u).lerp(d.lerp(c,u),v)
        x,y,r,t=inset
        last=ids
        for bevel,dz,col in [(0,0,trim),(.03,depth,wall)]:
            inner=[]
            for u,v in [(x+bevel,y+bevel),(r-bevel,y+bevel),(r-bevel,t-bevel),(x+bevel,t-bevel)]:
                inner.append(len(verts));verts.append(uv(u,v)+Vector((0,0,unit*dz)))
            for j in range(4):
                k=(j+1)%4
                face([last[j],last[k],inner[k],inner[j]],col)
            last=inner
        face(last,floor)
    rings=[]
    for i,(a,b,c,d) in enumerate(rows):
        def at(s):return (a+(c-a)*s,b+(d-b)*s)
        h=front+(back-front)*i/(len(rows)-1)
        if name=='Talon' and i==0: h=base+7
        if name=='Outrider fin' and i==len(rows)-1:h=base+8
        thick=h-base
        rings.append([point(at(s),base+t*thick) for s,t in [(0,.63),(.06,.84),(.72,1),(1,.27),(1,.18),(.79,0),(.09,0),(0,.14)]])
    for i,(a,b) in enumerate(zip(rings,rings[1:])):
        for j in range(8):
            k=(j+1)%8
            ids=[a[j],a[k],b[k],b[j]]
            col=[D if main==G else S,main,edge,D,belly,belly,S,S][j]
            if i==band and j<4:col=C
            if name=="Outrider fin" and i==0 and j==1:col=G
            if j==5 and ((name=='Talon' and i==1) or (name!='Talon' and i==0)):
                pocket(ids,belly,F,keelTone,(.10,.12,.9,.88),7)
            elif i==slot and j==1:
                pocket(ids,main,S,F,(.29,.17,.65,.85),-12)
            else:face(ids,col)
    face(rings[0],S if name!='Talon' else C)
    face(rings[-1],S if name!='Outrider fin' else D)
    finish(name,verts,faces,mi)
shield('Talon',[(89,164,92,161),(174,244,225,183),(218,286,311,236)],-17,27,55,C,K,S,D)
shield('Forward pauldron',[(225,300,284,268),(293,400,415,329),(323,489,472,431)],-27,35,68,G,G,D,S)
shield('Meridian plate',[(329,503,444,458),(358,580,504,541),(357,615,504,621),(354,669,504,678),(329,738,496,802)],-36,39,66,G,G,S,D,band=2)
shield('Exhaust pauldron',[(322,752,456,804),(296,860,460,908),(242,948,377,1035)],-41,37,61,G,G,D,S,slot=0)
shield('Outrider fin',[(233,961,337,1028),(199,1069,318,1080),(289,1162,294,1161)],-29,28,43,D,K,S,D)
box('Inboard machinery case',[(494,301,323,59,-32),(533,307,355,55,-62),(589,307,380,39,-93),(678,307,377,35,-109),(705,313,365,19,-108),(734,327,344,-5,-93)],K,S)
box('Inboard inset',[(537,311,329,55,18),(574,307,365,49,13),(664,307,366,49,2),(702,319,352,36,-13),(716,324,332,25,-27)],K,S)
light('Crescent beacon',341,630,50,14,44,14)
spar('Forward brace',(99,893,-34),(338,684,-57),44,41)
spar('Aft brace',(120,936,-65),(267,1009,-117),46,46)


keel('Needle foundation',[(24,1.6,137,132),(132,37,117,76),(246,73,107,22),(370,103,109,-2),(456,117,91,-5),(499,108,60,-9),(528,74,58,-5),(566,63,54,-3),(674,41,46,-8),(820,47,44,-19),(887,61,38,-26)],D,S)
keel('Foredeck',[(22,1.7,139,133),(128,36,129,83),(236,70,119,56),(305,90,117,40),(375,105,120,32),(447,111,118,27),(472,85,113,39),(505,49,91,47),(548,45,76,46),(561,28,70,43),(627,28,65,42),(658,2,59,42)],G,D,profile=[(0,1),(.66,.94),(.94,.75),(1,.61),(1,.30),(.8,.12),(0,0)])
box('Cockpit shoulder',[(372,84,104,94,29),(415,73,113,105,25),(456,50,119,97,21),(500,47,54,74,23)],G,D)
keel('Belly prow shield',[(191,33,88,46),(235,52,78,18),(372,88,38,-23),(445,95,26,-28),(501,66,18,-22),(547,36,16,-16)],D,G)
keel('Ventral keel plate',[(465,40,4,-26),(554,38,20,-29),(700,35,20,-34),(833,53,14,-51),(891,63,14,-52)],D,S)
keel('Dorsal channel',[(541,33,56,-6),(629,38,57,-5),(673,39,56,-8),(760,40,53,-13),(789,51,55,-15),(857,51,54,-23),(884,46,51,-23)],G,D)
box('Spine sill',[(645,29,51,49,0),(673,28,45,48,-6),(760,28,45,46,-8),(788,29,56,49,-17),(856,29,56,54,-15),(876,49,56,47,-8)],G,D)
keel('Spine inlay',[(636,15,56,50),(657,15,58.5,49),(793,15,58,44),(814,1,57,44)],C,D)
box('Waist module',[(556,34,60,48,7),(572,28,76,58,-1),(639,28,76,58,-6),(662,28,51,46,-4)],K,S)
light('Spine beacon',52,610,59,14,41,12)
# A pitched V aft of the canopy.
def chevron():
    rings=[]
    for x,y in [(0,477),(78,415)]:
        t=120-.285*(y-477)-.155*x
        rings.append([(x,y,t-4),(x,y+3,t),(x,y+42,t-11.115),(x,y+47,t-16),(x,y+47,68),(x,y,68)])
    solid('Collar chevron',rings,C)
chevron()
glass=[(130,1.5,130,124),(168,19,139,117),(229,47,153,108),(298,71,166,103),(344,78,168,102),(379,74,164,105),(405,49,154,110),(430,15,135,112),(438,2,125,114)]
keel('Canopy gasket',[(y,w+min(w*.5,5),b+(t-b)*.43+1,b-13) for y,w,t,b in glass],F,None,'canopy',[(0,1),(.80,.98),(.96,.85),(1,.47),(.92,.04),(0,0)])
keel('Canopy glass',glass,V,None,'canopy',[(0,1),(.36,.965),(.71,.81),(.91,.56),(1,.30),(.93,0),(0,0)])


box('Engine outrigger',[(831,54,66,27,-56),(851,46,114,42,-81),(913,68,157,37,-93),(969,79,155,13,-105),(1004,101,144,-9,-87)],K,S)
box('Outrigger hatch',[(858,55,105,44,22),(904,83,146,44,21),(916,94,145,38,14)],K,S)
light('Engine marker',96,884,46,32,11,12)
keel('Drive block',[(838,54,47,-56),(905,92,57,-92),(984,128,63,-111),(1040,124,63,-112),(1100,105,53,-106),(1111,93,44,-101)],S,K)
keel('Engine housing',[(853,42,62,-43),(928,96,77,-92),(1003,151,82,-114),(1049,139,84,-121),(1085,129,83,-121),(1101,125,75,-117)],lambda i,j:C if i==3 else K if j<3 else S,profile=[(0,1),(.54,1),(.95,.8),(1,.65),(1,.28),(.74,.03),(0,0)],cap=K)
keel('Thrust cowling',[(854,29,69,33),(974,75,99,46),(1008,76,87,48)],K,S,profile=[(0,1),(.63,1),(.95,.76),(1,.63),(1,.24),(.8,0),(0,0)])
keel('Cowling intake',[(921,19,88,78),(927,25,90,79),(964,28,99,89),(969,24,99,91)],S,F,profile=[(0,1),(.9,1),(1,.7),(1,0),(0,0)])
keel('Intake baffle',[(929,22,91,85),(938,22,93,86),(941,22,93,86),(950,23,96,88),(953,23,96,88),(962,24,99,91)],lambda i,j:K if i%2==0 else F,profile=[(0,1),(.92,1),(1,.8),(1,0),(0,0)])
box('Intake shoulder',[(894,139,144,28,-20),(922,133,177,52,-32),(961,115,174,62,-48),(1001,97,147,50,-52),(1019,108,132,34,-55)],D,S,b=.20)
box('Drive flank plate',[(909,58,68,74,29),(952,70,104,86,32),(998,82,140,78,16),(1030,78,119,72,25)],K,S,b=.16)
keel('Engine sump',[(856,53,-45,-75),(968,104,-50,-128),(1023,101,-73,-141),(1043,84,-77,-125)],S,K)
arc=[(0,1),(.67,1),(1,.57),(1,-.57),(.67,-1),(0,-1)]
def socket_rim():
    prof=[(1096,116,89),(1155,106,87),(1180,98,78),(1180,82,64),(1165,78,61),(1111,74,59)]
    solid('Main nozzle',[[(x*w,y,-26+z*h) for y,w,h in prof] for x,z in arc],lambda i,j:K if j==0 else S if j<=2 else F)
socket_rim()
keel('Recessed engine core',[(1114,79,36,-88),(1136,79,36,-88),(1140,73,31,-83)],L,None,'cores',profile=[(x,.5+.5*z) for x,z in arc])
for name,p in [('Engine.Main',(0,1180,-26)),('Weapon.Centre',(0,26,134)),('Weapon.Left',(-173,218,78)),('Weapon.Right',(173,218,78))]:
    o=bpy.data.objects.new(name,None);link(o,'sockets');o.location=pt(*p);o.empty_display_size=.048
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        space=area.spaces.active
        space.shading.color_type='MATERIAL'
        space.shading.show_object_outline=True
        space.overlay.show_extras=False
        space.region_3d.view_rotation=(1,0,0,0)
        space.region_3d.view_distance=5.3
        space.region_3d.view_perspective='ORTHO'
bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get()
for o in [o for o in sc.objects if o.type=='MESH']:
    m=o.evaluated_get(dg).data
    bm=bmesh.new();bm.from_mesh(m)
    if any(not e.is_manifold or not e.is_contiguous for e in bm.edges) or bm.calc_volume(signed=True)<=0:print('BAD MESH',o.name)
    if min(f.calc_area() for f in bm.faces)<1e-9:print('SLIVER',o.name)
    bm.free()
print('PARTS',sum(o.type=='MESH' for o in sc.objects))
bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[-1]).resolve()),check_existing=False,relative_remap=False,compress=True)
